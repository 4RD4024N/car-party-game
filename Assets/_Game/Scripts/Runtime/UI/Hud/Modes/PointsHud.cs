using System.Collections.Generic;
using CarParty.Localization;
using CarParty.Modes;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// The points package's own HUD pieces (task M-08; UI_HUD_PLAN 7, rows 20 and 22). Everything else these modes show
    /// comes through the shared zones (their HUD data).
    /// <list type="bullet">
    /// <item><see cref="Strip"/>: the paint war's floor as one stacked bar under the header - each paint's share in its
    /// colour, biggest first, the bare floor left dark (<see cref="PaintMode.HudShares"/>).</item>
    /// <item><see cref="Combo"/>: the drift king's combo plate, bottom centre over the slots where the eye is - the
    /// combo's points big, its multiplier (x1 .. x5), a ring filling as the car straightens toward banking it, the 2X
    /// zone and tandem chips; green for a moment when banked, red and shaking when lost
    /// (<see cref="DriftMode.HudCombo"/>). The running total stays on the plate top left.</item>
    /// </list>
    /// </summary>
    public sealed class PointsHud
    {
        const int MaxShares = 8;

        readonly List<(Color color, float share)> shares = new();
        readonly VisualElement[] segments = new VisualElement[MaxShares];
        readonly Label comboPoints, comboChain, comboNote, zoneChip, tandemChip;
        readonly HudRing bankRing;

        /// <summary>The paint strip: goes under the header (zone B).</summary>
        public VisualElement Strip { get; }

        /// <summary>The combo plate: goes bottom centre, over the slots.</summary>
        public VisualElement Combo { get; }

        public PointsHud()
        {
            Strip = Make(new VisualElement(), "paint-strip");
            for (int i = 0; i < MaxShares; i++)
            {
                segments[i] = Make(new VisualElement(), "paint-strip-part");
                Strip.Add(segments[i]);
            }
            Show(Strip, false);

            Combo = Make(new VisualElement(), "drift-combo");
            var row = Make(new VisualElement(), "drift-combo-row");
            var ringBox = Make(new VisualElement(), "drift-combo-ringbox");
            bankRing = new HudRing();
            bankRing.AddToClassList("drift-combo-ring");
            comboChain = NewLabel("hud-text", "drift-combo-chain");
            ringBox.Add(bankRing);
            ringBox.Add(comboChain);
            comboPoints = NewLabel("hud-text", "drift-combo-points");
            row.Add(ringBox);
            row.Add(comboPoints);
            var chips = Make(new VisualElement(), "drift-combo-chips");
            zoneChip = Loc.Bind(NewLabel("hud-text", "hud-chip", "hud-chip--mutator", "drift-chip"), "hud.drift.zone");
            tandemChip = Loc.Bind(NewLabel("hud-text", "hud-chip", "hud-chip--event", "drift-chip"), "hud.drift.tandem");
            chips.Add(zoneChip);
            chips.Add(tandemChip);
            comboNote = NewLabel("hud-text", "drift-combo-note");
            Combo.Add(row);
            Combo.Add(chips);
            Combo.Add(comboNote);
            Show(Combo, false);
        }

        /// <param name="mode">The mode being played (null outside a round).</param>
        public void Refresh(GameMode mode)
        {
            RefreshStrip(mode as PaintMode);
            RefreshCombo(mode as DriftMode);
        }

        void RefreshStrip(PaintMode paint)
        {
            if (!paint)
            {
                Show(Strip, false);
                return;
            }
            paint.HudShares(shares);
            Show(Strip, true);
            for (int i = 0; i < MaxShares; i++)
            {
                bool used = i < shares.Count;
                Show(segments[i], used);
                if (!used) continue;
                segments[i].style.width = Length.Percent(Mathf.Clamp01(shares[i].share) * 100f);
                segments[i].style.backgroundColor = shares[i].color;
            }
        }

        void RefreshCombo(DriftMode drift)
        {
            if (!drift || !drift.HudCombo(out var c))
            {
                Show(Combo, false);
                return;
            }
            Show(Combo, true);
            bool banked = c.Combo <= 0 && c.SinceBanked < DriftMode.ComboAfter && c.SinceBanked <= c.SinceLost;
            bool lost = c.Combo <= 0 && !banked && c.SinceLost < DriftMode.ComboAfter;
            Combo.EnableInClassList("drift-combo--banked", banked);
            Combo.EnableInClassList("drift-combo--lost", lost);
            if (lost)
            {
                // A shake as it goes: left and right, dying down.
                float shake = Mathf.Sin(c.SinceLost * 60f) * 10f * (1f - c.SinceLost / DriftMode.ComboAfter);
                Combo.style.translate = new Translate(shake, 0f);
            }
            else Combo.style.translate = new Translate(0f, 0f);

            int shown = banked ? c.LastBanked : c.Combo;
            Set(comboPoints, (banked ? "+" : string.Empty) + Loc.Number(shown));
            Set(comboChain, "x" + c.Chain);
            Show(comboChain, !banked && !lost);
            bankRing.Value = banked ? 1f : lost ? 0f : c.Bank;
            Show(zoneChip, c.Zone && !banked && !lost);
            Show(tandemChip, c.Tandem && !banked && !lost);
            string note = banked ? "hud.drift.banked.sub"
                : lost ? (c.LostBySpin ? "hud.drift.lost.spin" : "hud.drift.lost.crash")
                : c.Chain < DriftRun.MaxChain ? "hud.drift.flick" : null;
            Set(comboNote, note == null ? string.Empty : Loc.T(note, ("a", c.Chain + 1)));
            Show(comboNote, note != null);
        }
    }
}
