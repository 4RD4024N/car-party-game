using System.Linq;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Modes;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// The card that comes up before every round, the cars already on the grid: the mode's icon in its colour, its name,
    /// its rule in one line, which round of the match it is and how many points win. Pops in, holds, slides away when
    /// the 3-2-1 begins (<see cref="GameManager.IntroSeconds"/>).
    /// </summary>
    public sealed class ModeCard : VisualElement
    {
        readonly VisualElement badge;
        readonly Label title, rule, twist, footer, ribbon, chip;
        Texture2D icon;
        Color accent = Color.white;
        int shownRound = -1;
        // This card's twist has slammed in (with its sound) already.
        bool twistLanded;
        GameMode shownMode;

        public ModeCard()
        {
            AddToClassList("round-card");
            pickingMode = PickingMode.Ignore;
            badge = new VisualElement { pickingMode = PickingMode.Ignore };
            badge.AddToClassList("round-card-badge");
            Add(badge);
            // A mini game this player has not played yet: a ribbon across the card's corner.
            ribbon = Loc.Bind(new Label { pickingMode = PickingMode.Ignore }, "ui.card.new");
            ribbon.AddToClassList("round-card-ribbon");
            Add(ribbon);
            // The final, or someone at match point (UI_HUD_PLAN 8.2): a chip over the name.
            chip = new Label { pickingMode = PickingMode.Ignore };
            chip.AddToClassList("round-card-chip");
            Add(chip);
            title = new Label { pickingMode = PickingMode.Ignore };
            title.AddToClassList("round-card-title");
            Add(title);
            rule = new Label { pickingMode = PickingMode.Ignore };
            rule.AddToClassList("round-card-rule");
            Add(rule);
            // This round's twist and what it does (only when there is one).
            twist = new Label { pickingMode = PickingMode.Ignore };
            twist.AddToClassList("round-card-twist");
            Add(twist);
            footer = new Label { pickingMode = PickingMode.Ignore };
            footer.AddToClassList("round-card-footer");
            Add(footer);
            style.display = DisplayStyle.None;
        }

        /// <summary>Every frame: up during the card's part of the countdown, its pop in and slide out timed on it.</summary>
        public void Refresh(GameManager gm, bool inMatch)
        {
            bool up = inMatch && gm && gm.State == GameState.Countdown && gm.Mode
                      && gm.StateTimeRemaining > gm.CountdownSeconds - 0.05f;
            style.display = up ? DisplayStyle.Flex : DisplayStyle.None;
            if (!up)
            {
                // Down: the next time it is up is a new round's card (a new match's round 1 of the same mode too).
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
                title.style.color = accent;
                rule.text = FirstSentence(gm.Mode.Instructions);
                // This round's twist under the rule, then the round and the target (or the final).
                bool twisted = gm.Mutator != RoundMutator.None;
                twist.text = twisted
                    ? Loc.T("ui.twist.chip", ("a", GameManager.MutatorTitle(gm.Mutator))) + $"\n<size=22>{TwistSource(gm)}{GameManager.MutatorHint(gm.Mutator)}</size>" : string.Empty;
                twist.style.display = twisted ? DisplayStyle.Flex : DisplayStyle.None;
                twistLanded = !twisted;
                var close = gm.IsFinalRound ? null : gm.Players.Where(p => p).OrderByDescending(p => p.Score)
                    .FirstOrDefault(p => p.Score > 0 && gm.PointsToWin - p.Score <= 3 && p.Score < gm.PointsToWin);
                chip.text = gm.IsFinalRound ? Loc.T("round.final") : close ? Loc.T("hud.match.point", ("player", close.DisplayName)) : string.Empty;
                chip.EnableInClassList("round-card-chip--final", gm.IsFinalRound);
                chip.style.display = string.IsNullOrEmpty(chip.text) ? DisplayStyle.None : DisplayStyle.Flex;
                footer.text = gm.IsFinalRound ? Loc.T("ui.card.final")
                    : Loc.T("ui.card.round", ("a", Mathf.Max(1, gm.RoundNumber)), ("b", gm.PointsToWin));
                style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = accent;
                badge.style.backgroundImage = icon ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.None);
                SoundBank.Play2D(SoundBank.CardIn, 0.8f);
            }

            // In: a pop with a little overshoot. Out: up and away in the last third of a second.
            float total = Mathf.Max(0.5f, gm.IntroSeconds);
            float left = gm.StateTimeRemaining - gm.CountdownSeconds;
            float age = total - left;
            float pop = EaseOutBack(Mathf.Clamp01(age / 0.4f));
            float leave = Mathf.Clamp01(1f - left / 0.35f);
            float scale = Mathf.Lerp(0.6f, 1f, pop) * Mathf.Lerp(1f, 0.85f, leave);
            style.scale = new Scale(new Vector3(scale, scale, 1f));
            style.opacity = Mathf.Clamp01(age / 0.15f) * (1f - leave);
            style.translate = new Translate(Length.Percent(-50), Length.Percent(-50 - leave * 30f));
            // The logo lands a beat after the card (one thing moving at a time), straight, no spin.
            float badgeIn = Mathf.Clamp01((age - 0.12f) / 0.2f);
            float badgeScale = Mathf.Lerp(0.85f, 1f, 1f - (1f - badgeIn) * (1f - badgeIn));
            badge.style.scale = new Scale(new Vector3(badgeScale, badgeScale, 1f));
            badge.style.opacity = badgeIn;

            // The twist slams onto the card a moment after it is in: from big and tilted down onto it, with a hit; then
            // it holds still (the slam and its sound are what make it seen).
            float slam = Mathf.Clamp01((age - TwistDelay) / 0.22f);
            float twistScale = age < TwistDelay ? 0f : Mathf.Lerp(1.8f, 1f, slam * slam);
            twist.style.scale = new Scale(new Vector3(twistScale, twistScale, 1f));
            twist.style.rotate = new Rotate(Angle.Degrees(Mathf.Lerp(-8f, -1.5f, slam)));
            twist.style.opacity = age < TwistDelay ? 0f : Mathf.Clamp01(slam * 2f);
            if (!twistLanded && age >= TwistDelay + 0.18f)
            {
                twistLanded = true;
                SoundBank.Play2D(SoundBank.Stamp, 0.9f);
                SoundBank.Play2D(SoundBank.UiBoostReady, 0.45f);
            }
        }

        /// <summary>Seconds into the card before the round's twist slams onto it.</summary>
        const float TwistDelay = 0.55f;

        // Who put this twist on the round, before its rule (a name is typed by a player: no tags in it).
        static string TwistSource(GameManager gm) =>
            string.IsNullOrEmpty(gm.TwistBy) ? string.Empty : Loc.T("ui.card.twistby", ("player", gm.TwistBy.Replace("<", string.Empty))) + " ";

        static float EaseOutBack(float t)
        {
            const float c = 1.7f;
            float u = t - 1f;
            return 1f + (c + 1f) * u * u * u + c * u * u;
        }

        // The rule in one line: the instructions up to their first full stop or exclamation mark.
        static string FirstSentence(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            int end = text.IndexOfAny(new[] { '!', '.' });
            return end > 0 ? text.Substring(0, end + 1) : text;
        }

        /// <summary>
        /// The mode's logo (Resources/ModeIcons/{its class}, ArtSource/UI/mode_icons.py, the same picture as the room's list
        /// and the vote) and its colour. Every mode its own colour, none a near twin of another (keep mode_icons.py's
        /// ACCENTS in step); anything new gets the game's yellow and no logo.
        /// </summary>
        public static (Texture2D icon, Color color) LookOf(GameMode mode)
        {
            string name = mode.GetType().Name;
            if (!Icons.TryGetValue(name, out var icon)) Icons[name] = icon = Resources.Load<Texture2D>($"ModeIcons/{name}");
            return (icon, ColorOf(name));
        }

        static readonly System.Collections.Generic.Dictionary<string, Texture2D> Icons = new();

        static Color ColorOf(string mode) => mode switch
        {
            "RaceMode" => Hex(0xFFC72C),            // the game's yellow
            "StuntRaceMode" => Hex(0xFF8A1F),       // orange
            "CombatRaceMode" => Hex(0xE63B2E),      // red
            "DerbyMode" => Hex(0xA65A2E),           // rust
            "SumoMode" => Hex(0xD94F70),            // rose
            "KingCarMode" => Hex(0xB5179E),         // magenta
            "DriftMode" => Hex(0xFF7BC5),           // pink
            "BombMode" => Hex(0x8E5BD9),            // violet
            "KingOfTheHillMode" => Hex(0x4B56D2),   // indigo
            "NightHuntMode" => Hex(0x9AA6C8),       // moonlight
            "CopsAndRobbersMode" => Hex(0x2F7BEA),  // police blue
            "TrafficHuntMode" => Hex(0x4F6D8A),     // slate
            "SpleefMode" => Hex(0x9ADCFF),          // ice
            "TronMode" => Hex(0x00E5FF),            // electric cyan
            "PaintMode" => Hex(0x00A896),           // teal
            "FootballMode" => Hex(0x3DBE5A),        // pitch green
            "RedLightMode" => Hex(0xA4DE3A),        // lime
            "MineRaceMode" => Hex(0xB9A44C),        // brass
            "LabyrinthMode" => Hex(0xC9A27E),       // tan
            "NumberFloorMode" => Hex(0xFFB4A2),     // salmon
            "DynoMode" => Hex(0xC3CBD3),            // steel
            "CaptureTheFlagMode" => Hex(0xF6F1E3),  // bone white
            "ParkingMode" => Hex(0x1E9BD7),         // sign blue
            _ => Hex(0xFFC72C),
        };

        static Color Hex(int rgb) => new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Icons.Clear();
    }
}
