using CarParty.Modes.Hud;
using UnityEngine;

namespace CarParty.Modes
{
    public partial class SpleefMode
    {
        /// <summary>A map whose own rule is heat from the north: every 15 s a row or a column glows and goes (Dev Mutfak's oven, Dökümhane's furnace). Drawn by <see cref="SpleefKitchenRig"/></summary>
        abstract class HeatLineMap : Map
        {
            // oven heat: playing seconds to the first line and between lines, warning on its cells, the label the host puts on them
            protected const float HeatFirst = 15f, HeatEvery = 15f, HeatWarning = 3f;
            protected const int HeatLabel = 5;
            const int HeatMinimumLine = 3;
            const int HeatMinimumFloor = 12;
            // the three lines through the middle are left alone until this many playing seconds
            const float HeatMiddleAfter = 60f;
            // where a line falls on the standing floor: rows counted from the oven, columns from the west
            static readonly float[] RowShares = { 0.25f, 0.5f, 0.75f };
            static readonly float[] ColumnShares = { 0.25f, 0.75f, 0.5f };

            protected SpleefKitchenRig rig;
            double heatFrom = -1;
            int heats;
            int[] solid;

            /// <summary>Loc keys of the big text while a line glows, and of the line under it ({a}: seconds)</summary>
            protected abstract string HeatKey { get; }
            protected abstract string HeatSubKey { get; }

            public override void ServerBeginRound(PartyModeNet net)
            {
                heatFrom = -1;
                heats = 0;
            }

            // the first tick is the start of play: the countdown and a scaled round clock do not move the heat
            public override void ServerTick(PartyModeNet net, double now)
            {
                if (heatFrom < 0) heatFrom = now;
                float played = (float)(now - heatFrom);
                if (played < HeatFirst + heats * HeatEvery) return;
                SendHeat(net, played >= HeatMiddleAfter);
                heats++;
            }

            // columns and rows in turn; clients know the line by the label on its warning cells
            void SendHeat(PartyModeNet net, bool late)
            {
                int standing = 0;
                for (int i = 0; i < Mode.Floor.Count; i++)
                    if (Mode.CellSolid(i)) standing++;
                if (standing < HeatMinimumFloor) return;
                bool column = heats % 2 == 0;
                // on hexagons the columns lean one way, then the other
                int way = !column ? 0 : Mode.Floor.Hex && heats % 4 == 2 ? 2 : 1;
                int line = PickLine(way, heats / 2, late);
                if (line < 0)
                {
                    way = way == 0 ? 1 : 0;
                    line = PickLine(way, heats / 2, late);
                }
                if (line < 0) return;
                int cells = 0;
                for (int cell = 0; cell < Mode.Floor.Count; cell++)
                {
                    if (LineOf(cell, way) != line || !Mode.CellSolid(cell)) continue;
                    Mode.CrumbleCell(cell, HeatWarning);
                    if (PartyModeNet.StateOf(net.Cell(cell)) != PartyModeNet.Warning) continue;
                    net.SetCell(cell, PartyModeNet.MakeCell(PartyModeNet.Warning, HeatLabel));
                    cells++;
                }
                Debug.Log($"[CarParty] Spleef heat on {(way > 0 ? "column" : "row")} {line}, {cells} cells");
            }

            // the line a cell lies on: its row (way 0), its column (1), or on hexagons the column leaning the other way (2)
            int LineOf(int cell, int way)
            {
                var (x, z) = Mode.Floor.Spot(cell);
                return way == 0 ? z : way == 1 ? x : x + z - Mode.ArenaSide / 2;
            }

            // among the lines with enough floor left, the one nearest this turn's share of the way across them
            int PickLine(int way, int turn, bool late)
            {
                int side = Mode.ArenaSide, first = -1, last = -1;
                if (solid == null || solid.Length != side) solid = new int[side];
                System.Array.Clear(solid, 0, side);
                for (int i = 0; i < Mode.Floor.Count; i++)
                    if (Mode.CellSolid(i)) solid[LineOf(i, way)]++;
                for (int line = 0; line < side; line++)
                {
                    if (solid[line] < HeatMinimumLine) continue;
                    if (first < 0) first = line;
                    last = line;
                }
                if (first < 0) return -1;
                // the oven stands past the last row
                float target = way > 0 ? Mathf.Lerp(first, last, ColumnShares[turn % ColumnShares.Length])
                    : Mathf.Lerp(last, first, RowShares[turn % RowShares.Length]);
                int best = -1;
                float bestOff = float.MaxValue;
                for (int line = first; line <= last; line++)
                {
                    if (solid[line] < HeatMinimumLine) continue;
                    float off = Mathf.Abs(line - target);
                    if (!late && Mathf.Abs(line - side / 2) <= 1) off += side;
                    if (off >= bestOff) continue;
                    bestOff = off;
                    best = line;
                }
                return best;
            }

            public override bool CenterText(double now, out HudText main, out HudText sub)
            {
                float left = rig ? rig.HeatLeft : 0f;
                if (left <= 0f) return base.CenterText(now, out main, out sub);
                main = new HudText(HeatKey);
                sub = new HudText(HeatSubKey, Mathf.Ceil(left));
                return true;
            }

            public override float[] Heat => rig ? rig.Heat : null;
            public override void Dispose() => rig = null;
        }
    }
}
