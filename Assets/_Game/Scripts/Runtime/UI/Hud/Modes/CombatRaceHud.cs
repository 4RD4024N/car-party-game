using System;
using CarParty.Modes;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>Plate showing which way W A S D drive the car while an EMP has shuffled the controls.</summary>
    public sealed class CombatRaceHud
    {
        // up, left, down, right: W A S D, same order as NetworkPlayer.KeyWays
        static readonly float[] Turn = { 0f, -90f, 180f, 90f };

        readonly HudArrowShape[] pushed = new HudArrowShape[4];
        readonly HudArrowShape[] drives = new HudArrowShape[4];
        readonly int[] shown = { -1, -1, -1, -1 };
        readonly int[] map = new int[4];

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
                drives[i].parent.EnableInClassList("emp-cell--same", map[i] == i);
            }
        }

        // only the place in NetworkPlayer.KeyWays is used, its words are code constants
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
