using System.Collections.Generic;
using CarParty.Localization;
using CarParty.Modes;
using CarParty.Modes.Hud;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>HUD pieces of the points modes: the paint war's stacked floor bar and the drift king's combo plate.</summary>
    public sealed class PointsHud
    {
        const int MaxShares = 8;

        readonly List<(Color color, float share)> shares = new();
        readonly VisualElement[] segments = new VisualElement[MaxShares];
        readonly Label comboPoints, comboChain, comboNote, zoneChip, tandemChip;
        readonly HudRing bankRing;
        readonly VisualElement flick, flickFill;

        public VisualElement Strip { get; }

        public VisualElement Combo { get; }

        /// <summary>The line under the combo shows while it is new.</summary>
        public bool Plain;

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
            // fills while one side is held; full: swing the other way and the multiplier goes up
            flick = Make(new VisualElement(), "drift-flick");
            flickFill = Make(new VisualElement(), "drift-flick-fill");
            flickFill.Add(Make(new VisualElement(), "drift-flick-knob"));
            flick.Add(flickFill);
            Combo.Add(row);
            Combo.Add(flick);
            Combo.Add(chips);
            Combo.Add(comboNote);
            Show(Combo, false);
        }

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
                SmoothBar.Width(segments[i], shares[i].share);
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
                float shake = Mathf.Sin(c.SinceLost * 60f) * 10f * (1f - c.SinceLost / DriftMode.ComboAfter);
                Combo.style.translate = new Translate(shake, 0f);
            }
            else Combo.style.translate = new Translate(0f, 0f);

            int shown = banked ? c.LastBanked : c.Combo;
            Set(comboPoints, (banked ? "+" : string.Empty) + Loc.Number(shown));
            Set(comboChain, "x" + c.Chain);
            Show(comboChain, !banked && !lost);
            SmoothBar.Fill(bankRing, banked ? 1f : lost ? 0f : c.Bank);
            bool climbing = !banked && !lost && c.Chain < DriftRun.MaxChain;
            bool ready = climbing && c.FlickReady >= 1f;
            Show(flick, climbing);
            if (climbing) SmoothBar.Width(flickFill, c.FlickReady);
            Combo.EnableInClassList("drift-combo--ready", ready);
            Show(zoneChip, c.Zone && !banked && !lost);
            Show(tandemChip, c.Tandem && !banked && !lost);
            string note = banked ? "hud.drift.banked.sub"
                : lost ? (c.LostBySpin ? "hud.drift.lost.spin" : "hud.drift.lost.crash")
                : ready ? (c.Side > 0 ? "hud.drift.flick.right" : "hud.drift.flick.left")
                : climbing ? "hud.drift.hold" : null;
            if (Plain && note != null && !HudTeach.Words(note)) note = null;
            Set(comboNote, note == null ? string.Empty : Loc.T(note, ("a", c.Chain + 1)));
            Show(comboNote, note != null);
        }
    }
}
