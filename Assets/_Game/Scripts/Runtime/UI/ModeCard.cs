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
        public enum Icon { Flag, Bomb, Ring, Crown, Ball, Siren, Swirl, Light, Drop, Grid, Moon, Bolt, Gauge, Target, Burst, Warning, Star }

        readonly VisualElement badge;
        readonly Label title, rule, twist, footer, ribbon, chip;
        Icon icon;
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
            badge.generateVisualContent += Draw;
            Add(badge);
            // A mini game this player has not played yet: a ribbon across the card's corner.
            ribbon = new Label("YENİ OYUN") { pickingMode = PickingMode.Ignore };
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
                    ? $"MUTATÖR: {GameManager.MutatorTitle(gm.Mutator)}\n<size=22>{TwistSource(gm)}{GameManager.MutatorHint(gm.Mutator)}</size>" : string.Empty;
                twist.style.display = twisted ? DisplayStyle.Flex : DisplayStyle.None;
                twistLanded = !twisted;
                var close = gm.IsFinalRound ? null : gm.Players.Where(p => p).OrderByDescending(p => p.Score)
                    .FirstOrDefault(p => p.Score > 0 && gm.PointsToWin - p.Score <= 3 && p.Score < gm.PointsToWin);
                chip.text = gm.IsFinalRound ? Loc.T("round.final") : close ? Loc.T("hud.match.point", ("player", close.DisplayName)) : string.Empty;
                chip.EnableInClassList("round-card-chip--final", gm.IsFinalRound);
                chip.style.display = string.IsNullOrEmpty(chip.text) ? DisplayStyle.None : DisplayStyle.Flex;
                footer.text = gm.IsFinalRound ? $"FİNAL   ·   Sadece berabere kalanlar oynuyor, kazanan şampiyon"
                    : $"TUR {Mathf.Max(1, gm.RoundNumber)}   ·   {gm.PointsToWin} puan alan şampiyon";
                style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = accent;
                badge.MarkDirtyRepaint();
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
            // The badge turns a little while it pops in.
            badge.style.rotate = new Rotate(Angle.Degrees(Mathf.Lerp(-25f, 0f, pop)));

            // The twist slams onto the card a moment after it is in: from big and tilted down onto it, with a hit; then
            // it throbs so it cannot be missed.
            float slam = Mathf.Clamp01((age - TwistDelay) / 0.22f);
            float twistScale = age < TwistDelay ? 0f : Mathf.Lerp(1.8f, 1f, slam * slam) + 0.04f * Mathf.Sin((age - TwistDelay) * 9f) * slam;
            twist.style.scale = new Scale(new Vector3(twistScale, twistScale, 1f));
            twist.style.rotate = new Rotate(Angle.Degrees(Mathf.Lerp(-8f, -1.5f, slam)));
            twist.style.opacity = age < TwistDelay ? 0f : Mathf.Clamp01(slam * 2f);
            if (!twistLanded && age >= TwistDelay + 0.18f)
            {
                twistLanded = true;
                SoundBank.Play2D(SoundBank.Clank, 0.9f);
                SoundBank.Play2D(SoundBank.UiBoostReady, 0.7f);
            }
        }

        /// <summary>Seconds into the card before the round's twist slams onto it.</summary>
        const float TwistDelay = 0.55f;

        // Who put this twist on the round, before its rule (a name is typed by a player: no tags in it).
        static string TwistSource(GameManager gm) =>
            string.IsNullOrEmpty(gm.TwistBy) ? string.Empty : $"{gm.TwistBy.Replace("<", string.Empty)} seçti   ·   ";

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

        /// <summary>The mode's icon and colour (by its kind; anything new gets a star).</summary>
        public static (Icon icon, Color color) LookOf(GameMode mode) => mode.GetType().Name switch
        {
            "RaceMode" => (Icon.Flag, new Color(1f, 0.82f, 0.25f)),
            "StuntRaceMode" => (Icon.Flag, new Color(0.25f, 0.9f, 1f)),
            "CombatRaceMode" => (Icon.Target, new Color(1f, 0.35f, 0.3f)),
            "BombMode" => (Icon.Bomb, new Color(1f, 0.55f, 0.15f)),
            "MineRaceMode" => (Icon.Warning, new Color(1f, 0.78f, 0.1f)),
            "SumoMode" => (Icon.Ring, new Color(1f, 0.35f, 0.35f)),
            "KingOfTheHillMode" or "KingCarMode" => (Icon.Crown, new Color(1f, 0.8f, 0.2f)),
            "FootballMode" => (Icon.Ball, new Color(0.35f, 0.9f, 0.4f)),
            "CopsAndRobbersMode" or "TrafficHuntMode" => (Icon.Siren, new Color(0.35f, 0.6f, 1f)),
            "DriftMode" => (Icon.Swirl, new Color(0.8f, 0.45f, 1f)),
            "RedLightMode" => (Icon.Light, new Color(0.35f, 1f, 0.5f)),
            "PaintMode" => (Icon.Drop, new Color(1f, 0.4f, 0.75f)),
            "SpleefMode" or "NumberFloorMode" or "LabyrinthMode" => (Icon.Grid, new Color(0.3f, 0.85f, 1f)),
            "NightHuntMode" => (Icon.Moon, new Color(0.55f, 0.6f, 1f)),
            "TronMode" => (Icon.Bolt, new Color(0.3f, 0.95f, 1f)),
            "DynoMode" => (Icon.Gauge, new Color(1f, 0.6f, 0.2f)),
            "DerbyMode" => (Icon.Burst, new Color(1f, 0.45f, 0.2f)),
            "CaptureTheFlagMode" => (Icon.Flag, new Color(0.45f, 0.65f, 1f)),
            "ParkingMode" => (Icon.Target, new Color(0.35f, 1f, 0.55f)),
            _ => (Icon.Star, new Color(1f, 0.85f, 0.3f)),
        };

        // ================= The icon, drawn =================

        void Draw(MeshGenerationContext context)
        {
            var p = context.painter2D;
            Rect r = badge.contentRect;
            float s = Mathf.Min(r.width, r.height);
            if (s <= 1f) return;
            Vector2 c = r.center;
            float R = s * 0.5f;

            // The badge: a ring of the mode's colour round a dark disc.
            p.fillColor = new Color(0.08f, 0.08f, 0.13f, 0.95f);
            Circle(p, c, R - 2f);
            p.Fill();
            p.strokeColor = accent;
            p.lineWidth = s * 0.06f;
            Circle(p, c, R - s * 0.05f);
            p.Stroke();

            float u = s * 0.28f; // the symbol's half size
            p.fillColor = accent;
            p.strokeColor = accent;
            p.lineWidth = s * 0.06f;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            switch (icon)
            {
                case Icon.Flag:
                    Line(p, c + new Vector2(-u * 0.9f, u), c + new Vector2(-u * 0.9f, -u));
                    for (int row = 0; row < 3; row++)
                        for (int col = 0; col < 4; col++)
                        {
                            if ((row + col) % 2 == 1) continue;
                            float w = u * 1.6f / 4f, h = u * 1.1f / 3f;
                            Rect(p, c + new Vector2(-u * 0.8f + col * w, -u + row * h), w, h);
                            p.Fill();
                        }
                    p.lineWidth = s * 0.025f;
                    Rect(p, c + new Vector2(-u * 0.8f, -u), u * 1.6f, u * 1.1f);
                    p.Stroke();
                    break;
                case Icon.Bomb:
                    Circle(p, c + new Vector2(-u * 0.1f, u * 0.2f), u * 0.75f);
                    p.Fill();
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(u * 0.35f, -u * 0.35f));
                    p.BezierCurveTo(c + new Vector2(u * 0.6f, -u * 0.8f), c + new Vector2(u * 0.9f, -u * 0.5f), c + new Vector2(u * 0.95f, -u * 0.95f));
                    p.Stroke();
                    Star(p, c + new Vector2(u * 0.95f, -u * 0.95f), u * 0.3f, u * 0.12f, 8);
                    p.fillColor = Color.white;
                    p.Fill();
                    break;
                case Icon.Ring:
                    p.lineWidth = s * 0.08f;
                    Circle(p, c, u * 0.9f);
                    p.Stroke();
                    Circle(p, c, u * 0.2f);
                    p.Fill();
                    break;
                case Icon.Crown:
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-u, u * 0.6f));
                    p.LineTo(c + new Vector2(-u, -u * 0.5f));
                    p.LineTo(c + new Vector2(-u * 0.45f, u * 0.05f));
                    p.LineTo(c + new Vector2(0f, -u * 0.85f));
                    p.LineTo(c + new Vector2(u * 0.45f, u * 0.05f));
                    p.LineTo(c + new Vector2(u, -u * 0.5f));
                    p.LineTo(c + new Vector2(u, u * 0.6f));
                    p.ClosePath();
                    p.Fill();
                    break;
                case Icon.Ball:
                    p.fillColor = Color.white;
                    Circle(p, c, u * 0.9f);
                    p.Fill();
                    p.fillColor = new Color(0.1f, 0.1f, 0.12f);
                    Polygon(p, c, u * 0.32f, 5, -90f);
                    p.Fill();
                    break;
                case Icon.Siren:
                    p.BeginPath();
                    p.Arc(c + new Vector2(0f, u * 0.3f), u * 0.6f, Angle.Degrees(180f), Angle.Degrees(360f));
                    p.ClosePath();
                    p.Fill();
                    Rect(p, c + new Vector2(-u * 0.8f, u * 0.3f), u * 1.6f, u * 0.3f);
                    p.Fill();
                    for (int k = -1; k <= 1; k++)
                    {
                        Vector2 d = Quaternion.Euler(0f, 0f, k * 40f) * Vector2.down;
                        Line(p, c + new Vector2(0f, u * 0.2f) + d * u * 0.85f, c + new Vector2(0f, u * 0.2f) + d * u * 1.15f);
                    }
                    break;
                case Icon.Swirl:
                    p.BeginPath();
                    for (int k = 0; k <= 40; k++)
                    {
                        float a = k / 40f * Mathf.PI * 3.2f;
                        float rad = u * (0.15f + 0.85f * k / 40f);
                        var pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad;
                        if (k == 0) p.MoveTo(pt);
                        else p.LineTo(pt);
                    }
                    p.Stroke();
                    break;
                case Icon.Light:
                    p.fillColor = new Color(0.15f, 0.15f, 0.18f);
                    Rect(p, c + new Vector2(-u * 0.45f, -u), u * 0.9f, u * 2f);
                    p.Fill();
                    Color[] lamps = { new(1f, 0.25f, 0.2f), new(1f, 0.8f, 0.2f), new(0.3f, 1f, 0.45f) };
                    for (int k = 0; k < 3; k++)
                    {
                        p.fillColor = lamps[k];
                        Circle(p, c + new Vector2(0f, -u * 0.62f + k * u * 0.62f), u * 0.24f);
                        p.Fill();
                    }
                    break;
                case Icon.Drop:
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(0f, -u));
                    p.BezierCurveTo(c + new Vector2(u * 0.9f, u * 0.1f), c + new Vector2(u * 0.7f, u), c);
                    p.BezierCurveTo(c + new Vector2(-u * 0.7f, u), c + new Vector2(-u * 0.9f, u * 0.1f), c + new Vector2(0f, -u));
                    p.Fill();
                    Circle(p, c + new Vector2(0f, u * 0.25f), u * 0.62f);
                    p.Fill();
                    break;
                case Icon.Grid:
                    for (int row = 0; row < 3; row++)
                        for (int col = 0; col < 3; col++)
                        {
                            float w = u * 0.56f;
                            if ((row * 3 + col) % 4 == 1) continue; // a missing cell
                            Rect(p, c + new Vector2(-u + col * w * 1.2f, -u + row * w * 1.2f), w, w);
                            p.Fill();
                        }
                    break;
                case Icon.Moon:
                    Circle(p, c, u * 0.85f);
                    p.Fill();
                    p.fillColor = new Color(0.08f, 0.08f, 0.13f);
                    Circle(p, c + new Vector2(u * 0.4f, -u * 0.25f), u * 0.75f);
                    p.Fill();
                    break;
                case Icon.Bolt:
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(u * 0.25f, -u));
                    p.LineTo(c + new Vector2(-u * 0.55f, u * 0.15f));
                    p.LineTo(c + new Vector2(-u * 0.05f, u * 0.15f));
                    p.LineTo(c + new Vector2(-u * 0.3f, u));
                    p.LineTo(c + new Vector2(u * 0.55f, -u * 0.2f));
                    p.LineTo(c + new Vector2(u * 0.05f, -u * 0.2f));
                    p.ClosePath();
                    p.Fill();
                    break;
                case Icon.Gauge:
                    p.BeginPath();
                    p.Arc(c + new Vector2(0f, u * 0.3f), u * 0.95f, Angle.Degrees(160f), Angle.Degrees(380f));
                    p.Stroke();
                    Line(p, c + new Vector2(0f, u * 0.3f), c + new Vector2(0f, u * 0.3f) + (Vector2)(Quaternion.Euler(0f, 0f, 35f) * Vector2.down) * u * 0.85f);
                    Circle(p, c + new Vector2(0f, u * 0.3f), u * 0.15f);
                    p.Fill();
                    break;
                case Icon.Target:
                    Circle(p, c, u * 0.9f);
                    p.Stroke();
                    Circle(p, c, u * 0.45f);
                    p.Stroke();
                    Circle(p, c, u * 0.12f);
                    p.Fill();
                    Line(p, c + new Vector2(-u * 1.1f, 0f), c + new Vector2(-u * 0.55f, 0f));
                    Line(p, c + new Vector2(u * 0.55f, 0f), c + new Vector2(u * 1.1f, 0f));
                    Line(p, c + new Vector2(0f, -u * 1.1f), c + new Vector2(0f, -u * 0.55f));
                    Line(p, c + new Vector2(0f, u * 0.55f), c + new Vector2(0f, u * 1.1f));
                    break;
                case Icon.Burst:
                    Star(p, c, u, u * 0.45f, 10);
                    p.Fill();
                    break;
                case Icon.Warning:
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(0f, -u));
                    p.LineTo(c + new Vector2(u, u * 0.8f));
                    p.LineTo(c + new Vector2(-u, u * 0.8f));
                    p.ClosePath();
                    p.Fill();
                    p.strokeColor = new Color(0.08f, 0.08f, 0.13f);
                    Line(p, c + new Vector2(0f, -u * 0.35f), c + new Vector2(0f, u * 0.25f));
                    p.fillColor = new Color(0.08f, 0.08f, 0.13f);
                    Circle(p, c + new Vector2(0f, u * 0.55f), u * 0.08f);
                    p.Fill();
                    break;
                default:
                    Star(p, c, u, u * 0.42f, 5);
                    p.Fill();
                    break;
            }
        }

        static void Circle(Painter2D p, Vector2 c, float r)
        {
            p.BeginPath();
            p.Arc(c, r, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
        }

        static void Rect(Painter2D p, Vector2 topLeft, float w, float h)
        {
            p.BeginPath();
            p.MoveTo(topLeft);
            p.LineTo(topLeft + new Vector2(w, 0f));
            p.LineTo(topLeft + new Vector2(w, h));
            p.LineTo(topLeft + new Vector2(0f, h));
            p.ClosePath();
        }

        static void Line(Painter2D p, Vector2 a, Vector2 b)
        {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        static void Polygon(Painter2D p, Vector2 c, float r, int sides, float startDegrees)
        {
            p.BeginPath();
            for (int k = 0; k < sides; k++)
            {
                float a = (startDegrees + k * 360f / sides) * Mathf.Deg2Rad;
                var pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (k == 0) p.MoveTo(pt);
                else p.LineTo(pt);
            }
            p.ClosePath();
        }

        static void Star(Painter2D p, Vector2 c, float outer, float inner, int points)
        {
            p.BeginPath();
            for (int k = 0; k < points * 2; k++)
            {
                float a = (-90f + k * 180f / points) * Mathf.Deg2Rad;
                var pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (k % 2 == 0 ? outer : inner);
                if (k == 0) p.MoveTo(pt);
                else p.LineTo(pt);
            }
            p.ClosePath();
        }
    }
}
