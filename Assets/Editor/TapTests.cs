#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Emberfall.Dev;
using Emberfall.Game;
using Emberfall.UI;
using Emberfall.Core.Model;
using Emberfall.Core.Session;

namespace Emberfall.EditorTools
{
    /// <summary>
    /// P2-TAPTESTS: the scenarios that drive REAL TAPS through the A2 screens, hosted by PlayModeScreenshot as the
    /// "Screen:Tap*" target family. The tapping itself is Emberfall.Dev.TapRunner (raycast the button's centre, send
    /// pointer events to what it hits, capture after it); this file only decides what to press and what each press should do.
    ///
    ///   Screen:TapTalents   nodes I, II, III, RUN, ASCEND, Run no talent, help disc, hero disc, back
    ///   Screen:TapEvents    the slot tabs, the Track, claim, back
    ///   Screen:TapHeroes    a hero, back, the filter chips, sort
    ///   Screen:TapAllies    Friends and Guild if the Hub reaches them, else a deep link, then back
    ///   Screen:TapBag       an item, the tabs, the detail panel, back
    ///   Screen:TapHub       every visible door and nav cell
    ///
    /// Each target starts from a clean scratch profile with onboarding complete (the standard seed of the R57 and R62 targets)
    /// and the same extra seeding the matching screenshot target uses. Scratch identity only. A Buy button is never pressed.
    /// </summary>
    internal static class TapTests
    {
        private static readonly string[] Names = { "TapTalents", "TapEvents", "TapHeroes", "TapAllies", "TapBag", "TapHub" };

        private static TapRunner _runner;
        private static string _name = "";
        private static int _doneAt;

        internal static bool IsTarget(string name)
        {
            return Array.IndexOf(Names, name) >= 0;
        }

        internal static void Pump(GameApp app, string name, int frame, int slot)
        {
            const int StartAt = 10;
            if (frame < StartAt) return;

            if (_runner == null || _name != name)
            {
                if (!EditorScratchIdentity.IsScratch)
                {
                    Debug.LogError("TapTests: " + name + " seeds a profile, so it only runs on the scratch identity. Skipping.");
                    PlayModeScreenshot.TapTargetDone(slot, frame);
                    return;
                }
                string tag = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                PlayerProfile fresh = GameSession.CreateNewProfile(app.Session.Content, TimeUtil.NowUnix());
                Onboarding.MarkComplete(fresh);
                SaveService.Save(fresh);
                app.AdoptSaveFromDisk();
                _name = name;
                _doneAt = 0;
                Install();
                _runner = new TapRunner(app, name, tag);
                _runner.Start(Script(app, name, _runner));
                Debug.Log("TapTests: " + name + " started, tag " + tag);
            }

            PlayModeScreenshot.KeepGameViewFresh(frame);
            _runner.Pump();
            if (!_runner.Done) return;
            if (_doneAt == 0)
            {
                _doneAt = frame;
                Debug.Log("TapTests: " + name + " done, " + _runner.Taps + " taps, " + _runner.Problems + " problems");
                // The line capture-batch reads to count a target as captured (the last capture of the run).
                Debug.Log("PlayModeScreenshot: requested " + _runner.LastShot + ".png");
            }
            if (frame > _doneAt + 30)
            {
                _runner = null;
                _name = "";
                PlayModeScreenshot.TapTargetDone(slot, frame);
            }
        }

        // ------------------------------------------------------------------ the finger (editor side of TapHost)

        private static void Install()
        {
            TapHost.Measure = Measure;
            TapHost.Press = Press;
        }

        private static Vector2[] Measure(RectTransform rt)
        {
            Canvas canvas = rt.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector3 centre = (corners[0] + corners[2]) * 0.5f;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            Vector2 d = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            return new Vector2[] { RectTransformUtility.WorldToScreenPoint(cam, centre), new Vector2(Mathf.Abs(d.x - a.x), Mathf.Abs(d.y - a.y)) };
        }

        private static string PathOf(Transform t)
        {
            string path = t.name;
            for (int depth = 0; t.parent != null && depth < 12; depth++) { t = t.parent; path = t.name + "/" + path; }
            return path;
        }

        /// <summary>
        /// Raycasts the point and sends pointer enter, down, up and click to the first hit, as StandaloneInputModule does.
        /// Handled: some object under the point takes a click. Landed: that object is the button the tap was meant for.
        /// </summary>
        private static TapPress Press(GameObject want, Vector2 point)
        {
            TapPress result = new TapPress();
            EventSystem es = EventSystem.current != null ? EventSystem.current : UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            if (es == null) { result.Hit = "no EventSystem"; return result; }

            PointerEventData ped = new PointerEventData(es);
            ped.position = point;
            ped.pressPosition = point;
            ped.button = PointerEventData.InputButton.Left;
            ped.clickCount = 1;
            ped.clickTime = Time.unscaledTime;
            List<RaycastResult> hits = new List<RaycastResult>();
            es.RaycastAll(ped, hits);
            if (hits.Count == 0) return result;

            RaycastResult top = hits[0];
            GameObject target = top.gameObject;
            result.Hit = PathOf(target.transform);
            ped.pointerCurrentRaycast = top;
            ped.pointerPressRaycast = top;
            ped.pointerEnter = target;

            GameObject clickHandler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(target);
            result.Landed = clickHandler != null && clickHandler == want;

            ExecuteEvents.Execute(target, ped, ExecuteEvents.pointerEnterHandler);
            GameObject down = ExecuteEvents.ExecuteHierarchy(target, ped, ExecuteEvents.pointerDownHandler);
            GameObject press = down != null ? down : clickHandler;
            ped.pointerPress = press;
            ped.rawPointerPress = target;
            ped.eligibleForClick = true;
            if (press != null) ExecuteEvents.Execute(press, ped, ExecuteEvents.pointerUpHandler);
            if (press != null && press == clickHandler) ExecuteEvents.Execute(press, ped, ExecuteEvents.pointerClickHandler);
            ExecuteEvents.Execute(target, ped, ExecuteEvents.pointerExitHandler);
            result.Handled = clickHandler != null;
            return result;
        }

        private static IEnumerator Script(GameApp app, string name, TapRunner r)
        {
            switch (name)
            {
                case "TapTalents": return Talents(app, r);
                case "TapEvents": return Events(app, r);
                case "TapHeroes": return Heroes(app, r);
                case "TapAllies": return Allies(app, r);
                case "TapBag": return Bag(app, r);
                default: return Hub(app, r);
            }
        }

        // ------------------------------------------------------------------ Talents

        private static IEnumerator Talents(GameApp app, TapRunner r)
        {
            HeroInstance subject = PlayModeScreenshot.TalentSubject(app);
            if (subject == null) { yield return r.Skip("Talents", "a hero with talents", "no owned hero authors talents"); yield break; }
            app.Router.Talents.SetHero(subject);
            yield return r.ShowFromHub(ScreenId.Talents);
            yield return r.Shot("start");
            yield return r.Dump("start");

            yield return r.Tap("Talent2", "node II lights and the detail panel reads talent II", TapExpect.Change);
            yield return r.Tap("Talent3", "node III lights and the detail panel reads talent III (locked)", TapExpect.Change);
            yield return r.Tap("Talent1", "node I lights and the detail panel reads talent I", TapExpect.Change);
            yield return r.Tap("Talent2", "node II lights again", TapExpect.Change);
            yield return r.Dump("node-II");
            yield return r.Tap("text:RUN THIS", "RUN makes talent II the running pick (RUNNING chip moves)", TapExpect.Change);
            yield return r.Dump("after-run");
            yield return r.Tap("Talent3", "node III lights, the ASCEND button shows", TapExpect.Change);
            yield return r.Dump("node-III");
            yield return r.Tap("text:ASCEND", "ASCEND opens the Fusion page, as the old locked card did", TapExpect.Screen, ScreenId.Fusion);
            if (app.Router.Current == null || app.Router.Current.Id != ScreenId.Talents)
            {
                yield return r.Shot("fusion-page");
                yield return r.SystemBack("Back from Fusion returns to the Talents page", TapExpect.Screen, ScreenId.Talents);
            }
            if (app.Router.Current == null || app.Router.Current.Id != ScreenId.Talents)
                yield return r.ShowFromHub(ScreenId.Talents);
            yield return r.Tap("text:Run no talent", "Run no talent clears the pick (no RUNNING chip)", TapExpect.Change);
            yield return r.Tap("Help", "the help disc opens the talents notice", TapExpect.Layer);
            yield return r.Dump("help-open");
            yield return r.Tap("text:OK", "OK closes the notice", TapExpect.Change);
            yield return r.Tap("Hero0", "the hero disc selects that hero (nothing changes when it is the lit one)", TapExpect.Any);
            yield return r.Tap("Back", "Back returns to the Hub", TapExpect.Screen, ScreenId.MainMenu);
        }

        // ------------------------------------------------------------------ Events

        private static IEnumerator Events(GameApp app, TapRunner r)
        {
            PlayModeScreenshot.SeedLiveEvents(app, "LiveEventsWeekly");
            yield return r.ShowFromHub(ScreenId.LiveEvents);
            yield return r.Shot("start");
            yield return r.Dump("start");

            yield return r.Tap("TabMONTHLY", "the MONTHLY tab shows the monthly event", TapExpect.Change);
            yield return r.Tap("TabWEEKLY", "the WEEKLY tab shows the weekly event", TapExpect.Change);
            // The LIMITED-TIME EVENTS tab is a door to the Events list screen, whose Back returns to this page.
            yield return r.Tap("LimitedEvents", "the LIMITED-TIME EVENTS tab opens the limited events list [screen Events]", TapExpect.Screen, ScreenId.Events);
            yield return r.Dump("limited");
            yield return r.Tap("Back", "Back from the limited list returns to the live events page [screen LiveEvents]", TapExpect.Screen, ScreenId.LiveEvents);

            // The Track: a purchase button is never pressed (Belgian rule), so a Buy_ control is recorded as skipped.
            TapCandidate track = r.Find("text:TRACK") ?? r.Find("Buy_event_track*");
            if (track == null) yield return r.Skip("TRACK", "open the Track", "no control with TRACK in its label is on the page");
            else if (track.Button.name.StartsWith("Buy_")) yield return r.Skip(track.Button.name, "open the Track", "this is a purchase button (Buy_), never tapped");
            else yield return r.Tap("text:TRACK", "opens the Track", TapExpect.Change);

            TapCandidate claim = r.Find("Claim");
            if (claim == null || !claim.Button.interactable) yield return r.Skip("Claim", "claim the ready quest", "nothing is claimable on this page");
            else yield return r.Tap("Claim", "claim pays the ready quest and the page refreshes", TapExpect.Change);

            yield return r.Dump("end");
            yield return r.Tap("Back", "Back returns to the Hub", TapExpect.Screen, ScreenId.MainMenu);
        }

        // ------------------------------------------------------------------ Heroes

        private static IEnumerator Heroes(GameApp app, TapRunner r)
        {
            PlayModeScreenshot.R55Seed(app, "Pick");
            yield return r.ShowFromHub(ScreenId.Heroes);
            yield return r.Shot("start");
            yield return r.Dump("start");

            yield return r.Tap("Card0", "the first hero opens Hero Detail", TapExpect.Screen, ScreenId.HeroDetail);
            yield return r.Dump("hero-detail");
            yield return r.Tap("Back", "Back returns to the Heroes list", TapExpect.Screen, ScreenId.Heroes);
            for (int i = 1; i <= 6; i++)
                yield return r.Tap("Filter*#" + i, "aspect chip " + i + " filters the list and lights teal", TapExpect.Change);
            yield return r.Tap("FilterAll", "the All chip clears the filter", TapExpect.Change);
            yield return r.Tap("Sort", "Sort cycles the order", TapExpect.Change);
            yield return r.Tap("Back", "Back returns to the Hub", TapExpect.Screen, ScreenId.MainMenu);
        }

        // ------------------------------------------------------------------ Allies

        private static IEnumerator Allies(GameApp app, TapRunner r)
        {
            yield return r.Home();
            yield return r.Dump("hub");
            string[] doors = { "FRIENDS", "GUILD" };
            ScreenId[] screens = { ScreenId.Friends, ScreenId.Guild };
            for (int i = 0; i < doors.Length; i++)
            {
                TapCandidate door = r.Find("text:" + doors[i]);
                if (door != null)
                {
                    yield return r.Tap("text:" + doors[i], "the " + doors[i] + " door opens its screen", TapExpect.Screen, screens[i]);
                    yield return r.Dump(doors[i].ToLowerInvariant());
                    yield return r.Tap("Back", "Back returns to the Hub", TapExpect.Screen, ScreenId.MainMenu);
                }
                else
                {
                    yield return r.Skip("text:" + doors[i], "the " + doors[i] + " door opens its screen", "not reachable by tap: the offline Hub shows no " + doors[i] + " door");
                    // The deep link the Hub still has (Router.Show), so the offline face and its Back are driven too.
                    app.Router.Show(screens[i]);
                    yield return r.Settle();
                    yield return r.Shot("deeplink-" + doors[i].ToLowerInvariant());
                    yield return r.Dump("deeplink-" + doors[i].ToLowerInvariant());
                    yield return r.Tap("Back", "Back from the deep-linked " + doors[i] + " screen leaves it", TapExpect.Change);
                }
            }
        }

        // ------------------------------------------------------------------ Bag

        private static IEnumerator Bag(GameApp app, TapRunner r)
        {
            PlayModeScreenshot.PopulateItems(app);
            yield return r.ShowFromHub(ScreenId.Inventory);
            yield return r.Shot("start");
            yield return r.Dump("start");

            // The first cell is the one the screen selects on open, so tapping it first changes nothing. Tap the second, then the first.
            yield return r.Tap("Cell_*#1", "the second item cell selects it and the detail panel refills", TapExpect.Change);
            yield return r.Dump("item-selected");
            yield return r.Tap("Cell_*", "the first item cell selects it again and the detail panel refills", TapExpect.Change);
            yield return r.Tap("Rail1", "the second tab shows its items", TapExpect.Change);
            yield return r.Tap("Rail0", "the first tab shows its items", TapExpect.Change);
            yield return r.Tap("Cell_*#2", "an item cell selects it after the tab change", TapExpect.Change);
            TapCandidate primary = r.Find("Equip");
            if (primary != null)
            {
                // Equip opens a hero picker over the screen; Back is covered until the picker is dismissed.
                yield return r.Tap("Equip", "the detail panel's main button opens the hero picker", TapExpect.Change);
                yield return r.Dump("picker");
                yield return r.Tap("text:CANCEL", "Cancel closes the hero picker", TapExpect.Change);
            }
            else yield return r.Skip("Equip", "equip the selected item", "no Equip button on the detail panel");
            yield return r.Tap("Back", "Back returns to the Hub", TapExpect.Screen, ScreenId.MainMenu);
        }

        // ------------------------------------------------------------------ Hub

        private static IEnumerator Hub(GameApp app, TapRunner r)
        {
            yield return r.Home();
            yield return r.Shot("start");
            yield return r.Dump("start");

            List<TapCandidate> all = r.Candidates();
            List<string> specs = new List<string>();
            List<string> notes = new List<string>();
            Dictionary<string, int> seen = new Dictionary<string, int>();
            for (int i = 0; i < all.Count; i++)
            {
                int k;
                seen.TryGetValue(all[i].Path, out k);
                seen[all[i].Path] = k + 1;
                specs.Add("path:" + all[i].Path + "|" + k);
                notes.Add(all[i].Button.name + " [" + all[i].Label.Replace('\n', ' ') + "]");
            }

            for (int i = 0; i < specs.Count; i++)
            {
                string label = notes[i];
                if (label.StartsWith("Buy_") || label.ToUpperInvariant().Contains("DEV"))
                {
                    yield return r.Skip(specs[i], "the control " + label + " does its job", "skipped: a purchase or a development control");
                    continue;
                }
                yield return r.Home();
                yield return r.Tap(specs[i], label + " opens its screen, sheet or notice", TapExpect.Change);
            }
            yield return r.Home();
        }
    }
}
#endif
