using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Localization;
using CarParty.Players;
using CarParty.UI.Hud;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>The Stats station: a trophy shelf (bare plinth until earned), a plaque for the focused one, the numbers page on its screen.</summary>
    public partial class GameUI
    {
        // -1 the whole shelf, 0..n-1 a trophy, n the screen
        int trophyFocus = -1;
        bool trophyGentle;
        readonly Queue<int> spotQueue = new();
        int spotting = -1;
        float spotUntil, chimeAt = -1f;

        VisualElement plaque, plaqueFill;
        Label plaqueTier, plaqueName, plaqueText, plaqueProgress, plaqueNew;

        VisualElement trophyHead;
        Label trophyCount;
        readonly Dictionary<TrophyTier, Label> tierCounts = new();

        static readonly TrophyTier[] Tiers = { TrophyTier.Bronze, TrophyTier.Silver, TrophyTier.Gold, TrophyTier.Diamond };

        int TrophyCount => garage ? garage.Trophies.Count : 0;

        bool StatsScreenFocused => page == Page.Stats && trophyFocus >= TrophyCount;

        // how many are won, over the shelf: all of them, then by metal
        void BuildTrophyHead()
        {
            trophyHead = With(new VisualElement(), "trophy-head");
            trophyHead.Add(Loc.Bind(Text("", "trophy-head-title"), "ui.trophy.title"));
            trophyCount = Text("", "trophy-head-count");
            trophyHead.Add(trophyCount);
            foreach (var tier in Tiers)
            {
                var count = Text("", "trophy-head-tier", "trophy-head-tier--" + tier.ToString().ToLowerInvariant());
                tierCounts[tier] = count;
                trophyHead.Add(count);
            }
            foreach (var e in trophyHead.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore;
            trophyHead.style.display = DisplayStyle.None;
            root.Add(trophyHead);
        }

        void CountTrophies()
        {
            int all = 0;
            foreach (var tier in Tiers)
            {
                int won = 0, of = 0;
                foreach (var slot in garage.Trophies)
                {
                    if (slot.achievement.Tier != tier) continue;
                    of++;
                    if (Achievements.IsEarned(slot.achievement)) won++;
                }
                all += won;
                SetText(tierCounts[tier], Loc.T("ui.trophy.progress", ("a", won), ("b", of)));
                Show(tierCounts[tier], of > 0);
            }
            SetText(trophyCount, Loc.T("ui.trophy.progress", ("a", all), ("b", TrophyCount)));
        }

        void BuildTrophyPlaque()
        {
            BuildTrophyHead();
            plaque = With(new VisualElement(), "trophy-plaque");
            plaque.pickingMode = PickingMode.Ignore;
            plaqueNew = Loc.Bind(Text("", "trophy-plaque-new"), "ui.trophy.new");
            plaque.Add(plaqueNew);
            plaqueTier = Text("", "trophy-plaque-tier");
            plaque.Add(plaqueTier);
            plaqueName = Text("", "trophy-plaque-name");
            plaque.Add(plaqueName);
            plaqueText = Text("", "trophy-plaque-text");
            plaque.Add(plaqueText);
            var bar = With(new VisualElement(), "trophy-plaque-bar");
            plaqueFill = With(new VisualElement(), "trophy-plaque-fill");
            bar.Add(plaqueFill);
            plaqueProgress = Text("", "trophy-plaque-progress");
            plaque.Add(Row(bar, plaqueProgress));
            foreach (var e in plaque.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore;
            plaque.style.display = DisplayStyle.None;
            root.Add(plaque);
        }

        /// <summary>Tests: puts a trophy in focus as the arrows would (-1 the whole shelf).</summary>
        public void FocusTrophyForTest(int index)
        {
            SkipSpotlight();
            FocusTrophy(index);
        }

        /// <summary>Tests: the trophy of one achievement in focus.</summary>
        public void FocusTrophyForTest(string achievement)
        {
            for (int i = 0; i < TrophyCount; i++)
                if (garage.Trophies[i].achievement.Id == achievement) FocusTrophyForTest(i);
        }

        /// <summary>Tests: every trophy on the shelf as if earned (nothing is saved).</summary>
        public void ShowAllTrophiesForTest(bool on)
        {
            if (garage) garage.ShowAllTrophies(on);
        }

        void ShowPlaque(bool visible)
        {
            if (plaque != null) plaque.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void EnterTrophies()
        {
            var gm = Core.GameManager.Instance ? Core.GameManager.Instance : FindAnyObjectByType<Core.GameManager>();
            if (gm && gm.Modes.Count > 0)
            {
                var keys = new List<string>();
                foreach (var mode in gm.Modes)
                    if (mode) keys.Add(mode.GetType().Name);
                Achievements.ModeKeys = keys;
            }
            Achievements.Check();
            garage.RefreshTrophies();
            CountTrophies();
            trophyFocus = -1;
            trophyGentle = false;
            spotQueue.Clear();
            spotting = -1;
            chimeAt = -1f;
            var slots = garage.Trophies;
            for (int i = 0; i < slots.Count; i++)
                if (Achievements.IsNew(slots[i].achievement)) spotQueue.Enqueue(i);
            // a handful at most; older ones just stand there
            while (spotQueue.Count > 3) Achievements.MarkSeen(slots[spotQueue.Dequeue()].achievement);
        }

        void LeaveTrophies()
        {
            if (garage)
            {
                garage.SetTrophySpot(-1, 0f);
                garage.SetTrophyGlint(-1);
            }
            spotQueue.Clear();
            spotting = -1;
            chimeAt = -1f;
            trophyFocus = -1;
            ShowPlaque(false);
            Show(trophyHead, false);
        }

        void StatsShot(out Vector3 position, out Quaternion rotation, out float fov)
        {
            fov = ScreenFov;
            float aspect = garageCam ? garageCam.aspect : 16f / 9f;
            int n = TrophyCount;
            if (trophyFocus >= n && garage.HasDisplay(GarageDisplay.Stats))
            {
                garage.DisplayCamera(GarageDisplay.Stats, fov, aspect, out position, out rotation);
                return;
            }
            garage.ShelfCamera(fov, aspect, out position, out rotation);
            // the mouse resting on one only lights it; picking it goes close
            if (trophyFocus < 0 || trophyFocus >= n || trophyGentle) return;
            garage.TrophyCamera(trophyFocus, out position, out rotation);
        }

        void FocusTrophy(int index, bool gentle = false)
        {
            int n = TrophyCount;
            if (index > n || index < -1) index = -1;
            if (index == n && !garage.HasDisplay(GarageDisplay.Stats)) index = -1;
            if (index == trophyFocus && gentle == trophyGentle) return;
            if (index != trophyFocus) SoundBank.PlayUi(SoundBank.UiHover, 0.35f);
            // the camera moves only when its shot changes: hovering along the shelf keeps it still (a move under a resting
            // pointer would bring another trophy under it, and the camera would bounce between them)
            bool wasShelf = trophyFocus < 0 || trophyGentle && trophyFocus < n;
            trophyFocus = index;
            trophyGentle = gentle && index >= 0 && index < n;
            garage.SetTrophyGlint(index >= 0 && index < n ? index : -1);
            bool shelf = index < 0 || trophyGentle;
            if (!(wasShelf && shelf)) Go(StatsShot);
        }

        void TickTrophies(float now)
        {
            if (chimeAt >= 0f && now >= chimeAt)
            {
                chimeAt = -1f;
                SoundBank.PlayUi(SoundBank.Ding, 0.3f);
            }
            if (spotting >= 0 && now >= spotUntil)
            {
                Achievements.MarkSeen(garage.Trophies[spotting].achievement);
                garage.SetTrophySpot(-1, 0f);
                spotting = -1;
                if (spotQueue.Count == 0) FocusTrophy(-1);
                else StartSpot(now);
                return;
            }
            if (spotting < 0 && spotQueue.Count > 0 && trophyFocus == -1 && !rig.Moving(now)) StartSpot(now);
        }

        void StartSpot(float now)
        {
            spotting = spotQueue.Dequeue();
            FocusTrophy(spotting);
            garage.SetTrophySpot(spotting, 1f);
            bool top = garage.Trophies[spotting].achievement.Tier == TrophyTier.Diamond;
            spotUntil = now + rig.Duration + (top ? 2.4f : 1.3f);
            SoundBank.PlayUi(SoundBank.Ding, 0.45f);
            chimeAt = top ? now + rig.Duration + 0.35f : -1f;
        }

        void SkipSpotlight()
        {
            if (spotting < 0 && spotQueue.Count == 0) return;
            if (spotting >= 0) Achievements.MarkSeen(garage.Trophies[spotting].achievement);
            foreach (int i in spotQueue) Achievements.MarkSeen(garage.Trophies[i].achievement);
            spotQueue.Clear();
            spotting = -1;
            chimeAt = -1f;
            garage.SetTrophySpot(-1, 0f);
        }

        void StatsInput(Keyboard keys, Mouse mouse, Gamepad pad, bool overUi, bool typing)
        {
            int n = TrophyCount;
            Vector2 dir = Vector2.zero;
            if (keys != null && !typing)
            {
                if (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame) dir = Vector2.left;
                else if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) dir = Vector2.right;
                else if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) dir = Vector2.up;
                else if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) dir = Vector2.down;
            }
            if (dir == Vector2.zero && pad != null && !StatsScreenFocused) dir = PadDirection(pad);
            if (pad != null && (pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame))
                dir = pad.leftShoulder.wasPressedThisFrame ? Vector2.left : Vector2.right;
            bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;
            bool moved = mouse != null && mouse.delta.ReadValue().sqrMagnitude > 0.25f;
            if (dir != Vector2.zero || click) SkipSpotlight();
            if (spotting >= 0) return;

            if (dir != Vector2.zero && n > 0)
            {
                FocusTrophy(TrophyToward(dir));
                return;
            }

            if (mouse == null || overUi || !garageCam) return;
            Vector2 pointer = mouse.position.ReadValue();
            if (click && trophyFocus != n && garage.DisplayUv(GarageDisplay.Stats, garageCam.ScreenPointToRay(pointer), out _))
            {
                FocusTrophy(n);
                return;
            }
            if (!moved && !click) return;
            // close on a picked trophy: hovering does not pull the camera off it
            if (!click && trophyFocus >= 0 && trophyFocus < n && !trophyGentle) return;
            int best = -1;
            float bestDistance = 70f * 70f * (Screen.height / 1080f) * (Screen.height / 1080f);
            for (int i = 0; i < n; i++)
            {
                var p = garageCam.WorldToScreenPoint(garage.TrophyPoint(i));
                if (p.z <= 0f) continue;
                float d = ((Vector2)p - pointer).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            if (best >= 0) FocusTrophy(best, gentle: !click);
        }

        // the nearest trophy that way on the picture; past the last one on the right, the screen, and back
        int TrophyToward(Vector2 dir)
        {
            int n = TrophyCount;
            bool screen = garage.HasDisplay(GarageDisplay.Stats);
            Vector2 Point(int i) => garageCam.WorldToScreenPoint(i >= n ? garage.DisplayPoint(GarageDisplay.Stats, new Vector2(0.5f, 0.5f)) : garage.TrophyPoint(i));
            if (trophyFocus < 0)
            {
                // from the whole shelf: the far end the arrow points from
                int pick = 0;
                for (int i = 1; i < n; i++)
                {
                    float a = Vector2.Dot(Point(i), dir), b = Vector2.Dot(Point(pick), dir);
                    if (a < b) pick = i;
                }
                return pick;
            }
            Vector2 from = Point(trophyFocus);
            int best = -1;
            float bestCost = float.MaxValue;
            for (int i = 0; i < n + (screen ? 1 : 0); i++)
            {
                if (i == trophyFocus) continue;
                Vector2 d = Point(i) - from;
                float along = Vector2.Dot(d, dir);
                if (along < 8f) continue;
                float across = Mathf.Abs(dir.x != 0f ? d.y : d.x);
                float cost = along + across * 2.5f;
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = i;
                }
            }
            return best >= 0 ? best : trophyFocus;
        }

        static string TierClass(TrophyTier tier) => tier switch
        {
            TrophyTier.Bronze => "trophy-plaque--bronze",
            TrophyTier.Silver => "trophy-plaque--silver",
            TrophyTier.Gold => "trophy-plaque--gold",
            _ => "trophy-plaque--diamond",
        };

        void PlacePlaque()
        {
            bool shown = garageActive && page == Page.Stats && trophyFocus >= 0 && trophyFocus < TrophyCount && quitStage == 0;
            ShowPlaque(shown);
            if (!shown) return;
            var slot = garage.Trophies[trophyFocus];
            var a = slot.achievement;
            bool earned = Achievements.IsEarned(a);
            SetText(plaqueTier, a.TierName);
            SetText(plaqueName, a.Name);
            SetText(plaqueText, a.Description);
            int have = Achievements.ShownProgress(a), need = a.Target;
            SetText(plaqueProgress, earned ? Loc.T("ui.trophy.done") : Loc.T("ui.trophy.progress", ("a", have), ("b", need)));
            SmoothBar.Width(plaqueFill, (float)have / Mathf.Max(1, need));
            plaque.EnableInClassList("trophy-plaque--locked", !earned);
            foreach (var tier in Tiers) plaque.EnableInClassList(TierClass(tier), tier == a.Tier);
            plaqueNew.style.display = spotting == trophyFocus ? DisplayStyle.Flex : DisplayStyle.None;
            var at = garageCam.WorldToScreenPoint(garage.TrophyPoint(trophyFocus));
            PlaceNear(plaque, at, 120f * root.layout.height / Mathf.Max(1f, garageCam.pixelHeight));
        }
    }
}
