#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Diagnostics;
using System.Threading;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Experimental.Rendering;
using Debug = UnityEngine.Debug;
using Emberfall.Battle;
using Emberfall.Game;
using Emberfall.UI;
using Emberfall.UI.Ceremony;
using Emberfall.UI.Screens;
using Emberfall.Core.Combat;
using Emberfall.Core.Data;
using Emberfall.Core.Model;
using Emberfall.Core.Session;
using Emberfall.Core.Progression;
using Emberfall.Core.Screens;

namespace Emberfall.EditorTools
{
    /// <summary>
    /// R88: the Closed Alpha trailer, rendered by the engine frame by frame (Screen:Cinematic, or Screen:CinematicS&lt;seed&gt;).
    /// One target rebuilds all 1800 frames of the 60 second cut from a seed; nothing is captured in real time, because
    /// Time.captureFramerate fixes every frame at 1/30 s whatever the editor's real frame rate is.
    ///
    /// WHAT IS REAL. The battle is a CombatSimulation record of the scratch squad, played by the real BattleScreen as a replay
    /// (GuildBattleRun with IsReplay, so it writes nothing); the damage numbers, callouts and hit juice are the screen's own. The two
    /// ceremonies are real CeremonyPlayer instances: the fusion plays fixed data for a painted five-star, because the real
    /// conversion seed reads the clock, and the ascension plays the figures GameSession.Ascend returns on the scratch profile.
    /// The intro, the wall and the cards are uGUI composition over the painted chapter backgrounds and the heroes' real sprite
    /// sheets (BattleAssets.UnitAnimClip), drawn the way HeroIdleView draws its idle tile.
    ///
    /// WHAT IS NOT SHOWN. Only heroes with delivered art are drawn (a pending sprite is cut, never a mannequin). Enemies are
    /// darkened to silhouettes and kept in fog. The battle HUD is hidden except the floating numbers and the ability callout.
    ///
    /// Scratch identity only, like every target that seeds a profile. Frames go to EMBERFALL_CINEMATIC_OUT or
    /// D:\Emberfall\Builds\Trailer\frames; EMBERFALL_CINEMATIC_FROM, _TO and _STEP limit which frames are written (all frames
    /// are still played, so a partial render shows exactly what the full one shows).
    /// </summary>
    public static partial class PlayModeScreenshot
    {
        private static CinematicDirector _cinematic;
        private static int _cinematicDoneAt;

        private static bool IsCinematicTarget(string name)
        {
            return CinematicTarget.Matches(name);
        }

        private static int CinematicSeed(string name)
        {
            return CinematicTarget.Seed(name);
        }

        private static void PumpCinematic(GameApp app, string name, int frame, int slot)
        {
            const int StartAt = 30;
            if (frame < StartAt) return;

            if (_cinematic == null)
            {
                if (!EditorScratchIdentity.IsScratch)
                {
                    Debug.LogError("PlayModeScreenshot: " + name + " seeds a profile, so it only runs on the scratch identity. Skipping.");
                    TapTargetDone(slot, frame);
                    return;
                }
                PlayerProfile fresh = GameSession.CreateNewProfile(app.Session.Content, TimeUtil.NowUnix());
                Onboarding.MarkComplete(fresh);
                SaveService.Save(fresh);
                app.AdoptSaveFromDisk();
                FieldLine(app.Session, CinematicDirector.Squad);
                _cinematicDoneAt = 0;
                _cinematic = new CinematicDirector(app, CinematicSeed(name));
                _cinematic.Prepare();
                app.StartCoroutine(_cinematic.Run());
                Debug.Log("CINEMATIC: " + name + " started, seed " + CinematicSeed(name));
                return;
            }

            KeepGameViewFresh(frame);
            if (!_cinematic.Done) return;
            if (_cinematicDoneAt == 0)
            {
                _cinematicDoneAt = frame;
                string file = "screen_" + name + SessionState.GetString(SuffixKey, "") + ".png";
                string path = Path.Combine(Application.dataPath, "../Tools/Screenshots/" + file);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                if (_cinematic.LastPng != null) File.WriteAllBytes(path, _cinematic.LastPng);
                Debug.Log("CINEMATIC: done, " + _cinematic.Written + " frames written to " + _cinematic.OutDir
                          + (string.IsNullOrEmpty(_cinematic.Error) ? "" : ", ERROR " + _cinematic.Error));
                // The line capture-batch reads to count the target as captured.
                Debug.Log("PlayModeScreenshot: requested " + file);
            }
            if (frame > _cinematicDoneAt + 30)
            {
                _cinematic = null;
                TapTargetDone(slot, frame);
            }
        }
    }

    /// <summary>The trailer's timeline. Every overlay value is a pure function of the frame number; the battle is the one
    /// stateful layer, and it is deterministic because its record is fixed and its clock is the capture clock.</summary>
    internal sealed class CinematicDirector
    {
        public const int Fps = 30;
        public const int TotalFrames = 1800;

        /// <summary>The five the trailer follows: the harness's pinned line, every one with delivered art.</summary>
        public static readonly string[] Squad =
        {
            "kael_the_unyielding", "aeron_the_unbroken_stride", "nereia_the_field_medic",
            "seraphine_the_closed_volume", "isolde_the_slow_fading",
        };

        private static readonly string[] BattleStages = { "ch2_5", "ch1_9", "ch2_3", "ch2_7", "ch1_6", "ch2_9" };
        private const string FusionHero = "mireth_the_erased_name";
        private const string AscendHero = "hale_the_relentless_hunter";
        private const string WallBoss = "the_shepherd";

        // Shot boundaries, in seconds. The cue sheet (Builds\Trailer\CUE-SHEET.md) is written against these.
        private const float BattleShowAt = 10f;
        private const float BattleFrom = 15f;
        private const float FusionFrom = 30f;
        private const float AscendFrom = 35f;
        private const float WallFrom = 40f;
        private const float TitleFrom = 50f;

        private const float LetterboxHeight = 110f;
        private const int ReachableEvents = 40;
        private const float BaseSpeed = 2f;
        private const float SlowSpeed = 0.35f;

        private static readonly Color Ember = new Color(1f, 0.55f, 0.22f, 1f);
        private static readonly Color Bone = new Color(0.93f, 0.88f, 0.82f, 1f);
        private static readonly Color Shadow = new Color(0.035f, 0.028f, 0.04f, 1f);

        public bool Done;
        public int Written;
        public string Error = "";
        public string OutDir;
        public byte[] LastPng;

        private readonly GameApp _app;
        private readonly int _seed;
        private readonly int _from;
        private readonly int _to;
        private readonly int _step;

        private RectTransform _root;
        private Image _base;
        private RawImage _bgRuins, _bgCrossing, _bgWall, _bgFusion, _bgAscend;
        private RawImage _fogLow, _fogRight;
        private RectTransform _heroLayer, _wallLayer;
        private RectTransform _emberLayer;
        private RectTransform _fusionHost, _ascendHost;
        private Image _dim;
        private RawImage _vignette;
        private Image _letterTop, _letterBottom;
        private Text _captionOpen, _captionWall, _title, _subtitle, _playtest;
        private RawImage _titleGlow;
        private Image _fade;

        private readonly List<Sprite2D> _intro = new List<Sprite2D>();
        private readonly List<Sprite2D> _wall = new List<Sprite2D>();
        private readonly List<Sprite2D> _wallUp = new List<Sprite2D>();
        private Sprite2D _shape, _rim;
        private const float ShapeHeight = 620f;

        // The way the sheets are drawn (DESIGN-ART-DELIVERY section 6: heroes turned right, enemies turned left). R89 read it
        // off the pixels of the five squad sheets and of the_shepherd and the ch2_9 enemies: every clip agrees. The trailer
        // turns the squad right and the shape left from these, whatever spriteMirror says.
        private const bool HeroDrawnFacingRight = true;
        private const bool EnemyDrawnFacingRight = false;
        private readonly List<Ember2D> _embers = new List<Ember2D>();
        private readonly List<Ember2D> _burst = new List<Ember2D>();

        private CeremonyPlayer _fusion, _ascend;
        private List<CeremonyInput> _fusionInputs, _ascendInputs;
        private CeremonyReveal _fusionReveal, _ascendReveal;

        private StageDef _stage;
        private BattleResult _result;
        private readonly List<int> _bigHits = new List<int>();
        private readonly List<int> _bigLeads = new List<int>();
        private BattleStage _world;
        private Camera _cam;
        private bool _camBased;
        private Vector3 _camHome;
        private float _orthoHome;
        private float _speedNow = BaseSpeed;
        private int _slowCount;
        private int _slowIndex = -1;
        private int _slowStart;
        private int _slowHitAt;
        private int _slowEnd = -1000;
        private bool _hudLogged;
        private bool _shakeWas;

        public CinematicDirector(GameApp app, int seed)
        {
            _app = app;
            _seed = seed;
            OutDir = Env(CinematicTarget.OutVariable, @"D:\Emberfall\Builds\Trailer\frames");
            _from = Mathf.Clamp(EnvInt(CinematicTarget.FromVariable, 0), 0, TotalFrames - 1);
            _to = Mathf.Clamp(EnvInt(CinematicTarget.ToVariable, TotalFrames - 1), _from, TotalFrames - 1);
            _step = Mathf.Max(1, EnvInt(CinematicTarget.StepVariable, 1));
        }

        private static string Env(string key, string fallback)
        {
            string v = Environment.GetEnvironmentVariable(key);
            return string.IsNullOrEmpty(v) ? fallback : v;
        }

        private static int EnvInt(string key, int fallback)
        {
            int v;
            string s = Environment.GetEnvironmentVariable(key);
            return !string.IsNullOrEmpty(s) && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        // ------------------------------------------------------------------ setup

        public void Prepare()
        {
            _shakeWas = ScreenShakePrefs.Enabled;
            ScreenShakePrefs.Enabled = false;
            LevelSquad();
            PickBattle();
            PrepareFusion();
            PrepareAscension();
            BuildOverlay();
            Debug.Log("CINEMATIC: frames " + _from + ".." + _to + " step " + _step + " to " + OutDir);
        }

        /// <summary>The squad at its level cap, so the fight is the even one the trailer wants rather than a rout.</summary>
        private void LevelSquad()
        {
            GameSession s = _app.Session;
            List<HeroInstance> team = s.Profile.TeamHeroes();
            for (int i = 0; i < team.Count; i++)
            {
                HeroInstance h = team[i];
                for (int guard = 0; guard < 200 && h.Level < s.HeroLevelCapOf(h); guard++)
                {
                    s.Profile.Gold += s.LevelUpCost(h);
                    s.LevelUpHero(h, 1);
                }
            }
            Debug.Log("CINEMATIC: squad of " + team.Count + " at their caps");
        }

        /// <summary>Resolves candidate fights and keeps the best five-a-side one: a long fight with big hits, a win preferred.
        /// Pure CombatSimulation runs, so the pick is a function of the seed.</summary>
        private void PickBattle()
        {
            GameSession s = _app.Session;
            int best = -1;
            for (int i = 0; i < BattleStages.Length; i++)
            {
                StageDef stage = s.Content.GetStage(BattleStages[i]);
                if (stage == null) continue;
                for (int k = 0; k < 6; k++)
                {
                    int seed = GameSession.BattleSeed(_seed, i * 16 + k);
                    BattleResult r = s.ResolveLadderBattle(stage, 1, 1, seed);
                    int allies = 0, enemies = 0;
                    for (int u = 0; u < r.Units.Count; u++) { if (r.Units[u].IsPlayer) allies++; else enemies++; }
                    if (allies != 5 || enemies != 5) continue;
                    int damage = 0, big = 0;
                    for (int e = 0; e < r.Events.Count; e++)
                    {
                        if (r.Events[e].Type != BattleEventType.Damage) continue;
                        damage++;
                        if (r.Events[e].Critical) big++;
                    }
                    int score = (r.Victory ? 1000 : 0) + Mathf.Min(damage, 120) + 30 * Mathf.Min(big, 6);
                    if (score > best) { best = score; _stage = stage; _result = r; }
                }
            }
            if (_result == null) throw new InvalidOperationException("no five-a-side fight among the candidate stages");
            FindBigHits(0);
            Debug.Log("CINEMATIC: battle " + _stage.Id + " seed " + _result.Seed + ", victory " + _result.Victory + ", events "
                      + _result.Events.Count + ", rounds " + _result.Rounds + ", big hits " + _bigHits.Count);
        }

        /// <summary>Hero blows worth slowing down for: the heaviest squad hits in the part of the fight the shot reaches (crits and
        /// skill hits first), one per attack or cast, each led in from just before that action so the slow motion is already on for
        /// the wind-up.</summary>
        private void FindBigHits(int start)
        {
            _bigHits.Clear();
            _bigLeads.Clear();
            List<int> hits = new List<int>();
            List<int> leads = new List<int>();
            List<int> weight = new List<int>();
            bool inSkill = false;
            int lead = -1, crits = 0, skills = 0;
            for (int e = start; e < _result.Events.Count && e <= start + ReachableEvents; e++)
            {
                BattleEvent ev = _result.Events[e];
                if (ev.Type == BattleEventType.AbilityCast) { inSkill = true; lead = e; continue; }
                if (ev.Type == BattleEventType.BasicAttack) { inSkill = false; lead = e; continue; }
                if (ev.Type != BattleEventType.Damage || lead < 0) continue;
                UnitSnapshot src = _result.FindUnit(ev.SourceId);
                if (src == null || !src.IsPlayer) continue;
                int from = Mathf.Max(0, lead - 1);
                if (leads.Count > 0 && leads[leads.Count - 1] == from) continue;
                if (ev.Critical) crits++;
                if (inSkill) skills++;
                hits.Add(e);
                leads.Add(from);
                weight.Add(ev.Value * (ev.Critical || inSkill ? 2 : 1));
            }
            // The heavier two thirds, kept in fight order; the slow motion spaces them out itself.
            List<int> sorted = new List<int>(weight);
            sorted.Sort();
            int bar = sorted.Count > 0 ? sorted[sorted.Count / 3] : int.MaxValue;
            for (int i = 0; i < hits.Count; i++)
            {
                if (weight[i] < bar) continue;
                _bigHits.Add(hits[i]);
                _bigLeads.Add(leads[i]);
            }
            Debug.Log("CINEMATIC: squad blows from event " + start + " in reach " + hits.Count + " (crits " + crits + ", skill hits " + skills
                      + "), weight bar " + bar + ", picked " + _bigHits.Count);
        }

        private static bool Drawn(HeroDef def)
        {
            return def != null && def.Visual != null && !def.Visual.SpritePending
                   && !string.IsNullOrEmpty(def.Visual.Sprite) && def.Visual.Sprite != BattleAssets.DummySpriteId;
        }

        private void PrepareFusion()
        {
            ContentDatabase c = _app.Session.Content;
            HeroDef hero = c.GetHero(FusionHero);
            if (!Drawn(hero) || hero.Stars < 5)
            {
                for (int i = 0; i < Squad.Length && !Drawn(hero); i++) hero = c.GetHero(Squad[i]);
                Debug.LogWarning("CINEMATIC: " + FusionHero + " is not a drawn five-star, the fusion reveals " + (hero != null ? hero.Id : "nobody"));
            }
            _fusionReveal = new CeremonyReveal();
            _fusionReveal.Hero = hero;
            _fusionReveal.Visual = hero.Visual;
            _fusionReveal.Stars = hero.Stars;
            _fusionReveal.IsNew = true;
            _fusionReveal.Tag = CeremonyTiming.Tag(true);
            _fusionReveal.TagNote = "JOINS YOUR HEROES";
            _fusionReveal.ContinueLabel = "CONTINUE";

            // The bodies spent: drawn heroes below five stars with portrait art, rising from the foot of the frame.
            _fusionInputs = new List<CeremonyInput>();
            List<HeroDef> heroes = c.Heroes;
            string names = "";
            for (int i = 0; i < heroes.Count && _fusionInputs.Count < 4; i++)
            {
                HeroDef d = heroes[i];
                if (d.Stars >= 5 || !Widgets.HasPortraitArt(d)) continue;
                CeremonyInput input = new CeremonyInput();
                input.Def = d;
                input.Stars = d.Stars;
                input.WorldFrom = new Vector3(960f + 240f * (_fusionInputs.Count - 1.5f), 170f, 0f);
                _fusionInputs.Add(input);
                names += (names.Length > 0 ? ", " : "") + d.Id;
            }
            Debug.Log("CINEMATIC: fusion reveals " + hero.Id + " from " + names);
        }

        /// <summary>The ascension the scratch profile really takes: the hero granted, levelled to its cap and given its copies the
        /// way FusionAscendSubject does, then GameSession.Ascend, with the figures read as FusionScreen.PlayAscendCeremony reads them.</summary>
        private void PrepareAscension()
        {
            GameSession s = _app.Session;
            HeroDef def = s.Content.GetHero(AscendHero);
            if (!Drawn(def)) throw new InvalidOperationException(AscendHero + " has no drawn art");
            HeroInstance h = s.GrantHeroDirect(def, 0);
            for (int guard = 0; guard < 200 && h.Level < s.HeroLevelCapOf(h); guard++)
            {
                s.Profile.Gold += s.LevelUpCost(h);
                s.LevelUpHero(h, 1);
            }
            for (int guard = 0; guard < 8 && s.AscensionBlocker(h) != null; guard++) s.GrantHeroDirect(def, 0);
            AscensionPreview preview = s.PreviewAscension(h);
            int powerBefore = h.Power;
            AscensionResult result = s.Ascend(h);
            if (!result.Success) throw new InvalidOperationException("the ascension was refused: " + result.Message);

            _ascendReveal = new CeremonyReveal();
            _ascendReveal.Hero = def;
            _ascendReveal.Visual = def.Visual;
            _ascendReveal.Stars = def.Stars;
            _ascendReveal.IsNew = false;
            _ascendReveal.Tag = AscensionTiming.Tag;
            _ascendReveal.TagNote = AscensionTiming.TagNote(result.ToTier);
            _ascendReveal.ContinueLabel = "CONTINUE";
            CeremonyAscension a = new CeremonyAscension();
            a.FromTier = result.FromTier;
            a.ToTier = result.ToTier;
            a.TierStars = StatMath.MaxAscensionTier(s.Balance);
            a.TierLevelBefore = preview.TierLevelBefore;
            a.TierLevelAfter = s.TierLevelOf(h);
            a.TierCapBefore = preview.TierCapBefore;
            a.TierCapAfter = preview.TierCapAfter;
            a.PowerBefore = powerBefore;
            a.PowerAfter = h.Power;
            int slot = 0;
            for (int i = 1; i <= HeroDef.MaxTalents && slot == 0; i++) if (HeroInstance.TierUnlockingTalent(i) == result.ToTier) slot = i;
            PassiveDef opened = slot > 0 ? def.TalentAt(slot) : null;
            a.TalentSlot = opened != null ? slot : 0;
            a.TalentName = opened != null ? opened.Name : "";
            _ascendReveal.Ascension = a;

            _ascendInputs = new List<CeremonyInput>();
            int copies = Mathf.Max(1, preview.CopiesNeeded);
            for (int i = 0; i < copies; i++)
            {
                CeremonyInput input = new CeremonyInput();
                input.Def = def;
                input.Stars = def.Stars;
                input.WorldFrom = new Vector3(960f + 120f * (i - (copies - 1) * 0.5f), 170f, 0f);
                _ascendInputs.Add(input);
            }
            Debug.Log("CINEMATIC: ascension " + def.Id + " tier " + a.FromTier + " to " + a.ToTier + ", power " + a.PowerBefore
                      + " to " + a.PowerAfter + ", talent " + a.TalentName + ", copies " + copies);
        }

        // ------------------------------------------------------------------ the overlay

        private void BuildOverlay()
        {
            GameObject go = new GameObject("R88Cinematic");
            UnityEngine.Object.DontDestroyOnLoad(go);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _root = go.GetComponent<RectTransform>();

            Font cinzel = Resources.Load<Font>("Fonts/Cinzel");
            Texture2D dot = DotTexture(32);
            Texture2D fogLow = FogTexture(512, 256, _seed, true);
            Texture2D fogRight = FogTexture(512, 256, _seed + 7, false);

            _base = Solid("Base", _root, Color.black);
            _bgRuins = Backdrop("Ruins", Resources.Load<Texture2D>("Backgrounds/ember"));
            _bgCrossing = Backdrop("Crossing", Resources.Load<Texture2D>("Backgrounds/crossing"));
            _bgWall = Backdrop("Wall", Resources.Load<Texture2D>("Backgrounds/crossing_boss"));
            _bgFusion = Backdrop("FusionBack", Soft(Resources.Load<Texture2D>("Backgrounds/old_kingdom")));
            _bgAscend = Backdrop("AscendBack", Soft(Resources.Load<Texture2D>("Backgrounds/ashen")));

            _heroLayer = Node("Heroes", _root);
            _wallLayer = Node("Wall", _root);
            _fogRight = Raw("FogRight", _root, fogRight);
            _fogLow = Raw("FogLow", _root, fogLow);
            _emberLayer = Node("Embers", _root);

            HeroIdleFitLoad();
            float[] introX = { -720f, -360f, 0f, 360f, 720f };
            for (int i = 0; i < Squad.Length; i++)
            {
                Sprite2D s = Sprite2D.Make(_app.Session.Content.GetHero(Squad[i]), _heroLayer, 380f);
                if (s == null) continue;
                s.Home = new Vector2(introX[i], -330f);
                s.Order = i;
                _intro.Add(s);
            }
            // The wall line: two ranks, the back one a little smaller and higher.
            Vector2[] wallAt = { new Vector2(-640f, -360f), new Vector2(-280f, -360f), new Vector2(-830f, -270f),
                                 new Vector2(-470f, -270f), new Vector2(-110f, -270f) };
            float[] wallH = { 370f, 370f, 320f, 320f, 320f };
            int[] drawOrder = { 2, 3, 4, 0, 1 };
            for (int n = 0; n < drawOrder.Length; n++)
            {
                int i = drawOrder[n];
                HeroDef def = _app.Session.Content.GetHero(Squad[i]);
                Sprite2D s = Sprite2D.Make(def, _wallLayer, wallH[i]);
                if (s == null) continue;
                s.Home = wallAt[i];
                s.Order = i;
                _wall.Add(s);
                // The same hero standing, drawn just above its fallen self: the rise crossfades from one to the other in the dark.
                Sprite2D up = Sprite2D.Make(def, _wallLayer, wallH[i]);
                up.Home = wallAt[i];
                up.Order = i;
                _wallUp.Add(up);
            }
            EnemyDef boss = _app.Session.Content.GetEnemy(WallBoss);
            // The shape is a silhouette with an ember rim: a slightly larger copy behind it, so its edge reads on the dark painting.
            if (boss != null) _shape = Sprite2D.MakeFor(boss.Visual.Sprite, _wallLayer, ShapeHeight, EnemyDrawnFacingRight, false);
            if (boss != null) _rim = Sprite2D.MakeFor(boss.Visual.Sprite, _wallLayer, ShapeHeight * 1.03f, EnemyDrawnFacingRight, false);
            if (_shape != null) { _shape.Home = new Vector2(540f, -400f); _shape.Rt.SetAsFirstSibling(); }
            if (_rim != null) { _rim.Home = new Vector2(540f, -404f); _rim.Rt.SetAsFirstSibling(); }
            Debug.Log("CINEMATIC: intro heroes " + _intro.Count + ", wall heroes " + _wall.Count + ", shape " + (_shape != null));

            Rng rng = new Rng(_seed * 31 + 5);
            for (int i = 0; i < 90; i++) _embers.Add(Ember2D.Make(_emberLayer, dot, rng, false));
            for (int i = 0; i < 46; i++) _burst.Add(Ember2D.Make(_emberLayer, dot, rng, true));

            _fusionHost = Node("FusionHost", _root);
            _ascendHost = Node("AscendHost", _root);
            _fusion = CeremonyPlayer.Build(_fusionHost);
            _ascend = CeremonyPlayer.Build(_ascendHost);

            _dim = Solid("Dim", _root, Color.black);
            _vignette = Raw("Vignette", _root, VignetteTexture(256, 144));
            _letterTop = Solid("LetterTop", _root, Color.black);
            Pin(_letterTop.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), LetterboxHeight);
            _letterBottom = Solid("LetterBottom", _root, Color.black);
            Pin(_letterBottom.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), LetterboxHeight);

            _captionOpen = Label("CaptionOpen", cinzel, 50, Bone, new Vector2(0f, 0f));
            _captionOpen.text = "You don't even remember them.";
            _captionWall = Label("CaptionWall", cinzel, 40, Bone, new Vector2(0f, -485f));
            _captionWall.text = "You were lost. I gave you direction.";
            _titleGlow = Raw("TitleGlow", _root, dot);
            _titleGlow.rectTransform.sizeDelta = new Vector2(1500f, 520f);
            _titleGlow.rectTransform.anchoredPosition = new Vector2(0f, 70f);
            _title = Label("Title", cinzel, 168, new Color(1f, 0.84f, 0.6f, 1f), new Vector2(0f, 70f));
            _title.text = "EMBERFALL";
            Outline glow = _title.gameObject.AddComponent<Outline>();
            glow.effectColor = new Color(0.9f, 0.35f, 0.1f, 0.35f);
            glow.effectDistance = new Vector2(3f, -3f);
            _subtitle = Label("Subtitle", cinzel, 40, Bone, new Vector2(0f, -70f));
            _subtitle.text = "CLOSED ALPHA, ANDROID FIRST, EARLY NOVEMBER";
            _playtest = Label("Playtest", cinzel, 58, new Color(1f, 0.62f, 0.3f, 1f), new Vector2(0f, -190f));
            _playtest.text = "PLAYTESTERS WANTED";
            _fade = Solid("Fade", _root, Color.black);
        }

        private static void HeroIdleFitLoad()
        {
            if (HeroIdleFit.Count > 0) return;
            TextAsset file = Resources.Load<TextAsset>("Sprites/Units/idle-fit");
            HeroIdleFit.Load(file != null ? file.text : null);
        }

        private static RectTransform Node(string name, RectTransform parent)
        {
            GameObject go = new GameObject(name);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static Image Solid(string name, RectTransform parent, Color color)
        {
            RectTransform rt = Node(name, parent);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static RawImage Raw(string name, RectTransform parent, Texture tex)
        {
            RectTransform rt = Node(name, parent);
            RawImage img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            return img;
        }

        private RawImage Backdrop(string name, Texture tex)
        {
            RawImage img = Raw(name, _root, tex);
            RectTransform rt = img.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            float w = tex != null && tex.width > 0 ? tex.width : 1920f;
            float h = tex != null && tex.height > 0 ? tex.height : 1080f;
            float cover = Mathf.Max(1920f / w, 1080f / h);
            rt.sizeDelta = new Vector2(w * cover, h * cover);
            if (tex == null) Debug.LogWarning("CINEMATIC: backdrop " + name + " did not load");
            return img;
        }

        private static void Pin(RectTransform rt, Vector2 min, Vector2 max, float height)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.pivot = new Vector2(0.5f, min.y);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, height);
        }

        private Text Label(string name, Font font, int size, Color color, Vector2 at)
        {
            GameObject go = new GameObject(name);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.SetParent(_root, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(1800f, size * 1.6f);
            rt.anchoredPosition = at;
            Text t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            if (font == null) Debug.LogWarning("CINEMATIC: Fonts/Cinzel did not load");
            return t;
        }

        // ------------------------------------------------------------------ textures (made once, from the seed)

        private static Texture2D DotTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float a = (1f - r) * (1f - r);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply();
            return tex;
        }

        private static Texture2D VignetteTexture(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = ((x + 0.5f) / w * 2f - 1f) * 1.1f, dy = (y + 0.5f) / h * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * w + x] = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 0.82f, Mathf.InverseLerp(0.55f, 1.45f, d)));
                }
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply();
            return tex;
        }

        /// <summary>Tileable smoke: three octaves of periodic value noise, masked toward the bottom (low) or the right edge.
        /// The low fog scrolls sideways and the right fog rises, so the mask never scrolls with the noise.</summary>
        private static Texture2D FogTexture(int w, int h, int seed, bool low)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float n = 0f, amp = 0.55f;
                    int cells = 4;
                    for (int o = 0; o < 3; o++)
                    {
                        n += amp * PeriodicNoise((float)x / w * cells, (float)y / h * (cells / 2), cells, Mathf.Max(1, cells / 2), seed + o * 101);
                        amp *= 0.5f;
                        cells *= 2;
                    }
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.8f, n));
                    float mask = low ? Mathf.SmoothStep(1f, 0f, (float)y / h * 1.15f)
                                     : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.85f, (float)x / w));
                    px[y * w + x] = new Color(0.12f, 0.075f, 0.06f, a * mask);
                }
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply();
            return tex;
        }

        private static float PeriodicNoise(float x, float y, int px, int py, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(Wrap(x0, px), Wrap(y0, py), seed), b = Hash(Wrap(x0 + 1, px), Wrap(y0, py), seed);
            float c = Hash(Wrap(x0, px), Wrap(y0 + 1, py), seed), d = Hash(Wrap(x0 + 1, px), Wrap(y0 + 1, py), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static int Wrap(int v, int period) { int m = v % period; return m < 0 ? m + period : m; }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFFu) / 16777215f;
            }
        }

        /// <summary>A painted backdrop made soft for the ceremonies: halved through render textures until it is about 240 wide,
        /// then drawn back up with bilinear filtering. The pipeline has no depth of field, so this is the depth cue.</summary>
        private static Texture Soft(Texture2D src)
        {
            if (src == null) return null;
            Texture current = src;
            int w = src.width, h = src.height;
            while (w > 240)
            {
                w = Mathf.Max(1, w / 2);
                h = Mathf.Max(1, h / 2);
                RenderTexture rt = new RenderTexture(w, h, 0);
                rt.filterMode = FilterMode.Bilinear;
                Graphics.Blit(current, rt);
                current = rt;
            }
            return current;
        }

        // ------------------------------------------------------------------ the run

        public IEnumerator Run()
        {
            Time.captureFramerate = Fps;
            Directory.CreateDirectory(OutDir);
            float time0 = 0f, unscaled0 = 0f, real0 = 0f;
            Stopwatch pace = Stopwatch.StartNew();
            for (int f = 0; f < TotalFrames && f <= _to; f++)
            {
                yield return null;
                if (f == 0) { time0 = Time.time; unscaled0 = Time.unscaledTime; real0 = Time.realtimeSinceStartup; }
                if (f > 0) Track(f, Time.unscaledDeltaTime);
                if (f == 60)
                    Debug.Log("CINEMATIC: clock check over 60 frames, game time +" + (Time.time - time0).ToString("F4", CultureInfo.InvariantCulture)
                              + ", unscaledTime +" + (Time.unscaledTime - unscaled0).ToString("F4", CultureInfo.InvariantCulture)
                              + " s, real +" + (Time.realtimeSinceStartup - real0).ToString("F2", CultureInfo.InvariantCulture)
                              + " s, deltaTime " + Time.deltaTime.ToString("F4", CultureInfo.InvariantCulture)
                              + ", unscaledDeltaTime " + Time.unscaledDeltaTime.ToString("F4", CultureInfo.InvariantCulture)
                              + " (both 0.0333 when the pacing holds)");
                if (!Safe(f, false)) break;
                yield return new WaitForEndOfFrame();
                bool write = f >= _from && (f - _from) % _step == 0;
                if (write && !Safe(f, true)) break;
                if (f % 150 == 0) Debug.Log("CINEMATIC: frame " + f + " of " + TotalFrames + ", written " + Written + ", encoding " + Pending());
                // The real clock is paced to the capture clock. The game clock is captureFramerate's,
                // but hit-stop, hit-hold and the flash decay count real (unscaled) seconds; holding
                // every editor frame to 1/30 s of real time makes those seconds frame-exact too.
                while (pace.Elapsed.TotalSeconds < 1.0 / Fps) { }
                pace.Reset();
                pace.Start();
            }
            while (Pending() > 0) yield return null;
            if (!string.IsNullOrEmpty(_workerError) && string.IsNullOrEmpty(Error)) Error = _workerError;
            Debug.Log("CINEMATIC: real frame time over " + _paced + " frames: mean " + (_pacedSum / Mathf.Max(1, _paced)).ToString("F4", CultureInfo.InvariantCulture)
                      + " s, max " + _pacedMax.ToString("F4", CultureInfo.InvariantCulture) + " s, " + _pacedLate + " frames over 0.040 s");
            Time.captureFramerate = 0;
            ScreenShakePrefs.Enabled = _shakeWas;
            Done = true;
        }

        private int _paced, _pacedLate;
        private float _pacedSum, _pacedMax;
        private int _pending;
        private string _workerError = "";

        private int Pending() { return Interlocked.CompareExchange(ref _pending, 0, 0); }

        private void Track(int f, float dt)
        {
            _paced++;
            _pacedSum += dt;
            if (dt > _pacedMax) _pacedMax = dt;
            if (dt > 0.040f) { _pacedLate++; if (_pacedLate <= 12) Debug.Log("CINEMATIC: slow real frame " + f + " took " + dt.ToString("F3", CultureInfo.InvariantCulture) + " s"); }
        }

        private bool Safe(int f, bool capture)
        {
            try
            {
                if (capture) Capture(f);
                else Apply(f);
                return true;
            }
            catch (Exception e)
            {
                Error = "frame " + f + ": " + e.Message;
                Debug.LogError("CINEMATIC: " + Error + "\n" + e);
                return false;
            }
        }

        /// <summary>Reads the finished frame back on the main thread and hands the JPEG encode and the write to the thread pool
        /// (ImageConversion.EncodeArrayToJPG is thread safe), so a written frame costs about what a skipped one does.</summary>
        private void Capture(int f)
        {
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            if (shot == null) throw new InvalidOperationException("CaptureScreenshotAsTexture returned nothing");
            if (f == _from) Debug.Log("CINEMATIC: capture size " + shot.width + "x" + shot.height + ", format " + shot.graphicsFormat);
            if (f + _step > _to) LastPng = shot.EncodeToPNG();
            byte[] raw = shot.GetRawTextureData();
            GraphicsFormat format = shot.graphicsFormat;
            uint w = (uint)shot.width, h = (uint)shot.height;
            UnityEngine.Object.Destroy(shot);
            string path = Path.Combine(OutDir, "frame_" + f.ToString("D5", CultureInfo.InvariantCulture) + ".jpg");
            while (Pending() >= 24) Thread.Sleep(1);
            Interlocked.Increment(ref _pending);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    File.WriteAllBytes(path, ImageConversion.EncodeArrayToJPG(raw, format, w, h, 0, 95));
                    Interlocked.Increment(ref Written);
                }
                catch (Exception e) { _workerError = Path.GetFileName(path) + ": " + e.Message; }
                finally { Interlocked.Decrement(ref _pending); }
            });
        }

        // ------------------------------------------------------------------ the timeline

        private static float Ease(float x) { return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x)); }

        /// <summary>0 before a, up to 1 by b, held to c, down to 0 by d.</summary>
        private static float Win(float t, float a, float b, float c, float d)
        {
            if (t <= a || t >= d) return 0f;
            if (t < b) return Ease((t - a) / (b - a));
            if (t <= c) return 1f;
            return 1f - Ease((t - c) / (d - c));
        }

        /// <summary>A dip to black centred on a cut: half a second down and half a second up, never a hard flash.</summary>
        private static float Dip(float t, float at)
        {
            return Ease(1f - Mathf.Abs(t - at) / 0.5f);
        }

        private void Apply(int f)
        {
            float t = f / (float)Fps;
            bool battle = t >= BattleFrom && t < FusionFrom;

            if (f == Mathf.RoundToInt(BattleShowAt * Fps)) ShowBattle();
            if (f == Mathf.RoundToInt(FusionFrom * Fps)) _fusion.Play(_fusionInputs, _fusionReveal, null, Nothing);
            if (f == Mathf.RoundToInt(AscendFrom * Fps)) _ascend.Play(_ascendInputs, _ascendReveal, null, Nothing);

            _base.color = new Color(0f, 0f, 0f, battle ? 0f : 1f);

            // Intro: ruins, then the crossing, one slow push with the heroes on a faster plane than the paintings.
            float intro = t < BattleFrom ? 1f : 0f;
            float push = Ease((t - 4.6f) / 10.4f);
            SetBackdrop(_bgRuins, intro * Win(t, 4.6f, 6.4f, 9.6f, 10.8f), 1.05f + 0.09f * push, new Vector2(50f - 100f * push, 0f));
            SetBackdrop(_bgCrossing, intro * Win(t, 9.6f, 10.8f, 99f, 99f), 1.06f + 0.08f * push, new Vector2(40f - 90f * push, -10f));
            _heroLayer.gameObject.SetActive(t >= 4.6f && t < BattleFrom);
            if (_heroLayer.gameObject.activeSelf) PoseIntro(t, push);

            // The wall.
            bool wall = t >= WallFrom && t < TitleFrom;
            float wallPush = Ease((t - WallFrom) / 10f);
            SetBackdrop(_bgWall, wall ? 1f : 0f, 1.04f + 0.1f * wallPush, new Vector2(-30f * wallPush, 20f * wallPush));
            _wallLayer.gameObject.SetActive(wall);
            if (wall) PoseWall(t, wallPush);

            // Ceremonies, each over a softened painting.
            bool fusion = t >= FusionFrom && t < AscendFrom;
            bool ascend = t >= AscendFrom && t < WallFrom;
            SetBackdrop(_bgFusion, fusion ? 0.5f : 0f, 1.08f + 0.04f * Ease((t - FusionFrom) / 5f), Vector2.zero);
            SetBackdrop(_bgAscend, ascend ? 0.5f : 0f, 1.08f + 0.04f * Ease((t - AscendFrom) / 5f), Vector2.zero);
            _bgFusion.color = new Color(0.55f, 0.5f, 0.6f, _bgFusion.color.a);
            _bgAscend.color = new Color(0.6f, 0.5f, 0.45f, _bgAscend.color.a);
            _fusionHost.gameObject.SetActive(fusion);
            _ascendHost.gameObject.SetActive(ascend);
            if (fusion) { _fusion.FreezeAt(CeremonyClock(t - FusionFrom)); HideContinue(_fusionHost); }
            if (ascend) { _ascend.FreezeAt(CeremonyClock(t - AscendFrom)); HideContinue(_ascendHost); }

            // Fog: low smoke across the intro and the wall, a rising bank over the enemy side of the battle and the wall.
            _fogLow.color = new Color(1f, 1f, 1f, (t >= 4.6f && t < BattleFrom) || wall ? 0.85f : 0f);
            _fogLow.uvRect = new Rect(t * 0.025f, 0f, 1.4f, 1f);
            _fogRight.color = new Color(1f, 1f, 1f, battle ? 0.55f : wall ? 0.75f : 0f);
            _fogRight.uvRect = new Rect(0f, -t * 0.02f, 1f, 1f);

            // Embers everywhere except over the ceremonies, and the burst when the shape breaks.
            float emberAlpha = fusion || ascend ? 0f : battle ? 0.45f : t >= TitleFrom ? Ease((t - TitleFrom) / 1f) : 1f;
            if (wall) emberAlpha *= 1f - 0.7f * Win(t, 44.2f, 45f, Low + 0.4f, Answer - 0.1f);
            for (int i = 0; i < _embers.Count; i++) _embers[i].Pose(t, emberAlpha);
            for (int i = 0; i < _burst.Count; i++) _burst[i].PoseBurst(t - 48.9f, wall ? 1f : 0f);

            float dim = wall ? 0.5f * Win(t, 44.3f, 45.3f, Low + 0.3f, Answer - 0.1f) : 0f;
            // The ceremony flash (1.4 s on its clock, about 1.5 s into the shot) is held to a glow rather than a white frame.
            if (fusion) dim = 0.45f * Win(t - FusionFrom, 1.2f, 1.42f, 1.62f, 2.2f);
            if (ascend) dim = 0.45f * Win(t - AscendFrom, 1.2f, 1.42f, 1.62f, 2.2f);
            _dim.color = new Color(0.03f, 0.0f, 0.0f, dim);
            _vignette.color = new Color(1f, 1f, 1f, t >= TitleFrom ? 0.4f : 1f);
            // The ceremonies keep their own full-height layout, so those two shots run without the bars (each change sits in a dip).
            bool bars = t >= 4.6f && t < TitleFrom && !fusion && !ascend;
            _letterTop.gameObject.SetActive(bars);
            _letterBottom.gameObject.SetActive(bars);

            Fade(_captionOpen, Win(t, 1.0f, 2.0f, 3.5f, 4.4f));
            Fade(_captionWall, Win(t, 40.9f, 41.8f, 43.2f, 44.0f));
            float title = Win(t, TitleFrom + 0.4f, TitleFrom + 2.0f, 99f, 99f);
            Fade(_title, title);
            _title.rectTransform.localScale = Vector3.one * (1.05f - 0.05f * Ease((t - TitleFrom) / 7f));
            _titleGlow.color = new Color(0.85f, 0.3f, 0.08f, 0.32f * title);
            Fade(_subtitle, Win(t, 53.6f, 54.6f, 99f, 99f));
            Fade(_playtest, Win(t, 56.2f, 57.0f, 99f, 99f));

            float fade = Mathf.Max(Mathf.Max(Dip(t, BattleFrom), Dip(t, FusionFrom)), Mathf.Max(Dip(t, AscendFrom), Dip(t, WallFrom)));
            // The dip toward black after the held fall: down over 0.3 s, held 0.1 s, back over 0.35 s, and never fully black.
            if (wall) fade = Mathf.Max(fade, LowDip * Win(t, Low, Low + 0.3f, Low + 0.4f, Low + 0.75f));
            if (t >= TitleFrom - 0.7f && t < TitleFrom) fade = Mathf.Max(fade, Ease((t - (TitleFrom - 0.7f)) / 0.7f));
            _fade.color = new Color(0f, 0f, 0f, fade);

            if (t >= BattleShowAt && t < FusionFrom) DriveBattle(f, t);
        }

        private static void Nothing() { }

        /// <summary>A trailer has nothing to tap: the ceremony's CONTINUE button is scaled away (kept alive for the player).</summary>
        private static void HideContinue(Transform host)
        {
            Transform b = FindDeep(host, "Continue");
            if (b != null) b.localScale = Vector3.zero;
        }

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                Transform hit = FindDeep(t.GetChild(i), name);
                if (hit != null) return hit;
            }
            return null;
        }

        /// <summary>Five seconds of screen over the ceremony clock from 0.15 to 4.4 s: the 1.4 s flash lands at about 1.5 s of
        /// the shot and the reveal settles (3.4 s) with a second of hold.</summary>
        private static float CeremonyClock(float s) { return 0.15f + s * 0.85f; }

        private static void Fade(Graphic g, float a)
        {
            Color c = g.color;
            c.a = a;
            g.color = c;
            g.gameObject.SetActive(a > 0.001f);
        }

        private static void SetBackdrop(RawImage img, float alpha, float zoom, Vector2 pan)
        {
            img.gameObject.SetActive(alpha > 0.001f);
            Color c = img.color;
            c.a = alpha;
            img.color = c;
            img.rectTransform.localScale = new Vector3(zoom, zoom, 1f);
            img.rectTransform.anchoredPosition = pan;
        }

        private void PoseIntro(float t, float push)
        {
            // The heroes' plane moves about one and a half times the painting's pan, and scales with the push.
            float scale = 1f + 0.07f * push;
            _heroLayer.localScale = new Vector3(scale, scale, 1f);
            _heroLayer.anchoredPosition = new Vector2(80f - 160f * push, 0f);
            float[] enter = { 5.6f, 6.4f, 7.2f, 10.9f, 11.7f };
            float[] lit = { 8.0f, 8.4f, 8.8f, 12.6f, 13.0f };
            for (int i = 0; i < _intro.Count; i++)
            {
                Sprite2D s = _intro[i];
                int k = s.Order;
                float a = Ease((t - enter[k]) / 0.9f);
                float light = Ease((t - lit[k]) / 1.0f);
                s.Rt.anchoredPosition = s.Home + new Vector2(-70f * (1f - a), 0f);
                s.Pose("idle", t - enter[k] + k * 0.37f, true);
                s.Tint(light, a);
            }
        }

        // The wall beat, in seconds. The track is fixed, so Strike, Fall, Answer and Break never move; Low is where the held fall
        // ends and the dip toward black starts.
        private const float Strike = 43.4f, Fall = 44.5f, Low = 46.3f, Answer = 47.5f, Break = 48.9f;
        private const float DeathSpeed = 1.6f;
        private const float LitFloor = 0.45f;
        private const float LowDip = 0.85f;

        private void PoseWall(float t, float push)
        {
            float scale = 1f + 0.06f * push;
            _wallLayer.localScale = new Vector3(scale, scale, 1f);
            _wallLayer.anchoredPosition = new Vector2(40f - 70f * push, 0f);

            // The fall holds: the death clip runs at DeathSpeed so every figure is down and clamped on its last frame by about
            // 46.0 s, and stays down, dim, until Low. Then a short dip toward black (never fully black), under which each fallen
            // figure crossfades to the same hero standing, and the standing line rises through a slow relight to Answer. The
            // lit floor is LitFloor, so no figure reads as a silhouette once it is lit again.
            for (int i = 0; i < _wall.Count; i++)
            {
                Sprite2D s = _wall[i];
                Sprite2D up = _wallUp[i];
                int k = s.Order;
                float stagger = k * 0.07f;
                float lag = k * 0.05f;
                float light;
                if (t < Strike + 0.6f + stagger) { s.Pose("idle", t - WallFrom + k * 0.41f, true); light = 0.95f; }
                else if (t < Fall + stagger) { s.Pose("hit_reaction", t - (Strike + 0.6f + stagger), false); light = 0.9f; }
                else { s.Pose("death", (t - (Fall + stagger)) * DeathSpeed, false); light = 0.9f - (0.9f - LitFloor) * Ease((t - Fall) / 1f); }
                s.Rt.anchoredPosition = s.Home;
                // The fallen figure goes once the standing one has come in over it.
                s.Tint(light, 1f - Ease((t - (Low + 0.32f + lag)) / 0.25f));

                // Standing: in over the fallen pose at the bottom of the dip, sliding up a little, then relit to full by Answer.
                float stand = Ease((t - (Low + 0.15f + lag)) / 0.3f);
                if (t < Answer + k * 0.12f) up.Pose("idle", t - Low + k * 0.41f, true);
                else up.Pose("skill", t - (Answer + k * 0.12f), false);
                up.Rt.anchoredPosition = up.Home + new Vector2(0f, -36f * (1f - Ease((t - (Low + 0.15f + lag)) / 0.9f)));
                float relit = LitFloor + (1f - LitFloor) * Ease((t - (Low + 0.45f)) / (Answer - 0.1f - (Low + 0.45f)));
                up.Tint(relit, stand);
            }

            if (_shape == null) return;
            float rise = Ease((t - WallFrom - 0.3f) / 2.2f);
            float gone = Ease((t - (Break + 0.3f)) / 0.9f);
            Vector2 sink = new Vector2(0f, -80f * (1f - rise) - 60f * gone);
            float hurt = Win(t, Answer + 0.6f, Answer + 0.8f, Break, Break + 0.5f);
            PoseShape(_shape, t, sink, Strike, Answer, Break);
            _shape.Silhouette(rise * (1f - gone), 0.06f * hurt);
            if (_rim == null) return;
            PoseShape(_rim, t, sink, Strike, Answer, Break);
            _rim.Rt.gameObject.SetActive(_shape.Img.gameObject.activeSelf);
            _rim.Img.color = new Color(0.8f, 0.3f, 0.09f, (0.55f + 0.35f * hurt) * rise * (1f - gone));
        }

        private static void PoseShape(Sprite2D s, float t, Vector2 sink, float strike, float answer, float brk)
        {
            s.Rt.anchoredPosition = s.Home + sink;
            if (t < strike) s.Pose("idle", t - WallFrom, true);
            else if (t < answer + 0.6f) s.Pose(t < strike + 2.2f ? "skill" : "idle", t < strike + 2.2f ? t - strike : t - strike - 2.2f, t >= strike + 2.2f);
            else if (t < brk) s.Pose("hit_reaction", t - (answer + 0.6f), false);
            else s.Pose("death", t - brk, false);
        }

        // ------------------------------------------------------------------ the battle

        private void ShowBattle()
        {
            GuildBattleRun run = new GuildBattleRun();
            run.Stage = _stage;
            run.Result = _result;
            run.IsReplay = true;
            run.Home = false;
            run.Label = _stage.Name;
            run.PrimaryLabel = "CONTINUE";
            _app.Router.Battle.SetGuildRun(run);
            _app.Router.Show(ScreenId.Battle);
            Debug.Log("CINEMATIC: battle shown at " + BattleShowAt + " s, a replay of " + _stage.Id);
        }

        private void DriveBattle(int f, float t)
        {
            BattleScreen screen = _app.Router.Battle;
            HideHud(screen);
            if (_world == null) _world = UnityEngine.Object.FindFirstObjectByType<BattleStage>();
            if (_world == null) return;
            _cam = _world.Camera;

            for (int i = 0; i < _world.Actors.Count; i++)
            {
                UnitActor a = _world.Actors[i];
                if (a == null || a.Rig == null || a.Snapshot == null || a.Snapshot.IsPlayer) continue;
                for (int m = 0; m < a.Rig.Materials.Count; m++) a.Rig.Materials[m].SetColor("_Color", Shadow);
                a.Rig.SetFlashColor(new Color(0.45f, 0.13f, 0.05f, 1f));
            }

            Slowdown(screen, f, t);

            if (t < BattleFrom || _cam == null) return;
            if (!_camBased)
            {
                _camBased = true;
                _camHome = _cam.transform.localPosition;
                _orthoHome = _cam.orthographicSize;
                Debug.Log("CINEMATIC: battle camera home " + _camHome + ", ortho " + _orthoHome + ", rect " + _cam.rect
                          + ", played " + screen.PlayedEventIndex + " of " + screen.EventCount);
            }
            float s = Ease((t - BattleFrom) / (FusionFrom - BattleFrom));
            // A slow push that leans toward the squad's side and comes mostly off the sky: the heroes grow while both lines and
            // the numbers over the enemies stay in frame.
            float zoom = Mathf.Lerp(0.9f, 0.8f, s);
            float dx = -(1f - zoom) * _orthoHome * _cam.aspect * 0.3f;
            float dy = -(1f - zoom) * _orthoHome * 0.85f;
            _cam.orthographicSize = _orthoHome * zoom;
            _cam.transform.localPosition = _camHome + _cam.transform.localRotation * new Vector3(dx, dy, 0f);
        }

        /// <summary>Slow motion on up to three of the squad's biggest blows. It starts on the attack or cast that leads into the
        /// blow and lets go about a second after the number lands, ramping both ways so nothing snaps.</summary>
        private void Slowdown(BattleScreen screen, int f, float t)
        {
            int played = screen.PlayedEventIndex;
            float target = BaseSpeed;
            int first = Mathf.RoundToInt((BattleFrom + 0.6f) * Fps), last = Mathf.RoundToInt((FusionFrom - 3f) * Fps);
            // The picks are made when the window opens, from the blows still to come, so none of them is spent before it.
            if (f == first) FindBigHits(played + 1);
            if (f == last) Debug.Log("CINEMATIC: slow motion window closes at frame " + f + ", played " + played + " of " + screen.EventCount);
            if (_slowIndex >= 0)
            {
                if (played >= _bigHits[_slowIndex] && _slowHitAt < 0) _slowHitAt = f;
                bool over = (_slowHitAt >= 0 && f - _slowHitAt > 36) || f - _slowStart > 90;
                if (over)
                {
                    Debug.Log("CINEMATIC: slow motion " + _slowCount + " ends at frame " + f);
                    _slowIndex = -1;
                    _slowEnd = f;
                }
                else target = SlowSpeed;
            }
            else if (_slowCount < 3 && f >= first && f <= last && f - _slowEnd > 50)
            {
                for (int i = 0; i < _bigHits.Count; i++)
                {
                    if (_bigHits[i] <= played) continue;
                    if (played >= _bigLeads[i])
                    {
                        _slowIndex = i;
                        _slowStart = f;
                        _slowHitAt = -1;
                        _slowCount++;
                        target = SlowSpeed;
                        BattleEvent ev = _result.Events[_bigHits[i]];
                        Debug.Log("CINEMATIC: slow motion " + _slowCount + " at frame " + f + " (" + t.ToString("F2", CultureInfo.InvariantCulture)
                                  + " s) for event " + _bigHits[i] + ", " + ev.Value + (ev.Critical ? " crit" : " skill"));
                    }
                    break;
                }
            }
            _speedNow = Mathf.MoveTowards(_speedNow, target, target < _speedNow ? 0.13f : 0.07f);
            screen.SpeedForCapture = _speedNow;
        }

        /// <summary>Everything on the battle screen's root but the floating numbers and the ability callout is scaled to nothing
        /// (never deactivated, so no coroutine of the screen loses its host).</summary>
        private void HideHud(BattleScreen screen)
        {
            if (screen == null || screen.Root == null) return;
            string names = "";
            for (int i = 0; i < screen.Root.childCount; i++)
            {
                Transform c = screen.Root.GetChild(i);
                bool keep = c.name == "FloatingText" || c.name == "Callout";
                c.localScale = keep ? Vector3.one : Vector3.zero;
                names += (names.Length > 0 ? ", " : "") + c.name + (keep ? " (kept)" : "");
            }
            if (!_hudLogged) { _hudLogged = true; Debug.Log("CINEMATIC: battle root children: " + names); }
        }

        // ------------------------------------------------------------------ drawn figures

        /// <summary>A sprite-sheet figure on a RawImage: the battle's clips, posed as a pure function of a clip and a time, with
        /// the feet held on one point across clips and the figure scaled to a height measured off its idle fit.</summary>
        private sealed class Sprite2D
        {
            public RectTransform Rt;
            public RawImage Img;
            public Vector2 Home;
            public int Order;
            private string _sprite;
            private bool _flip;
            private float _scale;
            private float _foot;
            private readonly Dictionary<string, SpriteAnimClip> _clips = new Dictionary<string, SpriteAnimClip>();

            /// <summary>A squad figure, always turned to the right (toward the enemy side of the frame).</summary>
            public static Sprite2D Make(HeroDef def, RectTransform parent, float figureHeight)
            {
                if (!Drawn(def)) { Debug.LogWarning("CINEMATIC: " + (def != null ? def.Id : "a missing hero") + " has no drawn art, cut from the shot"); return null; }
                return MakeFor(def.Visual.Sprite, parent, figureHeight, HeroDrawnFacingRight, true);
            }

            /// <summary>The facing is decided here from the way the sheet is drawn, never from spriteMirror. UnitRig.SpriteFlipped
            /// answers for a 3D quad that the battle camera sees from behind, where flip true shows the art AS DRAWN; a RawImage
            /// has no back face, so feeding it that answer mirrored every figure (R88 drew the squad facing left and the shape
            /// facing right). Here the cell is mirrored exactly when the drawn facing differs from the wanted one.</summary>
            public static Sprite2D MakeFor(string sprite, RectTransform parent, float figureHeight, bool drawnFacingRight, bool facingRight)
            {
                SpriteAnimClip idle = string.IsNullOrEmpty(sprite) ? null : BattleAssets.UnitAnimClip(sprite, BattleClips.Idle);
                if (idle == null) { Debug.LogWarning("CINEMATIC: no idle clip for " + sprite + ", cut from the shot"); return null; }
                Sprite2D s = new Sprite2D();
                s._sprite = sprite;
                s._clips[BattleClips.Idle] = idle;
                s._flip = drawnFacingRight != facingRight;
                Debug.Log("CINEMATIC: figure " + sprite + " drawn facing " + (drawnFacingRight ? "right" : "left") + ", shown facing "
                          + (facingRight ? "right" : "left") + (s._flip ? " (mirrored)" : " (as drawn)"));
                HeroIdleFit.Margins m;
                float body = HeroIdleFit.TryGet(sprite, out m) ? Mathf.Clamp(1f - m.Top - m.Bottom, 0.3f, 1f) : 0.72f;
                s._scale = figureHeight / (idle.FrameHeight * body);
                s._foot = idle.FootFraction >= 0f ? idle.FootFraction : 0.2f;
                GameObject go = new GameObject("Figure " + sprite);
                s.Rt = go.AddComponent<RectTransform>();
                s.Rt.SetParent(parent, false);
                s.Rt.anchorMin = new Vector2(0.5f, 0.5f);
                s.Rt.anchorMax = new Vector2(0.5f, 0.5f);
                s.Img = go.AddComponent<RawImage>();
                s.Img.raycastTarget = false;
                s.Pose(BattleClips.Idle, 0f, true);
                return s;
            }

            private SpriteAnimClip Clip(string id)
            {
                SpriteAnimClip c;
                if (!_clips.TryGetValue(id, out c))
                {
                    c = BattleAssets.UnitAnimClip(_sprite, id);
                    _clips[id] = c;
                }
                return c != null ? c : _clips[BattleClips.Idle];
            }

            public void Pose(string clipId, float time, bool loop)
            {
                SpriteAnimClip c = Clip(clipId);
                int count = Mathf.Max(1, c.FrameCount);
                float speed = c.PlaybackSpeed > 0f ? c.PlaybackSpeed : 1f;
                int local = Mathf.Max(0, (int)(Mathf.Max(0f, time) * c.Fps * speed));
                local = loop ? local % count : Mathf.Min(local, count - 1);
                int index = c.StartFrame + local;
                float w = 1f / c.Columns, h = 1f / c.Rows;
                float x = (index % c.Columns) * w, y = 1f - (index / c.Columns + 1) * h;
                Img.texture = c.Texture;
                Img.uvRect = _flip ? new Rect(x + w, y, -w, h) : new Rect(x, y, w, h);
                Rt.sizeDelta = new Vector2(c.FrameWidth * _scale, c.FrameHeight * _scale);
                Rt.pivot = new Vector2(0.5f, c.FootFraction >= 0f ? c.FootFraction : _foot);
            }

            /// <summary>light 0 is a black silhouette, 1 the painted figure.</summary>
            public void Tint(float light, float alpha)
            {
                Img.color = new Color(light, light * 0.97f + 0.0f, light * 0.94f, alpha);
                Img.gameObject.SetActive(alpha > 0.001f);
            }

            public void Silhouette(float alpha, float glow)
            {
                Img.color = new Color(Shadow.r + glow * 3f, Shadow.g + glow, Shadow.b, alpha);
                Img.gameObject.SetActive(alpha > 0.001f);
            }
        }

        private sealed class Ember2D
        {
            private RawImage _img;
            private float _x, _phase, _speed, _size, _sway, _swayF, _flick, _heat;
            private Vector2 _dir;

            public static Ember2D Make(RectTransform parent, Texture dot, Rng rng, bool burst)
            {
                Ember2D e = new Ember2D();
                GameObject go = new GameObject(burst ? "Burst" : "Ember");
                RectTransform rt = go.AddComponent<RectTransform>();
                rt.SetParent(parent, false);
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                e._img = go.AddComponent<RawImage>();
                e._img.texture = dot;
                e._img.raycastTarget = false;
                float depth = rng.Next();
                e._x = rng.Range(-1050f, 1050f);
                e._phase = rng.Next();
                e._speed = Mathf.Lerp(28f, 95f, depth);
                e._size = Mathf.Lerp(5f, 17f, depth * depth);
                e._sway = rng.Range(10f, 45f);
                e._swayF = rng.Range(0.25f, 0.9f);
                e._flick = rng.Range(0f, 6.28f);
                e._heat = rng.Next();
                float angle = rng.Range(0.35f, 2.8f);
                e._dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * rng.Range(120f, 420f);
                return e;
            }

            private Color Hue(float a)
            {
                Color c = Color.Lerp(Ember, new Color(1f, 0.85f, 0.45f, 1f), _heat * 0.6f);
                c.a = a;
                return c;
            }

            public void Pose(float t, float alpha)
            {
                if (alpha <= 0.001f) { _img.gameObject.SetActive(false); return; }
                _img.gameObject.SetActive(true);
                float y = -600f + Mathf.Repeat(_phase * 1200f + _speed * t, 1200f);
                float x = _x + Mathf.Sin(t * _swayF + _flick) * _sway + t * 6f;
                float life = Mathf.Clamp01((540f - y) / 300f) * Mathf.Clamp01((y + 600f) / 120f);
                float flicker = 0.65f + 0.35f * Mathf.Sin(t * 3.1f + _flick * 2f);
                _img.rectTransform.anchoredPosition = new Vector2(x, y);
                _img.rectTransform.sizeDelta = new Vector2(_size, _size);
                _img.color = Hue(alpha * life * flicker);
            }

            public void PoseBurst(float age, float alpha)
            {
                if (age <= 0f || age > 2.2f || alpha <= 0f) { _img.gameObject.SetActive(false); return; }
                _img.gameObject.SetActive(true);
                float k = 1f - Mathf.Exp(-age * 1.6f);
                Vector2 p = new Vector2(430f, 20f) + _dir * k + new Vector2(0f, 60f * age);
                _img.rectTransform.anchoredPosition = p;
                _img.rectTransform.sizeDelta = new Vector2(_size * 1.4f, _size * 1.4f);
                _img.color = Hue(alpha * (1f - Mathf.Clamp01(age / 2.2f)) * (0.7f + 0.3f * Mathf.Sin(age * 9f + _flick)));
            }
        }

        /// <summary>xorshift32, so the embers come from the seed and from nothing else.</summary>
        private sealed class Rng
        {
            private uint _s;
            public Rng(int seed) { _s = seed == 0 ? 2463534242u : (uint)seed; }
            public float Next()
            {
                _s ^= _s << 13;
                _s ^= _s >> 17;
                _s ^= _s << 5;
                return (_s & 0xFFFFFFu) / 16777216f;
            }
            public float Range(float a, float b) { return a + (b - a) * Next(); }
        }
    }
}
#endif
