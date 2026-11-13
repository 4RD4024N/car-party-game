using System;
using CarParty.Modes;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// The combat race's own HUD piece (task M-02; UI_HUD_PLAN 7, row 6): while an EMP has shuffled the local car's
    /// controls, a plate under the middle's warning with the four directions - the one pushed (white, above) and where
    /// it drives the car now (yellow, below). Arrows only: the same on a keyboard's W A S D and a pad's stick, in any
    /// language. Everything else the mode shows comes through the shared zones (its HUD data).
    /// From the local player's own shuffle (<see cref="NetworkPlayer.KeyMapText"/>); nothing for any other mode.
    /// </summary>
    public sealed class CombatRaceHud
    {
        // Up, left, down, right: W A S D in order, and NetworkPlayer.KeyWays in order (forward, left, back, right).
        static readonly float[] Turn = { 0f, -90f, 180f, 90f };

        readonly HudArrowShape[] pushed = new HudArrowShape[4];
        readonly HudArrowShape[] drives = new HudArrowShape[4];
        readonly int[] shown = { -1, -1, -1, -1 };
        readonly int[] map = new int[4];

        /// <summary>The key map's plate: goes in the middle, under the warning.</summary>
        public VisualElement Plate { get; }

        public CombatRaceHud()
        {
            Plate = Make(new VisualElement(), "emp-plate");
            for (int i = 0; i < 4; i++)
            {
                var cell = Make(new VisualElement(), "emp-cell");
                pushed[i] = Make(new HudArrowShape(), "emp-arrow", "emp-arrow--pushed");
                pushed[i].style.rotate = new Rotate(new Angle(Turn[i], AngleUnit.Degree));
                drives[i] = Make(new HudArrowShape(), "emp-arrow", "emp-arrow--drives");
                cell.Add(pushed[i]);
                cell.Add(Make(new VisualElement(), "emp-link"));
                cell.Add(drives[i]);
                Plate.Add(cell);
            }
            Show(Plate, false);
        }

        /// <param name="mode">The mode being played (null outside a round).</param>
        public void Refresh(GameMode mode, NetworkPlayer local)
        {
            bool on = mode is CombatRaceMode && local && local.IsInWorld && local.ScrambledFor > 0f && Read(local.KeyMapText);
            Show(Plate, on);
            if (!on) return;
            for (int i = 0; i < 4; i++)
            {
                if (shown[i] == map[i]) continue;
                shown[i] = map[i];
                drives[i].style.rotate = new Rotate(new Angle(Turn[map[i]], AngleUnit.Degree));
                // A key that still does what it always did is not worth a look: dimmed.
                drives[i].parent.EnableInClassList("emp-cell--same", map[i] == i);
            }
        }

        // "W: SOL   A: İLERİ   S: SAĞ   D: GERİ": which way each of W, A, S, D drives (the words are NetworkPlayer.KeyWays,
        // constants of the code, not of a language: only their place in that list is used).
        bool Read(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            var parts = text.Split(new[] { "   " }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 4) return false;
            for (int i = 0; i < 4; i++)
            {
                int colon = parts[i].IndexOf(':');
                if (colon < 0) return false;
                int way = Array.IndexOf(NetworkPlayer.KeyWays, parts[i].Substring(colon + 1).Trim());
                if (way < 0) return false;
                map[i] = way;
            }
            return true;
        }
    }
}
