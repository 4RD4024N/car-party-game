using System.Linq;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Modes;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>Title card before each round: mode, goal, keys, round number.</summary>
    public sealed class ModeCard : VisualElement
    {
        readonly VisualElement badge, body, wipe;
        readonly Label title, rule, record, twist, footer, ribbon, chip;
        readonly GlyphText keys;
        Texture2D icon;
        Color accent = Color.white;
        int shownRound = -1;
        bool twistLanded;
        GameMode shownMode;

        public ModeCard()
        {
            AddToClassList("round-card");
            pickingMode = PickingMode.Ignore;
            body = Make<VisualElement>("round-card-body");
            badge = Make<VisualElement>("round-card-badge");
            var info = Make<VisualElement>("round-card-info");
            footer = Make<Label>("round-card-footer");
            chip = Make<Label>("round-card-chip");
            title = Make<Label>("round-card-title");
            rule = Make<Label>("round-card-rule");
            info.Add(footer);
            info.Add(chip);
            info.Add(title);
            info.Add(rule);
            record = Make<Label>("round-card-record");
            info.Add(record);
            body.Add(badge);
            body.Add(info);
            Add(body);
            keys = new GlyphText();
            keys.AddToClassList("round-card-keys");
            Add(keys);
            twist = Make<Label>("round-card-twist");
            Add(twist);
            ribbon = Loc.Bind(Make<Label>("round-card-ribbon"), "ui.card.new");
            Add(ribbon);
            wipe = BroadcastMotion.WipeBar();
            Add(wipe);
            style.display = DisplayStyle.None;
        }

        // the player's own best and the best among Steam friends (it may come in while the card is up)
        void RefreshRecord(GameMode mode)
        {
            string key = mode.RecordKey;
            string text = string.Empty;
            // the daily run: today's board, not the lasting record
            if (Core.DailyChallenge.Applies(mode))
            {
                var plan = Core.DailyChallenge.Running;
                int today = Core.DailyChallenge.Best(plan.Day);
                var rivals = Networking.SteamLeaderboards.FriendsBest(plan.BoardKey, plan.LowerIsBetter);
                text = Loc.T("ui.daily.card");
                if (today > 0) text += "   ·   " + Loc.T("ui.daily.best", ("a", plan.Format(today)));
                if (rivals.HasValue)
                    text += "   ·   " + Loc.T("ui.card.record.friends", ("player", rivals.Value.Name), ("a", plan.Format(rivals.Value.Value)));
                key = null;
            }
            if (!string.IsNullOrEmpty(key))
            {
                int mine = Players.PlayerStats.Best(key);
                var friends = Networking.SteamLeaderboards.FriendsBest(key, mode.RecordLowerIsBetter);
                if (mine > 0) text = Loc.T("ui.card.record.mine", ("a", mode.FormatRecord(mine)));
                if (friends.HasValue)
                    text += (text.Length > 0 ? "   ·   " : string.Empty)
                            + Loc.T("ui.card.record.friends", ("player", friends.Value.Name), ("a", mode.FormatRecord(friends.Value.Value)));
            }
            if (record.text != text) record.text = text;
            record.style.display = text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static T Make<T>(string className) where T : VisualElement, new()
        {
            var e = new T { pickingMode = PickingMode.Ignore };
            e.AddToClassList(className);
            return e;
        }

        public void Refresh(GameManager gm, bool inMatch)
        {
            bool up = inMatch && gm && gm.State == GameState.Countdown && gm.Mode
                      && gm.StateTimeRemaining > gm.CountdownSeconds - 0.05f;
            style.display = up ? DisplayStyle.Flex : DisplayStyle.None;
            if (!up)
            {
                shownMode = null;
                return;
            }

            if (gm.Mode != shownMode || gm.RoundNumber != shownRound)
            {
                shownMode = gm.Mode;
                shownRound = gm.RoundNumber;
                (icon, accent) = LookOf(gm.Mode);
                title.text = gm.Mode.DisplayName;
                ribbon.style.display = ModeIntro.IsNew(gm.Mode) ? DisplayStyle.Flex : DisplayStyle.None;
                rule.text = ModeIntro.Goal(gm.Mode);
                keys.Key = ModeIntro.KeysKey(gm.Mode);
                keys.style.display = keys.IsEmpty ? DisplayStyle.None : DisplayStyle.Flex;
                bool twisted = gm.Mutator != RoundMutator.None;
                twist.text = twisted
                    ? Loc.T("ui.twist.chip", ("a", GameManager.MutatorTitle(gm.Mutator))) + $"\n<size=24>{TwistSource(gm)}{GameManager.MutatorHint(gm.Mutator)}</size>" : string.Empty;
                twist.style.display = twisted ? DisplayStyle.Flex : DisplayStyle.None;
                twistLanded = !twisted;
                var close = gm.IsFinalRound ? null : gm.Players.Where(p => p).OrderByDescending(p => p.Score)
                    .FirstOrDefault(p => p.Score > 0 && gm.PointsToWin - p.Score <= 3 && p.Score < gm.PointsToWin);
                chip.text = gm.IsFinalRound ? Loc.T("round.final") : close ? Loc.T("hud.match.point", ("player", close.DisplayName)) : string.Empty;
                chip.EnableInClassList("round-card-chip--final", gm.IsFinalRound);
                chip.style.display = string.IsNullOrEmpty(chip.text) ? DisplayStyle.None : DisplayStyle.Flex;
                footer.text = gm.IsFinalRound ? Loc.T("ui.card.final")
                    : Loc.T("ui.card.round", ("a", Mathf.Max(1, gm.RoundNumber)), ("b", gm.PointsToWin));
                style.borderTopColor = accent;
                title.style.borderLeftColor = accent;
                wipe.style.backgroundColor = accent;
                badge.style.backgroundImage = icon ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.None);
                SoundBank.PlayUi(SoundBank.CardIn, 0.8f);
            }

            RefreshRecord(gm.Mode);

            float total = Mathf.Max(0.5f, gm.IntroSeconds);
            float left = gm.StateTimeRemaining - gm.CountdownSeconds;
            float age = total - left;
            float enter = BroadcastMotion.Out(age / 0.2f);
            float leave = BroadcastMotion.InOut(1f - left / 0.25f);
            style.opacity = Mathf.Clamp01(age / 0.06f) * (1f - leave);
            style.translate = new Translate(Length.Percent(-50f - 4f * (1f - enter) + 6f * leave), Length.Percent(-50f));
            bool shown = BroadcastMotion.Wipe(wipe, age);
            body.style.opacity = shown ? 1f : 0f;
            float info = BroadcastMotion.Out((age - BroadcastMotion.WipeCover) / 0.18f);
            body.style.translate = new Translate(-16f * (1f - info), 0f);
            float keysIn = BroadcastMotion.Out((age - BroadcastMotion.WipeCover - 0.08f) / 0.18f);
            keys.style.translate = new Translate(-16f * (1f - keysIn), 0f);
            keys.style.opacity = shown ? keysIn : 0f;

            float landing = BroadcastMotion.Out((age - TwistDelay) / 0.18f);
            twist.style.opacity = age < TwistDelay ? 0f : landing;
            twist.style.translate = new Translate(-24f * (1f - landing), 0f);
            if (!twistLanded && age >= TwistDelay + 0.1f)
            {
                twistLanded = true;
                SoundBank.PlayUi(SoundBank.Stamp, 0.9f);
                SoundBank.PlayUi(SoundBank.UiBoostReady, 0.45f);
            }
        }

        const float TwistDelay = 0.55f;

        // player-typed name: no tags
        static string TwistSource(GameManager gm) =>
            string.IsNullOrEmpty(gm.TwistBy) ? string.Empty : Loc.T("ui.card.twistby", ("player", gm.TwistBy.Replace("<", string.Empty))) + " ";

        // keep mode_icons.py ACCENTS in step; new modes get the yellow
        public static (Texture2D icon, Color color) LookOf(GameMode mode)
        {
            string name = mode.GetType().Name;
            if (!Icons.TryGetValue(name, out var icon)) Icons[name] = icon = Resources.Load<Texture2D>($"ModeIcons/{name}");
            return (icon, ColorOf(name));
        }

        static readonly System.Collections.Generic.Dictionary<string, Texture2D> Icons = new();

        static Color ColorOf(string mode) => mode switch
        {
            "RaceMode" => Hex(0xFFC72C),
            "StuntRaceMode" => Hex(0xFF8A1F),
            "CombatRaceMode" => Hex(0xE63B2E),
            "DerbyMode" => Hex(0xA65A2E),
            "SumoMode" => Hex(0xD94F70),
            "KingCarMode" => Hex(0xB5179E),
            "DriftMode" => Hex(0xFF7BC5),
            "BombMode" => Hex(0x8E5BD9),
            "KingOfTheHillMode" => Hex(0x4B56D2),
            "NightHuntMode" => Hex(0x9AA6C8),
            "CopsAndRobbersMode" => Hex(0x2F7BEA),
            "TrafficHuntMode" => Hex(0x4F6D8A),
            "SpleefMode" => Hex(0x9ADCFF),
            "TronMode" => Hex(0x00E5FF),
            "PaintMode" => Hex(0x00A896),
            "FootballMode" => Hex(0x3DBE5A),
            "RedLightMode" => Hex(0xA4DE3A),
            "MineRaceMode" => Hex(0xB9A44C),
            "LabyrinthMode" => Hex(0xC9A27E),
            "NumberFloorMode" => Hex(0xFFB4A2),
            "DynoMode" => Hex(0xC3CBD3),
            "CaptureTheFlagMode" => Hex(0xF6F1E3),
            "ParkingMode" => Hex(0x1E9BD7),
            "ValetMode" => Hex(0x2B3A67),
            "CurlingMode" => Hex(0xC8102E),
            "BowlingMode" => Hex(0xE0218A),
            "LavaMode" => Hex(0xFF5A00),
            _ => Hex(0xFFC72C),
        };

        static Color Hex(int rgb) => new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Icons.Clear();
    }
}
