using System;
using System.Collections.Generic;
using System.IO;
using Emberfall.Core.Data;
using Emberfall.Core.Model;
using Emberfall.Core.Progression;
using Emberfall.Core.Save;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R85 CEREMONY GAPS: what F1 and F2 left unverified, proved without Unity where it can be.
    ///
    /// THE KILL. Both ceremony paths decide (GameSession.Convert or GameSession.Ascend) and write the save (GameApp.SaveNow,
    /// which is SaveSerializer.Serialize to the file) before the ceremony draws a frame, and nothing writes it again before
    /// CONTINUE. So a kill mid-ceremony leaves exactly the document serialised right after the decision. Here that document
    /// is serialised, the session and profile are dropped, and a new profile is read back from the text alone: the result
    /// must be all there, for a NEW conversion, a DUPLICATE, and the tier 1 to 2 ascension that spends four copies and opens
    /// talent III. The capture run copies the real save file in the commit frame (Tools/Screenshots/kill) and
    /// --reload-save reads that file the same way, so the claim is also checked on what the editor actually wrote.
    ///
    /// THE SKIP. CeremonyTiming.CanSkip is run at its edges; the capture run taps a frozen ceremony at 0.79 and 0.80 s.
    /// </summary>
    internal static partial class Program
    {
        private static string _reloadSave;

        private static void CheckR85CeremonyGaps(ContentDatabase db, string contentDir)
        {
            Line("");
            Line("R85 CEREMONY GAPS - kill mid ceremony and reload, the DUPLICATE and NEW conversions, the tier 1 to 2 ascension, the 0.8 s skip rule");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));

            R85KillConvert(db, false);
            R85KillConvert(db, true);
            R85KillAscendTop(db);

            // The skip rule at its edges. The ceremony clock starts at zero when the hold completes, so the finger lifting
            // off the hold is at most a frame in and is never a skip.
            Check(CeremonyTiming.SkipAfter == 0.8f, "SKIP: the skip point is 0.8 s on the ceremony clock");
            Check(!CeremonyTiming.CanSkip(0f) && !CeremonyTiming.CanSkip(0.79f) && CeremonyTiming.CanSkip(0.8f)
                  && CeremonyTiming.CanSkip(CeremonyTiming.AftermathAt - 0.01f) && !CeremonyTiming.CanSkip(CeremonyTiming.AftermathAt),
                  "SKIP: no skip at 0 or 0.79 s, a skip from 0.80 s up to the aftermath, none at the aftermath (CONTINUE takes over)");

            string fusion = Read(root, "Assets/Scripts/UI/Screens/FusionScreen.cs");
            string player = Read(root, "Assets/Scripts/UI/Ceremony/CeremonyPlayer.cs");
            string shots = Read(root, "Assets/Editor/PlayModeScreenshot.cs");
            Check(player.Contains("_time = 0f;") && player.Contains("if (!_running || !CeremonyTiming.CanSkip(_time)) return;"),
                  "SKIP: Play starts the clock at zero and Skip obeys CanSkip, so the hold's 0.6 s never counts toward the skip point");

            // Nothing after the decision writes the save: not the player, not the page's play, CONTINUE or abort paths.
            string afterConvert = Between(fusion, "private void PlayCeremony(", "// ------------------------------------------------------------------ F2: the ascension ceremony");
            string afterAscend = Between(fusion, "private void PlayAscendCeremony(", "// ------------------------------------------------------------------ capture hooks (PlayModeScreenshot, F1)");
            Check(afterConvert.Length > 0 && afterAscend.Length > 0 && !afterConvert.Contains("Save") && !afterAscend.Contains("Save")
                  && !player.Contains("Save"),
                  "KILL: nothing from the ceremony's first frame to CONTINUE or abort writes the save, so the file a kill leaves is the one written at the decision");

            // The mannequin stand-in hook is presentation only.
            string standIn = Between(fusion, "public CeremonyPlayer CaptureStandInReveal(", "// ------------------------------------------------------------------ capture hooks (PlayModeScreenshot, F2)");
            Check(standIn.Contains("_ceremony.Play(") && !standIn.Contains("Session") && !standIn.Contains("Save") && !standIn.Contains("Grant"),
                  "MANNEQUIN: the stand-in reveal hook only replays the player, it grants, spends and saves nothing");

            // The capture families that close the gaps, and the kill snapshot each ceremony commit takes.
            Check(shots.Contains("rest.StartsWith(\"Dup\")") && shots.Contains("rest.StartsWith(\"Mann\")") && shots.Contains("rest.StartsWith(\"Top\")")
                  && shots.Contains("CeremonyKillSnapshot(app, name, \"\");") && shots.Contains("CeremonyKillSnapshot(app, name, uid);")
                  && shots.Contains("CeremonySkipProbe(name, ceremony);"),
                  "CAPTURE: CeremonyDup, CeremonyMann, CeremonySkip, AscendTop and AscendSkip exist, and every ceremony commit snapshots the save");

            // The define-built OFF variants are compiled and run by build-check's define probe.
            string check = Read(root, "Tools/build-check.ps1");
            string probe = Read(root, "Tools/DefineProbe/CeremonyProbe.cs");
            Check(check.Contains("EMBERFALL_FUSION_CEREMONY_OFF;EMBERFALL_ASCENSION_CEREMONY_OFF")
                  && check.Contains("\"FusionCeremonySwitch.Enabled=False\"") && check.Contains("\"AscensionCeremonySwitch.Enabled=False\"")
                  && probe.Contains("FusionCeremonySwitch.Enabled") && probe.Contains("AscensionCeremonySwitch.Enabled"),
                  "DEFINES: the define probe builds Core with both ceremony OFF defines and asserts both switches read off");

            string self = Read(root, "Tools/DevHarness/R85CeremonyGapsChecks.cs") + probe;
            Check(self.Length > 0 && self.IndexOf((char)0x2013) < 0 && self.IndexOf((char)0x2014) < 0, "DASHES: no en or em dash in the R85 files");
        }

        /// <summary>A conversion on a non-seed aspect, serialised the moment it is decided, then read back with nothing
        /// else. With duplicate, every five-star of the aspect is owned first, so the roll can only be a copy.</summary>
        private static void R85KillConvert(ContentDatabase db, bool duplicate)
        {
            string label = duplicate ? "DUPLICATE" : "NEW";
            PlayerProfile profile = GameSession.CreateNewProfile(db, 1700000000);
            GameSession session = new GameSession(db, profile);
            // The first aspect none of whose five-stars a new profile owns (the seed hero is deployed and stays).
            Aspect target = Aspect.Ember;
            List<HeroDef> pool = null;
            foreach (Aspect aspect in (Aspect[])Enum.GetValues(typeof(Aspect)))
            {
                List<HeroDef> candidate = session.ConversionPool(aspect);
                bool ownsOne = false;
                for (int p = 0; p < candidate.Count; p++) if (profile.Owns(candidate[p].Id)) ownsOne = true;
                if (!ownsOne && candidate.Count > 0) { target = aspect; pool = candidate; break; }
            }
            Check(pool != null, "KILL " + label + ": an aspect whose five-stars a new profile does not own (" + target + ")");
            if (pool == null) return;
            if (duplicate)
                for (int p = 0; p < pool.Count; p++) session.GrantHeroDirect(pool[p], 0);

            // Fodder of the aspect, three copies of each, offered the way CaptureOfferRecipe offers it.
            for (int i = 0; i < db.Heroes.Count; i++)
            {
                HeroDef def = db.Heroes[i];
                if (def.Aspect != target || def.Stars < 1 || def.Stars >= 5) continue;
                for (int n = 0; n < 3; n++) session.GrantHeroDirect(def, 0);
            }
            List<HeroInstance> bodies = new List<HeroInstance>();
            for (int i = 0; i < profile.Heroes.Count && session.ConversionBlocker(target, bodies) != null; i++)
            {
                HeroInstance hero = profile.Heroes[i];
                if (hero.Def == null || hero.Def.Aspect != target || hero.Def.Stars >= 5) continue;
                int offered = 0;
                while (offered < session.ConversionSpare(hero) && session.ConversionBlocker(target, bodies) != null) { bodies.Add(hero); offered++; }
            }

            ConversionResult result = session.Convert(target, bodies, 4242, 1700000100);
            Check(result.Success && result.IsNew == !duplicate,
                  "KILL " + label + ": the conversion is decided (" + (result.Success ? result.Hero.Name + ", " + (result.IsNew ? "NEW" : "DUPLICATE") : result.Message) + ")");
            if (!result.Success) return;

            // What SaveNow wrote. The kill: the session and profile are gone, only the text is left.
            string onDisk = SaveSerializer.Serialize(profile);
            string error;
            PlayerProfile reloaded = SaveSerializer.Deserialize(onDisk, db, out error);
            Check(reloaded != null && error == null, "KILL " + label + ": the save written at the decision reloads" + (error != null ? " (" + error + ")" : ""));
            if (reloaded == null) return;

            HeroInstance rolled = reloaded.FindHeroByDefId(result.Hero.Id);
            Check(rolled != null && rolled.Copies == result.Instance.Copies,
                  "KILL " + label + ": after reload " + result.Hero.Name + " is owned with " + (rolled != null ? rolled.Copies : 0)
                  + " cop" + (rolled != null && rolled.Copies == 1 ? "y" : "ies") + ", as in memory when the ceremony started");
            Check(reloaded.Heroes.Count == profile.Heroes.Count && R85Copies(reloaded) == R85Copies(profile),
                  "KILL " + label + ": after reload the collection matches (" + reloaded.Heroes.Count + " heroes, " + R85Copies(reloaded)
                  + " copies), so the spent bodies stay spent and the result stays granted");
        }

        /// <summary>The tier 1 to 2 ascension: the top tier, four copies, talent III. Serialised at the decision and read back.</summary>
        private static void R85KillAscendTop(ContentDatabase db)
        {
            PlayerProfile profile = GameSession.CreateNewProfile(db, 1700000000);
            GameSession session = new GameSession(db, profile);
            HeroDef def = null;
            for (int i = 0; i < db.Heroes.Count && def == null; i++)
                if (db.Heroes[i].Stars == 5 && db.Heroes[i].Talents.Count >= HeroDef.MaxTalents) def = db.Heroes[i];
            Check(def != null, "ASCEND TOP: a five-star with three talents exists");
            if (def == null) return;

            HeroInstance hero = session.GrantHeroDirect(def, 0);
            int firstCost = session.PreviewAscension(hero).CopiesNeeded;
            for (int guard = 0; guard < 12 && session.AscensionBlocker(hero) != null; guard++) session.GrantHeroDirect(def, 0);
            AscensionResult first = session.Ascend(hero, 1700000100);
            int topCost = session.PreviewAscension(hero).CopiesNeeded;
            for (int guard = 0; guard < 12 && session.AscensionBlocker(hero) != null; guard++) session.GrantHeroDirect(def, 0);
            string beforeStep = SaveSerializer.Serialize(profile);
            int copiesBefore = hero.Copies;
            AscensionResult top = session.Ascend(hero, 1700000200);
            Check(first.Success && top.Success && top.FromTier == 1 && top.ToTier == 2 && top.ToTier == StatMath.MaxAscensionTier(session.Balance),
                  "ASCEND TOP: tier 0 to 1, then tier 1 to 2, which is the top tier");
            Check(firstCost == 1 && topCost > 1 && top.CopiesSpent == topCost && hero.Copies == copiesBefore - topCost,
                  "ASCEND TOP: the first step costs 1 copy, the top step " + topCost + ", so several copies rise side by side");
            Check(hero.TalentSlotsUnlocked == HeroDef.MaxTalents && def.TalentAt(3) != null,
                  "ASCEND TOP: tier 2 opens talent III (" + (def.TalentAt(3) != null ? def.TalentAt(3).Name : "none") + ")");

            string error;
            PlayerProfile reloaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(profile), db, out error);
            HeroInstance back = reloaded != null ? reloaded.FindHeroByDefId(def.Id) : null;
            Check(back != null && back.Ascension == 2 && back.Copies == hero.Copies && back.Level == hero.Level
                  && back.TalentSlotsUnlocked == HeroDef.MaxTalents,
                  "KILL ASCEND TOP: after reload " + def.Name + " is at tier " + (back != null ? back.Ascension : -1) + " with "
                  + (back != null ? back.Copies : -1) + " copies and Level " + (back != null ? back.Level : -1) + ", talent III open");

            // A kill during the hold, before it completes, is before the decision: the save holds the old tier and the copies.
            PlayerProfile beforeHold = SaveSerializer.Deserialize(beforeStep, db, out error);
            HeroInstance old = beforeHold != null ? beforeHold.FindHeroByDefId(def.Id) : null;
            Check(old != null && old.Ascension == 1 && old.Copies == copiesBefore,
                  "KILL DURING THE HOLD: the save still holds tier 1 and all " + copiesBefore + " copies, so letting go or a kill costs nothing");
        }

        private static int R85Copies(PlayerProfile profile)
        {
            int n = 0;
            for (int i = 0; i < profile.Heroes.Count; i++) n += profile.Heroes[i].Copies;
            return n;
        }

        /// <summary>--reload-save: reads one save file with the deserialiser alone and prints what it holds, for the file the
        /// capture run copied in a ceremony's commit frame. Exit 0 when it loads.</summary>
        private static int RunReloadSave(ContentDatabase db, string path)
        {
            if (!File.Exists(path)) { Line("RELOAD " + path + ": no such file"); return 1; }
            string error;
            PlayerProfile profile = SaveSerializer.Deserialize(File.ReadAllText(path), db, out error);
            if (profile == null) { Line("RELOAD " + path + ": unreadable (" + error + ")"); return 1; }
            Line("RELOAD " + Path.GetFileName(path) + ": heroes " + profile.Heroes.Count + ", copies " + R85Copies(profile));
            for (int i = 0; i < profile.Heroes.Count; i++)
            {
                HeroInstance h = profile.Heroes[i];
                if (h.Def == null || h.Def.Stars < 5) continue;
                Line("RELOAD   " + h.DefId + " tier " + h.Ascension + " copies " + h.Copies + " Level " + h.Level
                     + " talent slots " + h.TalentSlotsUnlocked);
            }
            return 0;
        }
    }
}
