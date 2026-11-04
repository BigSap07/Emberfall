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
    /// Emberfall closed alpha trailer v3: a recut of the engine-rendered R91 cinematic (Assets/Editor/CinematicTrailer.cs, which
    /// this file copies, because that director is sealed and its dispatcher lives in Assets/Editor). Driven by TrailerV3Runner.
    ///
    /// V3 CHANGES. Letterbox exactly 2.39:1 (138.3 px bars in 1920x1080), kept on every section but the two ceremonies, which keep
    /// their own full height layout. The five heroes walk into the staged scene one by one (the sheets ship no walk clip, so the
    /// idle clip slides in with a stride bob), each lit on arrival and followed by its name and epithet card. One strong, slow
    /// god ray over the world. Four narrator lines in all, second person. Frames go to EMBERFALL_TRAILER_V3_OUT (default
    /// D:\Emberfall\Trailer\out3rames); _FROM, _TO and _STEP limit which frames are written, every frame is still played.
    ///
    /// Everything else is as R91: scratch identity only, the battle a real BattleScreen replay of a CombatSimulation record, enemies
    /// darkened to silhouettes in fog, no HUD, no shake, dips to black on every cut and no white flash.
    /// The timeline: every overlay value is a pure function of the frame number; the battle is the one stateful layer, and it is
    /// deterministic because its record is fixed and its clock is the capture clock.
    /// </summary>
    internal sealed class TrailerV3Director
    {
        public const int Fps = 30;
        public const int TotalFrames = 1600;

        /// <summary>The five the trailer follows: the harness's pinned line, every one with delivered art.</summary>
        public static readonly string[] Squad =
        {
            "kael_the_unyielding", "aeron_the_unbroken_stride", "nereia_the_field_medic",
            "seraphine_the_closed_volume", "isolde_the_slow_fading",
        };

        // V3: the forest gate. Every ch2 stage but the last carries the "crossing" backdrop; ch2_9 (The Hollowed Road) is the one asked
        // for, the others only stand in when no five-a-side fight turns up on it.
        private static readonly string[] BattleStages = { "ch2_9", "ch2_8", "ch2_7", "ch2_5", "ch2_3" };
        private const string FusionHero = "mireth_the_erased_name";
        private const string AscendHero = "hale_the_relentless_hunter";
        private const string WallBoss = "the_shepherd";

        // Section and shot boundaries, in seconds. The cue sheet (Builds\Trailer\CUE-SHEET.md) is written against these.
        // V7: the fusion reveal runs 6.0 s (it was 4.5), the ceremony clock slowed through the build and the reveal so the card
        // is settled from about 2.8 s into the shot and reads for about 3.2 s. The 1.5 s are added, so the total is 1600 frames
        // and the ascension, the wall and the title (all unchanged in length) start 45 frames later.
        // V5: the fusion reveal runs 4.5 s (it was 3.0), the card settled for 2.4 s, and the 1.5 s come out of the title card's
        // static hold (8.5 s to 7.0 s), so the total stays 1555 frames. Ascension, wall and title keep their lengths.
        // V4: the hook runs 6.5 s (it was 3.93), the first hero is lit within 2 s of the world cut, the world is 10.93 s (it was
        // 13.2) and the fight span is the same 10.9 s. Every boundary sits on a frame (frame / Fps), and the walls and the title
        // follow it unchanged in length. The music (cue sheet v4) is cut against these times.
        private const float WorldFrom = 195f / Fps;
        private const float BattleShowAt = 373f / Fps;
        private const float BattleFrom = 523f / Fps;
        private const float FusionFrom = 850f / Fps;
        private const float AscendFrom = 1030f / Fps;
        private const float WallFrom = 1120f / Fps;
        private const float TitleFrom = 1390f / Fps;

        /// <summary>V4: the fight span is a montage of captured clips composited afterwards (ffmpeg), so the director draws no
        /// battle there: black under the bars, the narrator line only, which the composite lays over the clips.</summary>
        private const bool ClipMontage = true;

        /// <summary>The fight montage (R91): four shots at the one wide scale FitMontage picks, the whole squad left and the
        /// dark line right in every one, each a slow eased sideways dolly, alternating direction. No close-up, no whip pan, no
        /// punch in. Each cut sits in a short dip toward black. The cuts are placed so each slow beat plays inside one shot (B
        /// holds the first, C the second; the times are in the log and the cue sheet).</summary>
        private static readonly float[] ShotAt = { BattleFrom, BattleFrom + 2.1f, BattleFrom + 4.9f, BattleFrom + 8.9f, FusionFrom };
        private static readonly string[] ShotName = { "A wide, dolly right", "B wide, dolly left", "C wide, dolly right", "D wide, dolly left" };

        // 1080 - 2 * 138.3 = 803.4 and 1920 / 803.4 = 2.39: the picture band is exactly 2.39:1 inside 1920x1080.
        private const float LetterboxHeight = 138.3f;
        private const int ReachableEvents = 30;
        private const float BaseSpeed = 2.5f;
        private const float SlowSpeed = 0.6f;
        private const int SlowBeats = 2;

        private static readonly Color Ember = new Color(1f, 0.55f, 0.22f, 1f);
        private static readonly Color Bone = new Color(0.93f, 0.88f, 0.82f, 1f);
        private static readonly Color Shadow = new Color(0.035f, 0.028f, 0.04f, 1f);
        // V6 contact shadow under the drawn figures (the numbers of UnitRig's, see Sprite2D.WithShadow).
        private const float ShadowAlpha = UnitRig.ContactAlpha, ShadowSpriteShare = 0.6f, ShadowFloorForeshorten = 0.47f;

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
        private RawImage _bgRuins, _bgHook, _bgWall, _bgFusion, _bgAscend;
        private RawImage _fogLow, _fogRight;
        private RawImage _shafts;
        private RectTransform _rayHost;
        private RawImage _godRay;
        private RectTransform _heroLayer, _hookLayer, _wallLayer;
        private RectTransform _emberLayer, _bokehLayer;
        private RectTransform _fusionHost, _ascendHost;
        private Image _grade;
        private Image _dim;
        private RawImage _vignette, _grain;
        private Image _letterTop, _letterBottom;
        private Text _captionOpen, _captionOpen2, _captionWorld, _captionWorld2, _captionBattle, _captionWall, _title, _subtitle, _playtest;
        private RawImage _titleGlow;
        private Image _fade;

        private readonly List<Sprite2D> _intro = new List<Sprite2D>();
        private readonly List<Sprite2D> _introRim = new List<Sprite2D>();
        private readonly List<NameTitle> _names = new List<NameTitle>();
        private readonly List<Sprite2D> _wall = new List<Sprite2D>();
        private readonly List<Sprite2D> _wallUp = new List<Sprite2D>();
        private Sprite2D _shape, _rim;
        private Sprite2D _hookHero, _hookHeroRim, _hookShape, _hookShapeRim;
        private const float ShapeHeight = 620f;

        // The way the sheets are drawn (DESIGN-ART-DELIVERY section 6: heroes turned right, enemies turned left). R89 read it
        // off the pixels of the five squad sheets and of the_shepherd and the ch2_9 enemies: every clip agrees. The trailer
        // turns the squad right and the shape left from these, whatever spriteMirror says.
        private const bool HeroDrawnFacingRight = true;
        private const bool EnemyDrawnFacingRight = false;
        private readonly List<Ember2D> _embers = new List<Ember2D>();
        private readonly List<Ember2D> _burst = new List<Ember2D>();
        private readonly List<Ember2D> _bokeh = new List<Ember2D>();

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
        private int _shot = -1;
        private bool _hudLogged;
        private bool _shakeWas;

        public const string OutVariable = "EMBERFALL_TRAILER_V3_OUT";
        public const string FromVariable = "EMBERFALL_TRAILER_V3_FROM";
        public const string ToVariable = "EMBERFALL_TRAILER_V3_TO";
        public const string StepVariable = "EMBERFALL_TRAILER_V3_STEP";

        public TrailerV3Director(GameApp app, int seed)
        {
            _app = app;
            _seed = seed;
            OutDir = Env(OutVariable, @"D:\Emberfall\Trailer\out\v3\frames");
            _from = Mathf.Clamp(EnvInt(FromVariable, 0), 0, TotalFrames - 1);
            _to = Mathf.Clamp(EnvInt(ToVariable, TotalFrames - 1), _from, TotalFrames - 1);
            _step = Mathf.Max(1, EnvInt(StepVariable, 1));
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
                for (int k = 0; k < 16; k++)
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
                if (_result != null) break;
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
            // R90: the SlowBeats heaviest, at least six events apart so two beats never run into each other, then put back in
            // fight order. Ties go to the earlier blow, so the pick is a function of the record alone.
            List<int> order = new List<int>();
            for (int i = 0; i < hits.Count; i++) order.Add(i);
            order.Sort(delegate (int x, int y) { return weight[x] != weight[y] ? weight[y].CompareTo(weight[x]) : x.CompareTo(y); });
            List<int> chosen = new List<int>();
            for (int n = 0; n < order.Count && chosen.Count < SlowBeats; n++)
            {
                bool near = false;
                for (int c = 0; c < chosen.Count; c++) if (Mathf.Abs(hits[order[n]] - hits[chosen[c]]) < 6) near = true;
                if (!near) chosen.Add(order[n]);
            }
            chosen.Sort();
            string picks = "";
            for (int c = 0; c < chosen.Count; c++)
            {
                _bigHits.Add(hits[chosen[c]]);
                _bigLeads.Add(leads[chosen[c]]);
                picks += (picks.Length > 0 ? ", " : "") + "event " + hits[chosen[c]] + " weight " + weight[chosen[c]];
            }
            Debug.Log("CINEMATIC: squad blows from event " + start + " in reach " + hits.Count + " (crits " + crits + ", skill hits " + skills
                      + "), picked the " + _bigHits.Count + " heaviest: " + picks);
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
            // The paintings are softened for depth (the pipeline has no depth of field): the world's ruins a little, the hook's
            // image more, the ceremony grounds most. The figures in front of them stay sharp.
            _bgRuins = Backdrop("Ruins", Soft(Resources.Load<Texture2D>("Backgrounds/ember"), 720));
            _bgHook = Backdrop("Hook", Soft(Resources.Load<Texture2D>("Backgrounds/crossing_boss"), 480));
            _bgWall = Backdrop("Wall", Resources.Load<Texture2D>("Backgrounds/crossing_boss"));
            _bgFusion = Backdrop("FusionBack", Soft(Resources.Load<Texture2D>("Backgrounds/old_kingdom"), 240));
            _bgAscend = Backdrop("AscendBack", Soft(Resources.Load<Texture2D>("Backgrounds/ashen"), 240));
            _shafts = Raw("Shafts", _root, ShaftTexture(512, 256, _seed + 3));

            // The god ray (v3): one strong shaft from the low sun, behind the heroes so each one reads against it. It rides the
            // painting's own zoom and pan, and drifts very slowly; its alpha is a plain fade in and out, never a pulse.
            _rayHost = Node("GodRayHost", _root);
            _godRay = Raw("GodRay", _rayHost, GodRayTexture(160, 512));
            RectTransform rr = _godRay.rectTransform;
            rr.anchorMin = new Vector2(0.5f, 0.5f);
            rr.anchorMax = new Vector2(0.5f, 0.5f);
            rr.pivot = new Vector2(0.5f, 1f);
            rr.sizeDelta = new Vector2(RayWidth, RayLength);
            _heroLayer = Node("Heroes", _root);
            _hookLayer = Node("Hook", _root);
            _wallLayer = Node("Wall", _root);
            _fogRight = Raw("FogRight", _root, fogRight);
            _fogLow = Raw("FogLow", _root, fogLow);
            _emberLayer = Node("Embers", _root);

            HeroIdleFitLoad();
            ContentDatabase content = _app.Session.Content;
            for (int i = 0; i < Squad.Length; i++)
            {
                HeroDef def = content.GetHero(Squad[i]);
                // The rim: the same figure a little larger, in ember, drawn first so only its edge shows past the hero.
                Sprite2D rim = Sprite2D.Make(def, _heroLayer, FigureHeight * 1.035f);
                Sprite2D s = Sprite2D.Make(def, _heroLayer, FigureHeight);
                if (s == null || rim == null) continue;
                s.WithShadow();
                s.Home = new Vector2(IntroX(i), FeetY);
                s.Order = i;
                rim.Home = s.Home + new Vector2(-5f, -3f);
                rim.Order = i;
                _intro.Add(s);
                _introRim.Add(rim);
            }
            // The wall line: two ranks, the back one a little smaller and higher.
            Vector2[] wallAt = { new Vector2(-640f, -360f), new Vector2(-280f, -360f), new Vector2(-830f, -270f),
                                 new Vector2(-470f, -270f), new Vector2(-110f, -270f) };
            float[] wallH = { 370f, 370f, 320f, 320f, 320f };
            int[] drawOrder = { 2, 3, 4, 0, 1 };
            for (int n = 0; n < drawOrder.Length; n++)
            {
                int i = drawOrder[n];
                HeroDef def = content.GetHero(Squad[i]);
                Sprite2D s = Sprite2D.Make(def, _wallLayer, wallH[i]);
                if (s == null) continue;
                s.Home = wallAt[i];
                s.Order = i;
                _wall.Add(s);
                // The same hero standing, drawn just above its fallen self: the rise crossfades from one to the other in the dark.
                Sprite2D up = Sprite2D.Make(def, _wallLayer, wallH[i]);
                up.WithShadow();
                up.Home = wallAt[i];
                up.Order = i;
                _wallUp.Add(up);
            }
            EnemyDef boss = content.GetEnemy(WallBoss);
            // The shape is a silhouette with an ember rim: a slightly larger copy behind it, so its edge reads on the dark painting.
            if (boss != null) _shape = Sprite2D.MakeFor(boss.Visual.Sprite, _wallLayer, ShapeHeight, EnemyDrawnFacingRight, false);
            if (boss != null) _rim = Sprite2D.MakeFor(boss.Visual.Sprite, _wallLayer, ShapeHeight * 1.03f, EnemyDrawnFacingRight, false);
            if (_shape != null) { _shape.Home = new Vector2(540f, -400f); _shape.Rt.SetAsFirstSibling(); }
            if (_rim != null) { _rim.Home = new Vector2(540f, -404f); _rim.Rt.SetAsFirstSibling(); }

            // The hook's one image: the shape over the crossing and the first hero facing it, both rim lit.
            if (boss != null) _hookShapeRim = Sprite2D.MakeFor(boss.Visual.Sprite, _hookLayer, 700f * 1.03f, EnemyDrawnFacingRight, false);
            if (boss != null) _hookShape = Sprite2D.MakeFor(boss.Visual.Sprite, _hookLayer, 700f, EnemyDrawnFacingRight, false);
            _hookHeroRim = Sprite2D.Make(content.GetHero(Squad[0]), _hookLayer, 430f * 1.035f);
            _hookHero = Sprite2D.Make(content.GetHero(Squad[0]), _hookLayer, 430f);
            if (_hookHero != null) _hookHero.WithShadow();
            if (_hookShape != null) { _hookShape.Home = new Vector2(430f, -430f); _hookShapeRim.Home = new Vector2(430f, -434f); }
            if (_hookHero != null) { _hookHero.Home = new Vector2(-470f, -400f); _hookHeroRim.Home = new Vector2(-476f, -403f); }
            Debug.Log("CINEMATIC: intro heroes " + _intro.Count + ", wall heroes " + _wall.Count + ", shape " + (_shape != null)
                      + ", hook hero " + (_hookHero != null) + ", hook shape " + (_hookShape != null));

            Rng rng = new Rng(_seed * 31 + 5);
            for (int i = 0; i < 90; i++) _embers.Add(Ember2D.Make(_emberLayer, dot, rng, false));
            for (int i = 0; i < 46; i++) _burst.Add(Ember2D.Make(_emberLayer, dot, rng, true));

            _fusionHost = Node("FusionHost", _root);
            _ascendHost = Node("AscendHost", _root);
            _fusion = CeremonyPlayer.Build(_fusionHost);
            _ascend = CeremonyPlayer.Build(_ascendHost);

            // Out of focus embers close to the lens: few, large, soft, on the fastest plane.
            _bokehLayer = Node("Bokeh", _root);
            for (int i = 0; i < 9; i++) _bokeh.Add(Ember2D.MakeBokeh(_bokehLayer, dot, rng));

            _grade = Solid("Grade", _root, Color.clear);
            _dim = Solid("Dim", _root, Color.black);
            _vignette = Raw("Vignette", _root, VignetteTexture(256, 144));
            _grain = Raw("Grain", _root, GrainTexture(256, _seed + 11));
            _letterTop = Solid("LetterTop", _root, Color.black);
            Pin(_letterTop.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), LetterboxHeight);
            _letterBottom = Solid("LetterBottom", _root, Color.black);
            Pin(_letterBottom.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), LetterboxHeight);

            // Name titles for all five (R91), one style: the painted portrait, the name and the epithet, over the hero as it is lit.
            for (int i = 0; i < Squad.Length; i++)
            {
                HeroDef def = content.GetHero(Squad[i]);
                if (def == null || !Widgets.HasPortraitArt(def)) { Debug.LogWarning("CINEMATIC: no portrait art for " + Squad[i] + ", no title"); continue; }
                _names.Add(NameTitle.Make(_root, def, i, cinzel));
                Debug.Log("CINEMATIC: title " + def.Id + " reads " + _names[_names.Count - 1].Text + ", block " + _names[_names.Count - 1].Width.ToString("F0", CultureInfo.InvariantCulture) + " px wide");
            }

            _captionOpen = Label("CaptionOpen", cinzel, 50, Bone, new Vector2(0f, 0f));
            _captionOpen.text = "The world ended.";
            _captionOpen.rectTransform.anchoredPosition = new Vector2(0f, CaptionHookY);
            _captionOpen2 = Label("CaptionOpen2", cinzel, 50, Bone, new Vector2(0f, CaptionHookY));
            _captionOpen2.text = "Time turned back.";
            // V3: the narrator lines sit inside the 2.39:1 picture (the old wall line was under the bottom bar).
            _captionWorld = Label("CaptionWorld", cinzel, 46, Bone, new Vector2(0f, CaptionWorldY));
            _captionWorld.text = "They don't remember you.";
            // V5: the second line sits right of centre; Nereia's name block is centred while it is up and the first line's centre would cross it.
            _captionWorld2 = Label("CaptionWorld2", cinzel, 46, Bone, new Vector2(CaptionWorld2X, CaptionWorldY));
            _captionWorld2.text = "You remember them.";
            _captionBattle = Label("CaptionBattle", cinzel, 46, Bone, new Vector2(0f, CaptionBattleY));
            _captionBattle.text = "Gather them again.";
            _captionWall = Label("CaptionWall", cinzel, 44, Bone, new Vector2(0f, CaptionWallY));
            _captionWall.text = "This time, end it differently.";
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
            // The bars go on top of everything: the title glow is stretch-anchored and reached into them (about 12/255), and the
            // bars must be pure black. Nothing is meant to draw over them.
            _letterTop.rectTransform.SetAsLastSibling();
            _letterBottom.rectTransform.SetAsLastSibling();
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

        /// <summary>Light shafts: a few soft diagonal beams falling from the upper left, brightest at the top, faded along their
        /// length. Drawn in a warm tint at low alpha and drifted sideways, never pulsed.</summary>
        private static Texture2D ShaftTexture(int w, int h, int seed)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];
            float[] at = { 0.12f, 0.31f, 0.47f, 0.66f, 0.83f };
            float[] width = { 0.05f, 0.09f, 0.035f, 0.07f, 0.045f };
            float[] power = { 0.7f, 1f, 0.55f, 0.85f, 0.5f };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w, v = (float)y / h;
                    // Slanted: a beam's centre moves right as it falls.
                    float slant = u - (1f - v) * 0.35f;
                    float a = 0f;
                    for (int b = 0; b < at.Length; b++)
                    {
                        float d = Mathf.Abs(slant - at[b] + 0.15f * Hash(b, 0, seed)) / width[b];
                        a += power[b] * Mathf.Exp(-d * d);
                    }
                    a *= Mathf.SmoothStep(0f, 1f, v) * 0.9f + 0.1f;
                    px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply();
            return tex;
        }

        /// <summary>The god ray: one long soft beam, u across and v along (v 1 at the sun end). A wide soft body, a brighter core
        /// and a few fine streaks of dust, bright at the sun and faded out toward the far end. Static; the beam only drifts.</summary>
        private static Texture2D GodRayTexture(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                    float d = (u - 0.5f) * 2f;
                    // The beam widens a little as it falls from the sun.
                    float spread = Mathf.Lerp(1.35f, 0.8f, v);
                    float dd = d * spread;
                    float body = Mathf.Exp(-(dd * dd) / 0.38f);
                    float core = Mathf.Exp(-(dd * dd) / 0.07f);
                    float streak = 0.82f + 0.18f * Mathf.Sin(u * 61f + 2.1f * Mathf.Sin(u * 17f)) * Mathf.Sin(u * 23f + 1f);
                    float along = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.3f, v)) * (0.45f + 0.55f * v);
                    float edge = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.8f, 1f, Mathf.Abs(d)));
                    // Soft start at the sun end too: without it the beam's top edge is a hard diagonal line across the sky.
                    float head = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.92f, 1f, v));
                    float a = (0.55f * body + 0.5f * core) * streak * along * edge * head;
                    px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply();
            return tex;
        }

        /// <summary>Film grain: hashed noise, light and dark specks around transparent grey. The frame picks a hashed offset
        /// into it, so the grain moves every frame and is still a function of the frame number.</summary>
        private static Texture2D GrainTexture(int size, int seed)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float n = Hash(x, y, seed) - 0.5f;
                    float c = n > 0f ? 1f : 0f;
                    px[y * size + x] = new Color(c, c, c, Mathf.Abs(n) * 2f);
                }
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Point;
            tex.Apply();
            return tex;
        }

        /// <summary>A painted backdrop made soft: halved through render textures until it is about the given width, then drawn
        /// back up with bilinear filtering. The pipeline has no depth of field, so this is the depth cue.</summary>
        private static Texture Soft(Texture2D src, int width)
        {
            if (src == null) return null;
            Texture current = src;
            int w = src.width, h = src.height;
            while (w / 2 >= width)
            {
                w = Mathf.Max(1, w / 2);
                h = Mathf.Max(1, h / 2);
                RenderTexture rt = new RenderTexture(w, h, 0);
                rt.filterMode = FilterMode.Bilinear;
                Graphics.Blit(current, rt);
                current = rt;
            }
            if (w > width)
            {
                RenderTexture last = new RenderTexture(width, Mathf.Max(1, Mathf.RoundToInt(h * (float)width / w)), 0);
                last.filterMode = FilterMode.Bilinear;
                Graphics.Blit(current, last);
                current = last;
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
            Time.timeScale = 1f;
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

        /// <summary>A dip toward black centred on a cut: half seconds down and the same up, never a hard flash.</summary>
        private static float Dip(float t, float at, float half)
        {
            return Ease(1f - Mathf.Abs(t - at) / half);
        }

        // The world (v3): the squad walks in from the left edge one by one, Kael first. The sheets ship no walk clip, so the idle
        // clip plays quicker with a stride bob while the figure slides. The first in stops furthest right and the others stop
        // behind it, so nobody walks through anybody. Each hero is lit as it arrives and its name title follows, one after the
        // other, never overlapping.
        // V4: the first hero is already walking at the cut and is lit by 1.9 s; the rest follow 1.7 s apart.
        private static readonly float[] ArriveAt = { WorldFrom + 1.3f, WorldFrom + 3.0f, WorldFrom + 4.7f, WorldFrom + 6.4f, WorldFrom + 8.1f };
        private static readonly float[] LitAt = { WorldFrom + 1.1f, WorldFrom + 2.8f, WorldFrom + 4.5f, WorldFrom + 6.2f, WorldFrom + 7.9f };
        private const float NameFor = 1.7f;
        private const float WalkSpeed = 620f;        // canvas px per second
        private const float WalkFromX = -1180f;      // off the left edge at every point of the push
        private const float StrideHz = 1.9f;         // steps per second
        private const float StrideBob = 7f;          // px
        private const float StopFor = 0.45f;         // s of slowdown into the stop

        // Where the drawn squad stands in the world section (canvas units, 1920x1080 about the centre), and the title-safe frame
        // a title is held inside: 90 percent of the width, and below the top letterbox bar with a margin.
        private const float FeetY = -330f;
        private const float FigureHeight = 380f;
        private const float TitleGap = 26f;
        private const float SafeX = 864f;
        private const float SafeTop = 540f - LetterboxHeight - 30f;

        // Narrator lines, second person, four in all. Heights are canvas units about the centre, inside the picture band
        // (+-401.7 for the 138.3 px bars).
        private const float CaptionWorldY = 250f;
        private const float CaptionWorld2X = 470f;
        private const float CaptionBattleY = 300f;
        private const float CaptionWallY = 320f;

        // The god ray: the low sun in the ember painting (u 0.65, v 0.41 from the top, in canvas units about the centre), the beam
        // leaning down and to the left across the heroes' line.
        private static readonly Vector2 SunAt = new Vector2(288f, 97f);
        private const float RayWidth = 460f;
        private const float RayLength = 1700f;
        private const float RayAngle = -27f;
        private const float RayAlpha = 0.85f;

        // The hook: the lore line on black, then the one image (the shape over the crossing, the first hero facing it).
        private const float HookImageAt = 0.6f;
        private static readonly Color HookLift = new Color(1f, 0.86f, 0.78f, 1f);
        private const float CaptionHookY = 290f;

        private void Apply(int f)
        {
            float t = f / (float)Fps;
            bool hook = t < WorldFrom;
            bool world = t >= WorldFrom && t < BattleFrom;
            bool battle = t >= BattleFrom && t < FusionFrom;
            bool fusion = t >= FusionFrom && t < AscendFrom;
            bool ascend = t >= AscendFrom && t < WallFrom;
            bool wall = t >= WallFrom && t < TitleFrom;
            bool title = t >= TitleFrom;

            if (!ClipMontage && f == Mathf.RoundToInt(BattleShowAt * Fps)) ShowBattle();
            bool bare = battle && ClipMontage;
            if (f == Mathf.RoundToInt(FusionFrom * Fps)) _fusion.Play(_fusionInputs, _fusionReveal, null, Nothing);
            if (f == Mathf.RoundToInt(AscendFrom * Fps)) _ascend.Play(_ascendInputs, _ascendReveal, null, Nothing);

            _base.color = new Color(0f, 0f, 0f, battle && !ClipMontage ? 0f : 1f);

            // The hook.
            float hookIn = hook ? Win(t, HookImageAt, HookImageAt + 0.9f, 99f, 99f) : 0f;
            // V4: the slow push runs through the whole 4.6 s of the image, and the painting is lifted (it was 0.62, 0.5, 0.48) so
            // the hero and the shape read on a phone in a lit room; the ember mood stays in the wash, the rims and the embers.
            float hookPush = Ease((t - HookImageAt) / (WorldFrom - HookImageAt));
            SetBackdrop(_bgHook, hookIn, 1.06f + 0.06f * hookPush, new Vector2(-24f * hookPush, 10f * hookPush));
            _bgHook.color = new Color(HookLift.r, HookLift.g, HookLift.b, _bgHook.color.a);
            _hookLayer.gameObject.SetActive(hookIn > 0.001f);
            if (hookIn > 0.001f) PoseHook(t, hookIn, hookPush);

            // The world: one slow push held through the whole section, the paintings slowest, the heroes faster, the out of
            // focus embers fastest.
            float push = Mathf.Clamp01((t - WorldFrom) / (BattleFrom - WorldFrom));
            push = 0.5f * push + 0.5f * Ease(push);
            SetBackdrop(_bgRuins, world ? 1f : 0f, 1.05f + 0.08f * push, new Vector2(50f - 100f * push, 0f));
            _bgRuins.color = new Color(0.82f, 0.74f, 0.68f, _bgRuins.color.a);
            float ray = world ? Win(t, WorldFrom + 0.6f, WorldFrom + 3.2f, BattleFrom - 1.0f, BattleFrom - 0.25f) : 0f;
            SetRayHost(ray > 0.001f, 1.05f + 0.08f * push, new Vector2(50f - 100f * push, 0f));
            if (ray > 0.001f)
            {
                _godRay.rectTransform.anchoredPosition = SunAt + new Vector2(24f * Mathf.Sin(t * 0.11f + 1f), 0f);
                _godRay.rectTransform.localRotation = Quaternion.Euler(0f, 0f, RayAngle + 3.5f * Mathf.Sin(t * 0.16f));
                _godRay.color = new Color(1f, 0.78f, 0.5f, RayAlpha * ray);
            }
            _heroLayer.gameObject.SetActive(world);
            if (world) PoseWorld(t, push);
            for (int i = 0; i < _names.Count; i++)
            {
                NameTitle n = _names[i];
                float lit = LitAt[n.Order];
                // In once the hero is mostly lit, fully readable for 1.25 s, out just before the next one starts (NameFor apart).
                float a = world ? Win(t, lit + 0.25f, lit + 0.5f, lit + NameFor + 0.05f, lit + NameFor + 0.18f) : 0f;
                // Over its own hero's head: the block's bottom a little above the head, then held inside the title-safe frame.
                float scale = _heroLayer.localScale.x;
                float x = _heroLayer.anchoredPosition.x + IntroX(n.Order) * scale;
                float head = _heroLayer.anchoredPosition.y + (FeetY + FigureHeight) * scale;
                float half = n.Width * 0.5f;
                Vector2 at = new Vector2(Mathf.Clamp(x, -SafeX + half, SafeX - half),
                                         Mathf.Min(head + TitleGap - NameTitle.Bottom, SafeTop - NameTitle.Top - NameTitle.Rise));
                n.Pose(a, at, t - lit);
                if (a >= 1f && !n.Logged)
                {
                    n.Logged = true;
                    Debug.Log("CINEMATIC: title " + Squad[n.Order] + " full at " + t.ToString("F2", CultureInfo.InvariantCulture) + " s, hero x "
                              + x.ToString("F0", CultureInfo.InvariantCulture) + " head y " + head.ToString("F0", CultureInfo.InvariantCulture)
                              + ", block x " + (at.x - half).ToString("F0", CultureInfo.InvariantCulture) + ".." + (at.x + half).ToString("F0", CultureInfo.InvariantCulture)
                              + " y " + (at.y + NameTitle.Bottom).ToString("F0", CultureInfo.InvariantCulture) + ".." + (at.y + NameTitle.Top + NameTitle.Rise).ToString("F0", CultureInfo.InvariantCulture)
                              + " (safe x +-" + SafeX + ", top " + SafeTop + ")");
                }
            }

            // The wall.
            float wallPush = Ease((t - WallFrom) / (TitleFrom - WallFrom));
            SetBackdrop(_bgWall, wall ? 1f : 0f, 1.04f + 0.1f * wallPush, new Vector2(-30f * wallPush, 20f * wallPush));
            _wallLayer.gameObject.SetActive(wall);
            if (wall) PoseWall(t, wallPush);

            // Ceremonies, each over a softened painting, three seconds around the reveal.
            SetBackdrop(_bgFusion, fusion ? 0.5f : 0f, 1.08f + 0.04f * Ease((t - FusionFrom) / 6f), Vector2.zero);
            SetBackdrop(_bgAscend, ascend ? 0.5f : 0f, 1.08f + 0.04f * Ease((t - AscendFrom) / 3f), Vector2.zero);
            _bgFusion.color = new Color(0.55f, 0.5f, 0.6f, _bgFusion.color.a);
            _bgAscend.color = new Color(0.6f, 0.5f, 0.45f, _bgAscend.color.a);
            _fusionHost.gameObject.SetActive(fusion);
            _ascendHost.gameObject.SetActive(ascend);
            if (fusion) { _fusion.FreezeAt(FusionClockV7(t - FusionFrom)); HideContinue(_fusionHost); HoldFlash(_fusionHost); }
            if (ascend) { _ascend.FreezeAt(CeremonyClock(t - AscendFrom)); HideContinue(_ascendHost); HoldFlash(_ascendHost); }

            // Fog: low smoke across the world and the wall, a rising bank over the enemy side of the hook, the battle and the wall.
            _fogLow.color = new Color(1f, 1f, 1f, world || wall ? 0.85f : 0.3f * hookIn);
            _fogLow.uvRect = new Rect(t * 0.025f, 0f, 1.4f, 1f);
            _fogRight.color = new Color(1f, 1f, 1f, bare ? 0f : battle ? 0.55f : wall ? 0.75f : 0.3f * hookIn);
            _fogRight.uvRect = new Rect(0f, -t * 0.02f, 1f, 1f);

            // Light shafts over the paintings, drifting, never pulsing.
            float shafts = world ? 0.08f : wall ? 0.1f : 0.16f * hookIn;
            _shafts.color = new Color(1f, 0.78f, 0.5f, shafts);
            _shafts.gameObject.SetActive(shafts > 0.001f);
            _shafts.uvRect = new Rect(0.03f * Mathf.Sin(t * 0.15f), 0f, 1f, 1f);

            // Embers everywhere except over the ceremonies, and the burst when the shape breaks.
            float emberAlpha = fusion || ascend || bare ? 0f : battle ? 0.4f : title ? Ease((t - TitleFrom) / 1f) : 1f;
            if (wall) emberAlpha *= 1f - 0.7f * Win(t, Fall - 0.3f, Fall + 0.5f, Low + 0.4f, Answer - 0.1f);
            for (int i = 0; i < _embers.Count; i++) _embers[i].Pose(t, emberAlpha);
            for (int i = 0; i < _burst.Count; i++) _burst[i].PoseBurst(t - Break, wall ? 1f : 0f);
            float bokeh = bare ? 0f : world ? 0.5f : battle ? 0.3f : wall ? 0.35f : 0.45f * hookIn;
            _bokehLayer.anchoredPosition = world ? new Vector2(220f - 440f * push, 0f) : Vector2.zero;
            for (int i = 0; i < _bokeh.Count; i++) _bokeh[i].PoseBokeh(t, bokeh);

            // A colour wash per section (the grade the pipeline cannot do): hook ember, world amber, fight cold teal,
            // fusion violet, ascension gold, wall night blue, the card clean.
            // V4: the hook wash is a warm ember lift (it was a dark red at 0.16), which raises the blacks of the painting.
            Color grade = hook ? new Color(0.85f, 0.45f, 0.26f, 0.34f * Mathf.Max(hookIn, 0.35f))
                        : world ? new Color(0.55f, 0.28f, 0.08f, 0.10f)
                        : bare ? new Color(0f, 0f, 0f, 0f)
                        : battle ? new Color(0.03f, 0.10f, 0.12f, 0.16f)
                        : fusion ? new Color(0.25f, 0.12f, 0.35f, 0.10f)
                        : ascend ? new Color(0.45f, 0.30f, 0.08f, 0.10f)
                        : wall ? new Color(0.05f, 0.06f, 0.14f, 0.18f)
                        : new Color(0f, 0f, 0f, 0f);
            _grade.color = grade;
            _grade.gameObject.SetActive(grade.a > 0.001f);

            float dim = wall ? 0.5f * Win(t, Fall - 0.2f, Fall + 0.8f, Low + 0.3f, Answer - 0.1f) : 0f;
            _dim.color = new Color(0.03f, 0.0f, 0.0f, dim);
            _vignette.color = new Color(1f, 1f, 1f, bare ? 0f : title ? 0.4f : hook ? 0.45f : 1f);

            // Grain: a hashed offset per frame, so it moves every frame and is still a pure function of it.
            _grain.color = new Color(1f, 1f, 1f, bare ? 0f : title ? 0.035f : 0.05f);
            _grain.uvRect = new Rect(Hash(f, 1, _seed), Hash(f, 2, _seed), 3.75f, 2.11f);

            // V3: the 2.39:1 bars on every section but the two ceremonies, which keep their own full-height layout (each change
            // sits in a dip). The title card is letterboxed.
            bool bars = !fusion && !ascend;
            _letterTop.gameObject.SetActive(bars);
            _letterBottom.gameObject.SetActive(bars);

            // V5: one narrator line per beat, each full for at least 1.5 s; the hook and the walk-in carry two lines in turn.
            Fade(_captionOpen, Win(t, 0.4f, 0.9f, 2.6f, 3.1f));
            Fade(_captionOpen2, Win(t, 3.3f, 3.8f, 5.5f, 6.0f));
            Fade(_captionWorld, Win(t, WorldFrom + 0.8f, WorldFrom + 1.3f, WorldFrom + 3.0f, WorldFrom + 3.5f));
            Fade(_captionWorld2, Win(t, WorldFrom + 4.7f, WorldFrom + 5.2f, WorldFrom + 6.9f, WorldFrom + 7.4f));
            Fade(_captionBattle, Win(t, BattleFrom + 1.0f, BattleFrom + 1.5f, BattleFrom + 3.3f, BattleFrom + 3.8f));
            Fade(_captionWall, Win(t, WallFrom + 0.3f, WallFrom + 0.8f, WallFrom + 2.4f, WallFrom + 2.9f));
            float card = Win(t, TitleFrom + 0.3f, TitleFrom + 1.6f, 99f, 99f);
            Fade(_title, card);
            _title.rectTransform.localScale = Vector3.one * (1.05f - 0.05f * Ease((t - TitleFrom) / 7f));
            _titleGlow.color = new Color(0.85f, 0.3f, 0.08f, 0.32f * card);
            Fade(_subtitle, Win(t, TitleFrom + 2.3f, TitleFrom + 3.1f, 99f, 99f));
            Fade(_playtest, Win(t, TitleFrom + 3.8f, TitleFrom + 4.6f, 99f, 99f));

            // Dips to black on the section cuts, and a shorter dip toward black (never black) under each montage cut.
            float fade = Mathf.Max(Dip(t, WorldFrom, 0.35f), Dip(t, BattleFrom, 0.3f));
            // V4: no dip under a montage cut: the fight span is hard cuts on the beat.
            if (!ClipMontage) for (int s = 1; s < ShotAt.Length - 1; s++) fade = Mathf.Max(fade, 0.85f * Dip(t, ShotAt[s], 0.2f));
            fade = Mathf.Max(fade, Mathf.Max(Dip(t, FusionFrom, 0.3f), Mathf.Max(Dip(t, AscendFrom, 0.3f), Dip(t, WallFrom, 0.35f))));
            // The dip toward black after the held fall: down over 0.3 s, held 0.1 s, back over 0.35 s, and never fully black.
            if (wall) fade = Mathf.Max(fade, LowDip * Win(t, Low, Low + 0.3f, Low + 0.4f, Low + 0.75f));
            if (t >= TitleFrom - 0.7f && t < TitleFrom) fade = Mathf.Max(fade, Ease((t - (TitleFrom - 0.7f)) / 0.7f));
            _fade.color = new Color(0f, 0f, 0f, fade);

            if (!ClipMontage && t >= BattleShowAt && t < FusionFrom) DriveBattle(f, t);
            else Time.timeScale = 1f;
        }

        private static float IntroX(int order) { return 600f - 300f * order; }

        private static void Nothing() { }

        /// <summary>A trailer has nothing to tap: the ceremony's CONTINUE button is scaled away (kept alive for the player).</summary>
        /// <summary>The ceremony's white flash at its reveal (the "Flash" image CeremonyPlayer poses every frame) is held to a
        /// faint warm glow, so the reveal brightens a little instead of flashing.</summary>
        private static void HoldFlash(Transform host)
        {
            Transform b = FindDeep(host, "Flash");
            Image img = b != null ? b.GetComponent<Image>() : null;
            if (img != null) img.color = new Color(1f, 0.82f, 0.6f, img.color.a * 0.12f);
        }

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

        /// <summary>Three seconds of screen over the ceremony clock from 0.9 to 3.6 s, the strongest stretch only: the gather
        /// closing, the 1.4 s flash about 0.55 s into the shot, the name, the stars, and the reveal settled (3.4 s).</summary>
        private static float CeremonyClock(float s) { return 0.9f + s * 0.9f; }

        /// <summary>V5: 4.5 s of screen for the fusion. The ceremony clock runs 0.9 to 2.9 s at 0.8x over the first 2.5 s (the
        /// gather, the flash at 1.4 s, the name at 1.85 s, the stars by 2.6 s, so the card is settled from about 2.1 s into the
        /// shot), then 0.5x to 3.9 s, which keeps the idle loop of the hero card moving while it is read for 2.4 s.</summary>
        private static float FusionClock(float s) { return s < 2.5f ? 0.9f + 0.8f * s : 2.9f + 0.5f * (s - 2.5f); }

        /// <summary>V7: 6.0 s of screen for the fusion, the same ceremony slowed. The clock runs 0.9 to 2.9 s at 0.6x over the first
        /// 3.33 s (the gather, the flash at 1.4 s on the clock lands 0.83 s in, the name 1.58 s, the stars by 2.8 s, so the card is
        /// settled about 2.8 s into the shot), then 0.4x to 3.97 s over the last 2.67 s, which keeps the idle loop of the hero card
        /// moving while it is read for about 3.2 s. A continuous clock, never a freeze.</summary>
        private static float FusionClockV7(float s) { return s < 3.333f ? 0.9f + 0.6f * s : 2.9f + 0.4f * (s - 3.333f); }

        private static void Fade(Graphic g, float a)
        {
            Color c = g.color;
            c.a = a;
            g.color = c;
            g.gameObject.SetActive(a > 0.001f);
        }

        private void SetRayHost(bool on, float zoom, Vector2 pan)
        {
            _rayHost.gameObject.SetActive(on);
            _rayHost.localScale = new Vector3(zoom, zoom, 1f);
            _rayHost.anchoredPosition = pan;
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

        private void PoseHook(float t, float a, float push)
        {
            float scale = 1f + 0.05f * push;
            _hookLayer.localScale = new Vector3(scale, scale, 1f);
            _hookLayer.anchoredPosition = new Vector2(-30f * push, 0f);
            if (_hookShape != null)
            {
                // The shape rises out of the fog as the image comes up, a silhouette with an ember rim.
                Vector2 sink = new Vector2(0f, -70f * (1f - Ease((t - HookImageAt) / 2f)));
                _hookShape.Rt.anchoredPosition = _hookShape.Home + sink;
                _hookShape.Pose("idle", t, true);
                _hookShape.Silhouette(a, 0.012f);
                _hookShapeRim.Rt.anchoredPosition = _hookShapeRim.Home + sink;
                _hookShapeRim.Pose("idle", t, true);
                _hookShapeRim.Glow(new Color(0.95f, 0.38f, 0.1f, 0.95f * a));
            }
            if (_hookHero != null)
            {
                // The hero backlit: dim in front, the ember rim strong behind.
                _hookHero.Rt.anchoredPosition = _hookHero.Home;
                _hookHero.Pose("idle", t + 0.3f, true);
                _hookHero.Tint(0.95f, a);
                _hookHeroRim.Rt.anchoredPosition = _hookHeroRim.Home;
                _hookHeroRim.Pose("idle", t + 0.3f, true);
                _hookHeroRim.Glow(new Color(1f, 0.6f, 0.24f, 0.9f * a));
            }
        }

        private void PoseWorld(float t, float push)
        {
            // The heroes' plane moves about one and a half times the painting's pan, and scales with the push.
            float scale = 1f + 0.08f * push;
            _heroLayer.localScale = new Vector3(scale, scale, 1f);
            _heroLayer.anchoredPosition = new Vector2(70f - 140f * push, 0f);
            for (int i = 0; i < _intro.Count; i++)
            {
                Sprite2D s = _intro[i];
                Sprite2D rim = _introRim[i];
                int k = s.Order;
                float stand = IntroX(k);
                float arrive = ArriveAt[k];
                float walkFor = (stand - WalkFromX) / WalkSpeed + 0.5f * StopFor;
                // Time left to the stop: constant pace, then a straight slowdown over the last StopFor seconds.
                float left = Mathf.Max(0f, arrive - t);
                float remain = left >= StopFor ? WalkSpeed * (left - 0.5f * StopFor) : WalkSpeed * left * left / (2f * StopFor);
                float x = stand - remain;
                float bob = StrideBob * Mathf.Clamp01(left / StopFor) * Mathf.Abs(Mathf.Sin(Mathf.PI * StrideHz * t + k));
                bool walking = left > 0f;
                float appear = t >= arrive - walkFor ? 1f : 0f;
                float lit = Ease((t - LitAt[k]) / 0.8f);
                Vector2 slide = new Vector2(x - stand, bob);
                s.Rt.anchoredPosition = s.Home + slide;
                float clock = walking ? t * 1.7f + k * 0.37f : t + k * 0.37f;
                s.Pose("idle", clock, true);
                s.Tint(0.16f + 0.84f * lit, appear);
                rim.Rt.anchoredPosition = rim.Home + slide;
                rim.Pose("idle", clock, true);
                rim.Glow(new Color(1f, 0.5f, 0.18f, appear * (0.2f + 0.55f * lit)));
            }
        }

        // The wall beat, in seconds (R90: tightened to nine seconds, the same five beats). Low is where the held fall ends and
        // the dip toward black starts.
        private const float Strike = WallFrom + 2.3f, Fall = WallFrom + 3.3f, Low = WallFrom + 4.9f, Answer = WallFrom + 6.0f, Break = WallFrom + 7.3f;
        private const float DeathSpeed = 1.8f;
        private const float LitFloor = 0.45f;
        private const float LowDip = 0.85f;

        private void PoseWall(float t, float push)
        {
            float scale = 1f + 0.06f * push;
            _wallLayer.localScale = new Vector3(scale, scale, 1f);
            _wallLayer.anchoredPosition = new Vector2(40f - 70f * push, 0f);

            // The fall holds: the death clip runs at DeathSpeed so every figure is down and clamped on its last frame just
            // before Low, and stays down, dim, until Low. Then a short dip toward black (never fully black), under which each fallen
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
            float rise = Ease((t - WallFrom - 0.3f) / 1.6f);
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
            LogPlayed(screen, f, t);

            if (t < BattleFrom || _cam == null) return;
            if (!_camBased)
            {
                _camBased = true;
                _camHome = _cam.transform.position;
                _camRot = _cam.transform.rotation;
                _orthoHome = _cam.orthographicSize;
                Debug.Log("CINEMATIC: battle camera home " + _camHome + ", ortho " + _orthoHome + ", aspect " + _cam.aspect + ", rect " + _cam.rect
                          + ", played " + screen.PlayedEventIndex + " of " + screen.EventCount);
            }

            int shot = 0;
            while (shot < ShotAt.Length - 2 && t >= ShotAt[shot + 1]) shot++;
            float u = Mathf.Clamp01((t - ShotAt[shot]) / (ShotAt[shot + 1] - ShotAt[shot]));
            if (!_montageFit) FitMontage(screen);
            if (shot != _shot) StartShot(screen, shot, f, t);

            // Every shot holds the montage's one scale and one height; the camera only slides sideways, eased from rest to
            // rest across the whole shot, alternating direction from shot to shot.
            float x = Mathf.Lerp(_dollyFrom, _dollyTo, Ease(u));
            Place(x, _montY, _montZoom);
            if (f == _shotMid) LogShot(shot, f, t);
        }

        private Quaternion _camRot;
        private bool _montageFit;
        private float _montZoom, _montX, _montY;
        private float _dollyFrom, _dollyTo;
        private int _shotMid = -1;
        private Vector2 _quadAt, _quadHalf;
        private bool _quadFound;

        // The montage frame: the units' box fills at most this much of the letterboxed picture, the floating numbers get this
        // much room over the heads (world units), and each shot slides at most Dolly either side of the centred frame.
        private const float MontageFill = 0.9f;
        private const float NumberRoom = 0.7f;
        private const float Dolly = 0.22f;
        private const float BackdropEdge = 0.04f;

        /// <summary>A point in the camera's own plane, relative to the home position (x right, y up on screen).</summary>
        private Vector3 InPlane(Vector3 world) { return Quaternion.Inverse(_camRot) * (world - _camHome); }

        /// <summary>The letterboxed picture in the camera's viewport: its centre and height as fractions of the viewport.</summary>
        private void Picture(out float mid, out float height)
        {
            Rect r = _cam.rect;
            float lo = (LetterboxHeight / 1080f - r.y) / Mathf.Max(0.01f, r.height);
            float hi = Mathf.Min(1f, ((1080f - LetterboxHeight) / 1080f - r.y) / Mathf.Max(0.01f, r.height));
            mid = 0.5f * (lo + hi);
            height = hi - lo;
        }

        /// <summary>R91: the one scale every montage shot is framed at, picked once when the montage starts. It is the zoom
        /// that fits the box of every standing unit (feet to head plus room for the numbers, and half a figure either side)
        /// into the picture, held to what the painted backdrop covers, with the box centred in the picture.</summary>
        private void FitMontage(BattleScreen screen)
        {
            _montageFit = true;
            Transform back = FindDeep(_world.transform, "Backdrop");
            _quadFound = back != null;
            if (_quadFound)
            {
                Vector3 c = InPlane(back.position);
                _quadAt = new Vector2(c.x, c.y);
                _quadHalf = new Vector2(back.lossyScale.x * 0.5f, back.lossyScale.y * 0.5f);
            }
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            int n = 0;
            for (int i = 0; i < _world.Actors.Count; i++)
            {
                UnitActor a = _world.Actors[i];
                if (a == null || a.Snapshot == null || !a.Alive) continue;
                Vector3 feet = InPlane(a.transform.position), head = InPlane(a.HeadPosition);
                float half = Mathf.Max(0.5f, 0.32f * (head.y - feet.y));
                minX = Mathf.Min(minX, feet.x - half);
                maxX = Mathf.Max(maxX, feet.x + half);
                minY = Mathf.Min(minY, feet.y - 0.2f);
                maxY = Mathf.Max(maxY, head.y + NumberRoom);
                n++;
            }
            float mid, height;
            Picture(out mid, out height);
            float aspect = _cam.aspect;
            float zoom = 1f;
            if (n > 0)
            {
                float zw = (maxX - minX) / (MontageFill * 2f * _orthoHome * aspect);
                float zh = (maxY - minY) / (MontageFill * 2f * _orthoHome * height);
                zoom = Mathf.Max(zw, zh);
            }
            // The widest the backdrop allows while still leaving a little room to dolly.
            float most = _quadFound ? Mathf.Min((_quadHalf.x - BackdropEdge - 0.1f) / (_orthoHome * aspect), (_quadHalf.y - BackdropEdge) / _orthoHome) : 1f;
            _montZoom = Mathf.Clamp(zoom, 0.8f, most);
            float o = _orthoHome * _montZoom;
            _montX = n > 0 ? 0.5f * (minX + maxX) : 0f;
            _montY = n > 0 ? 0.5f * (minY + maxY) - (mid - 0.5f) * 2f * o : 0f;
            Debug.Log("CINEMATIC: montage frame fitted on " + n + " units, box x " + F2(minX) + ".." + F2(maxX) + " y " + F2(minY) + ".." + F2(maxY)
                      + ", zoom wanted " + F2(zoom) + ", backdrop allows " + F2(most) + (_quadFound ? " (quad " + F2(_quadHalf.x * 2f) + " x " + F2(_quadHalf.y * 2f)
                      + " at " + F2(_quadAt.x) + ", " + F2(_quadAt.y) + ")" : " (no backdrop found)") + ", zoom " + F2(_montZoom)
                      + ", centre " + F2(_montX) + ", " + F2(_montY) + " (held to " + F2(ClampX(_montX, _montZoom)) + ", " + F2(ClampY(_montY, _montZoom))
                      + "), played " + screen.PlayedEventIndex);
        }

        private static string F2(float v) { return v.ToString("F2", CultureInfo.InvariantCulture); }

        /// <summary>Sets up a shot: its dolly runs from one side of the centred frame to the other, both ends held inside the
        /// backdrop first, so the move never meets the clamp halfway and stalls.</summary>
        private void StartShot(BattleScreen screen, int shot, int f, float t)
        {
            _shot = shot;
            float side = shot % 2 == 0 ? 1f : -1f;
            _dollyFrom = ClampX(_montX - side * Dolly, _montZoom);
            _dollyTo = ClampX(_montX + side * Dolly, _montZoom);
            _shotMid = Mathf.RoundToInt((ShotAt[shot] + ShotAt[shot + 1]) * 0.5f * Fps);
            int nh = 0, nf = 0;
            for (int i = 0; i < _world.Actors.Count; i++)
            {
                UnitActor a = _world.Actors[i];
                if (a == null || a.Snapshot == null || !a.Alive) continue;
                if (a.Snapshot.IsPlayer) nh++; else nf++;
            }
            Debug.Log("CINEMATIC: shot " + ShotName[shot] + " at frame " + f + " (" + t.ToString("F2", CultureInfo.InvariantCulture) + " s), played "
                      + screen.PlayedEventIndex + " of " + screen.EventCount + ", heroes up " + nh + ", enemies up " + nf
                      + ", zoom " + F2(_montZoom) + ", dolly x " + F2(_dollyFrom) + " to " + F2(_dollyTo));
        }

        /// <summary>The middle of each shot, written to the log: every standing unit's feet and head on screen, the squad's
        /// figure height in pixels, and whether any unit's box leaves the letterboxed picture.</summary>
        private void LogShot(int shot, int f, float t)
        {
            float bar = LetterboxHeight * Screen.height / 1080f;
            string heroes = "", foes = "";
            float sum = 0f;
            int nh = 0, cropped = 0;
            for (int i = 0; i < _world.Actors.Count; i++)
            {
                UnitActor a = _world.Actors[i];
                if (a == null || a.Snapshot == null || !a.Alive) continue;
                Vector3 feet = _cam.WorldToScreenPoint(a.transform.position), head = _cam.WorldToScreenPoint(a.HeadPosition);
                float tall = head.y - feet.y, half = 0.32f * tall;
                bool inside = feet.x - half >= 0f && feet.x + half <= Screen.width && feet.y >= bar && head.y <= Screen.height - bar;
                if (!inside) cropped++;
                string one = a.Snapshot.DefId + " x " + feet.x.ToString("F0", CultureInfo.InvariantCulture) + " feet y "
                             + (Screen.height - feet.y).ToString("F0", CultureInfo.InvariantCulture) + " head y "
                             + (Screen.height - head.y).ToString("F0", CultureInfo.InvariantCulture) + (inside ? "" : " CROPPED");
                if (a.Snapshot.IsPlayer) { heroes += (heroes.Length > 0 ? "; " : "") + one; sum += tall; nh++; }
                else foes += (foes.Length > 0 ? "; " : "") + one;
            }
            Debug.Log("CINEMATIC: shot " + ShotName[shot] + " middle, frame " + f + " (" + t.ToString("F2", CultureInfo.InvariantCulture) + " s), hero height "
                      + (nh > 0 ? (sum / nh).ToString("F0", CultureInfo.InvariantCulture) : "-") + " px, units cropped " + cropped
                      + " (y from the top, picture " + bar.ToString("F0", CultureInfo.InvariantCulture) + ".." + (Screen.height - bar).ToString("F0", CultureInfo.InvariantCulture)
                      + "). Heroes: " + heroes + ". Enemies: " + foes);
        }

        /// <summary>The camera's sideways offset held so the frame never leaves the painting (the old 0.25 margin when no
        /// backdrop is found).</summary>
        private float ClampX(float x, float zoom)
        {
            float o = _orthoHome * zoom;
            if (!_quadFound) { float m = (_orthoHome - o) * _cam.aspect + 0.25f; return Mathf.Clamp(x, -m, m); }
            float room = Mathf.Max(0f, _quadHalf.x - o * _cam.aspect - BackdropEdge);
            return Mathf.Clamp(x, _quadAt.x - room, _quadAt.x + room);
        }

        private float ClampY(float y, float zoom)
        {
            float o = _orthoHome * zoom;
            if (!_quadFound) { float m = (_orthoHome - o) + 0.25f; return Mathf.Clamp(y, -m, m); }
            float room = Mathf.Max(0f, _quadHalf.y - o - BackdropEdge);
            return Mathf.Clamp(y, _quadAt.y - room, _quadAt.y + room);
        }

        /// <summary>Slides the camera in its own plane to (x, y) from home at zoom times the home orthographic size. It never
        /// turns, because the painted backdrop is a quad fitted to the 28 degree home view, and it is held inside the painting.</summary>
        private void Place(float x, float y, float zoom)
        {
            _cam.orthographicSize = _orthoHome * zoom;
            _cam.transform.position = _camHome + _camRot * new Vector3(ClampX(x, zoom), ClampY(y, zoom), 0f);
        }

        /// <summary>Slow motion on the squad's two heaviest blows in reach of the montage. It starts on the attack or cast that
        /// leads into the blow and lets go about a second after the number lands. R91: both ramps are eased in and out
        /// (smoothstep over RampDown frames into the slow and RampUp frames out of it), so the speed never kinks.</summary>
        private void Slowdown(BattleScreen screen, int f, float t)
        {
            int played = screen.PlayedEventIndex;
            float target = BaseSpeed;
            int first = Mathf.RoundToInt((BattleFrom + 0.4f) * Fps), last = Mathf.RoundToInt((FusionFrom - 1.5f) * Fps);
            // The picks are made when the window opens, from the blows still to come, so none of them is spent before it.
            if (f == first) FindBigHits(played + 1);
            if (f == last) Debug.Log("CINEMATIC: slow motion window closes at frame " + f + ", played " + played + " of " + screen.EventCount);
            if (_slowIndex >= 0)
            {
                if (played >= _bigHits[_slowIndex] && _slowHitAt < 0)
                {
                    _slowHitAt = f;
                    Debug.Log("CINEMATIC: slow motion " + _slowCount + " hit lands at frame " + f + " (" + t.ToString("F2", CultureInfo.InvariantCulture) + " s), "
                              + Where(_result.Events[_bigHits[_slowIndex]].TargetId) + ", speed " + F2(_speedNow));
                }
                bool over = (_slowHitAt >= 0 && f - _slowHitAt > 36) || f - _slowStart > 90;
                if (over)
                {
                    Debug.Log("CINEMATIC: slow motion " + _slowCount + " ends at frame " + f + " (" + t.ToString("F2", CultureInfo.InvariantCulture) + " s)");
                    _slowIndex = -1;
                    _slowEnd = f;
                }
                else target = SlowSpeed;
            }
            else if (_slowCount < SlowBeats && f >= first && f <= last && f - _slowEnd > 30)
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
                        UnitSnapshot src = _result.FindUnit(ev.SourceId);
                        Debug.Log("CINEMATIC: slow motion " + _slowCount + " at frame " + f + " (" + t.ToString("F2", CultureInfo.InvariantCulture)
                                  + " s) for event " + _bigHits[i] + ", " + ev.Value + (ev.Critical ? " crit" : " skill") + " by "
                                  + (src != null ? src.DefId : "?") + " in shot " + (_shot >= 0 ? ShotName[_shot] : "none"));
                    }
                    break;
                }
            }
            if (target != _rampTo)
            {
                _rampFrom = _speedNow;
                _rampTo = target;
                _rampAt = f;
                _rampFrames = target < _speedNow ? RampDown : RampUp;
            }
            _speedNow = Mathf.Lerp(_rampFrom, _rampTo, Ease((f - _rampAt) / (float)_rampFrames));
            // R91: the slow is a time scale, not the screen's speed. The screen fixes each wait's length from its speed when the
            // wait starts, so a follow-through that started in the slow ran on at the slow length long after the ramp back up
            // (3.8 s of nothing after the first blow in the R91 first render). A time scale slows every wait, clip, number and
            // effect at once and lets them all go together. Only the capture sets it, and it is 1 again outside the battle.
            screen.SpeedForCapture = BaseSpeed;
            Time.timeScale = _speedNow / BaseSpeed;
        }

        /// <summary>Every event the screen starts in the montage, with its frame, for the cue sheet: type, source, target, value.</summary>
        private void LogPlayed(BattleScreen screen, int f, float t)
        {
            int played = screen.PlayedEventIndex;
            if (played == _loggedPlayed || t < BattleFrom - 0.5f || t >= FusionFrom) return;
            for (int i = Mathf.Max(_loggedPlayed + 1, 0); i <= played && i < _result.Events.Count; i++)
            {
                BattleEvent e = _result.Events[i];
                UnitSnapshot src = _result.FindUnit(e.SourceId), dst = _result.FindUnit(e.TargetId);
                Debug.Log("CINEMATIC: event " + i + " at frame " + f + " (" + t.ToString("F2", CultureInfo.InvariantCulture) + " s) " + e.Type
                          + " " + (src != null ? src.DefId : "-") + " to " + (dst != null ? dst.DefId : "-") + " value " + e.Value + (e.Critical ? " crit" : ""));
            }
            _loggedPlayed = played;
        }

        private int _loggedPlayed = -1;

        private const int RampDown = 14;
        private const int RampUp = 22;
        private float _rampFrom = BaseSpeed, _rampTo = BaseSpeed;
        private int _rampAt, _rampFrames = RampUp;

        /// <summary>Where a unit is on screen right now, for the log: its head point and whether it is inside the picture.</summary>
        private string Where(int unitId)
        {
            if (_world == null || _cam == null) return "target not placed";
            for (int k = 0; k < _world.Actors.Count; k++)
            {
                UnitActor a = _world.Actors[k];
                if (a == null || a.Snapshot == null || a.Snapshot.Id != unitId) continue;
                Vector3 head = _cam.WorldToScreenPoint(a.HeadPosition), feet = _cam.WorldToScreenPoint(a.transform.position);
                float bar = LetterboxHeight * Screen.height / 1080f;
                bool inside = feet.x >= 0f && feet.x <= Screen.width && feet.y >= bar && head.y <= Screen.height - bar;
                return "target " + a.Snapshot.DefId + " head at " + head.x.ToString("F0", CultureInfo.InvariantCulture) + ", "
                       + (Screen.height - head.y).ToString("F0", CultureInfo.InvariantCulture) + " from the top, " + (inside ? "in the picture" : "OUT OF THE PICTURE");
            }
            return "target not found";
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
            private float _height;
            private RectTransform _shadowRt;
            private RawImage _shadow;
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
                s._height = figureHeight;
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

            /// <summary>V6: the battle's contact shadow (UnitRig.BuildShadow, GROUNDING-MAPS) under a standing figure: a soft dark ellipse at the
            /// foot point, drawn just behind the figure, alpha 0.40, about 0.6 of the sprite's width held between 0.55 and 1.0 of the figure
            /// height, 0.80 as deep as it is wide and no deeper than 0.44 of the height, then flattened by the 0.47 the battle camera's
            /// three-quarter view gives a floor quad so it reads about 3 to 1. It follows the figure's position and alpha from Tint.</summary>
            public Sprite2D WithShadow()
            {
                GameObject go = new GameObject("Contact shadow " + _sprite);
                _shadowRt = go.AddComponent<RectTransform>();
                _shadowRt.SetParent(Rt.parent, false);
                _shadowRt.anchorMin = new Vector2(0.5f, 0.5f);
                _shadowRt.anchorMax = new Vector2(0.5f, 0.5f);
                _shadowRt.SetSiblingIndex(Rt.GetSiblingIndex());
                _shadow = go.AddComponent<RawImage>();
                _shadow.raycastTarget = false;
                _shadow.texture = BattleAssets.ContactShadow;
                float w = Mathf.Clamp(Rt.sizeDelta.x * ShadowSpriteShare, _height * 0.55f, _height * 1.0f);
                float d = Mathf.Min(w * 0.80f, _height * 0.44f) * ShadowFloorForeshorten;
                _shadowRt.sizeDelta = new Vector2(w, d);
                _shadowRt.pivot = new Vector2(0.5f, 0.5f);
                _shadow.gameObject.SetActive(false);
                return this;
            }

            private void SyncShadow(float alpha)
            {
                if (_shadow == null) return;
                _shadowRt.anchoredPosition = Rt.anchoredPosition;
                _shadowRt.localScale = Rt.localScale;
                _shadow.color = new Color(0f, 0f, 0f, ShadowAlpha * Mathf.Clamp01(alpha));
                _shadow.gameObject.SetActive(alpha > 0.001f);
            }

            /// <summary>light 0 is a black silhouette, 1 the painted figure.</summary>
            public void Tint(float light, float alpha)
            {
                Img.color = new Color(light, light * 0.97f + 0.0f, light * 0.94f, alpha);
                Img.gameObject.SetActive(alpha > 0.001f);
                SyncShadow(alpha);
            }

            public void Silhouette(float alpha, float glow)
            {
                Img.color = new Color(Shadow.r + glow * 3f, Shadow.g + glow, Shadow.b, alpha);
                Img.gameObject.SetActive(alpha > 0.001f);
            }

            /// <summary>The figure as a flat colour (the rim behind a hero or the shape): the cell's alpha with one colour.</summary>
            public void Glow(Color c)
            {
                Img.color = c;
                Img.gameObject.SetActive(c.a > 0.001f);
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

            /// <summary>An out of focus ember close to the lens: large, soft, faint, drifting slowly up and across.</summary>
            public static Ember2D MakeBokeh(RectTransform parent, Texture dot, Rng rng)
            {
                Ember2D e = Make(parent, dot, rng, false);
                e._img.gameObject.name = "Bokeh";
                e._size = rng.Range(60f, 160f);
                e._speed = rng.Range(10f, 26f);
                e._sway = rng.Range(20f, 60f);
                e._swayF = rng.Range(0.08f, 0.2f);
                return e;
            }

            public void PoseBokeh(float t, float alpha)
            {
                if (alpha <= 0.001f) { _img.gameObject.SetActive(false); return; }
                _img.gameObject.SetActive(true);
                float y = -700f + Mathf.Repeat(_phase * 1400f + _speed * t, 1400f);
                float x = _x + Mathf.Sin(t * _swayF + _flick) * _sway;
                float life = Mathf.Clamp01((700f - y) / 250f) * Mathf.Clamp01((y + 700f) / 250f);
                _img.rectTransform.anchoredPosition = new Vector2(x, y);
                _img.rectTransform.sizeDelta = new Vector2(_size, _size);
                _img.color = Hue(alpha * life * (0.22f + 0.1f * _heat));
            }
        }

        /// <summary>A hero's name title in the world section: the game's own painted portrait badge, the name in Cinzel and the
        /// hero's epithet under it, faded in over the hero while it is lit.</summary>
        private sealed class NameTitle
        {
            // The block about its anchor (the badge's centre): the badge's top, the epithet line's foot, and the most it rises.
            public const float Top = 72f;
            public const float Bottom = -190f;
            public const float Rise = 12f;

            public int Order;
            public float Width;
            public string Text;
            public bool Logged;
            private RectTransform _rt;
            private CanvasGroup _group;

            public static NameTitle Make(RectTransform root, HeroDef def, int order, Font cinzel)
            {
                NameTitle n = new NameTitle();
                n.Order = order;
                GameObject go = new GameObject("Name " + def.Id);
                n._rt = go.AddComponent<RectTransform>();
                n._rt.SetParent(root, false);
                n._rt.anchorMin = new Vector2(0.5f, 0.5f);
                n._rt.anchorMax = new Vector2(0.5f, 0.5f);
                n._rt.sizeDelta = new Vector2(600f, 300f);
                n._group = go.AddComponent<CanvasGroup>();
                n._group.interactable = false;
                n._group.blocksRaycasts = false;
                RectTransform badge = Widgets.Portrait("Portrait", n._rt, def, def.Stars, 132f, true, true, true);
                badge.anchorMin = new Vector2(0.5f, 0.5f);
                badge.anchorMax = new Vector2(0.5f, 0.5f);
                badge.anchoredPosition = Vector2.zero;
                Text name = Line(n._rt, cinzel, 60, new Color(1f, 0.86f, 0.64f, 1f), new Vector2(0f, -108f), def.Name.ToUpperInvariant());
                Text epithet = Line(n._rt, cinzel, 32, Bone, new Vector2(0f, -164f), Epithet(def));
                n.Width = Mathf.Max(140f, Mathf.Max(name.preferredWidth, epithet.preferredWidth));
                n.Text = name.text + " / " + epithet.text;
                n.Pose(0f, Vector2.zero, 0f);
                return n;
            }

            /// <summary>The authored title when there is one, else the id's words after the name ("the unyielding").</summary>
            private static string Epithet(HeroDef def)
            {
                if (!string.IsNullOrEmpty(def.Title)) return def.Title.ToUpperInvariant();
                int cut = def.Id.IndexOf('_');
                return cut < 0 ? "" : def.Id.Substring(cut + 1).Replace('_', ' ').ToUpperInvariant();
            }

            private static Text Line(RectTransform parent, Font font, int size, Color color, Vector2 at, string text)
            {
                GameObject go = new GameObject("Line");
                RectTransform rt = go.AddComponent<RectTransform>();
                rt.SetParent(parent, false);
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(800f, size * 1.6f);
                rt.anchoredPosition = at;
                Text t = go.AddComponent<Text>();
                t.font = font;
                t.fontSize = size;
                t.color = color;
                t.alignment = TextAnchor.MiddleCenter;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                t.raycastTarget = false;
                t.text = text;
                UnityEngine.UI.Shadow s = go.AddComponent<UnityEngine.UI.Shadow>();
                s.effectColor = new Color(0f, 0f, 0f, 0.8f);
                s.effectDistance = new Vector2(2f, -2f);
                return t;
            }

            /// <summary>Placed over its hero, rising a few pixels (at most Rise) while it shows.</summary>
            public void Pose(float alpha, Vector2 at, float age)
            {
                _rt.gameObject.SetActive(alpha > 0.001f);
                _group.alpha = alpha;
                _rt.anchoredPosition = at + new Vector2(0f, Rise * 0.5f * Mathf.Clamp(age, 0f, 2f));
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
