using System.Collections.Generic;
using CarParty.Localization;
using UnityEngine;

namespace CarParty.Modes
{
    // the car park's looks, laid from ValetLook: the roof of a hotel in the middle of town, with its valet stand, planters and lift houses
    // on the walk round the deck. Looks only, no colliders, and nothing that glows
    public partial class ValetMode
    {
        const float RowHalf = BaysPerSide * 0.5f * BayWidth;
        // the walk round the deck
        const float RimInner = Half + 1.1f, RimOuter = Half + 9f, RimMiddle = (RimInner + RimOuter) * 0.5f, WalkY = 0.15f;
        // the lift houses stand on the north and south rim (turns 0 and 2), this far along
        const float CoreAlong = 10f, CoreAway = RimMiddle + 0.2f;
        const float LampLine = Half - 0.6f;

        static readonly float[] Sides = { -1f, 1f };
        static readonly float[] LampsAlong = { -20f, 0f, 20f };
        // on the bay lines where the two halves of a row meet, every fourth bay
        static readonly float[] PillarLines = { -8f * BayWidth, -4f * BayWidth, 0f, 4f * BayWidth, 8f * BayWidth };
        static readonly Vector3 BoothAt = new(Half - 3.5f, 0f, Half - 3.5f);
        // the rows front to back (never green: that is the target)
        static readonly string[] Zones = { "Blue", "Pink", "Orange" };
        static readonly string[] Towers = { "TowerSand", "TowerSky", "TowerClay", "TowerWhite", "TowerCream" };
        static readonly Color SignWhite = new(0.95f, 0.95f, 0.93f);

        readonly List<Mesh> decorMeshes = new();

        void ClearDecor()
        {
            foreach (var mesh in decorMeshes) if (mesh) Destroy(mesh);
            decorMeshes.Clear();
        }

        void Dress()
        {
            var look = ValetLook.Instance;
            if (!look)
            {
                Debug.LogError("ValetMode: Resources/ValetLook is missing, run Car Party/Maps/Build Valet Kit.");
                return;
            }
            look.Lay("Deck", center);
            for (int r = 0; r < Rows.Length; r++)
            {
                look.Lay("Row" + Zones[r], center + new Vector3(0f, 0f, Rows[r]));
                foreach (float x in PillarLines) look.Lay("Pillar" + Zones[r], center + new Vector3(x, 0f, Rows[r]));
            }
            for (int side = 0; side < 4; side++) Side(look, side);
            look.Draw(root, decorMeshes);

            for (int side = 0; side < 4; side++) look.Lay("Face", center + Quaternion.Euler(0f, side * 90f, 0f) * new Vector3(0f, -0.05f, RimOuter - 0.1f), side * 90f);
            Town(look);
            look.Draw(root, decorMeshes, backdrop: true);
        }

        void Side(ValetLook look, int side)
        {
            float yaw = side * 90f;
            var turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 At(float along, float y, float away) => center + turn * new Vector3(along, y, away);

            look.LayRun("Edge", At(-Half, 0f, Half + 0.5f), At(Half + 1f, 0f, Half + 0.5f), 4f);
            look.LayRun("Rim", At(-RimInner, 0f, RimInner), At(RimInner, 0f, RimInner), 6f);
            look.Lay("Corner", At(RimInner, 0f, RimInner), yaw);
            look.Lay("Booth", center + turn * BoothAt, yaw + 45f);
            foreach (float along in LampsAlong) look.Lay("Lamp", At(along, 0f, LampLine), yaw);

            bool core = side % 2 == 0;
            for (int i = 0; i < 8; i++)
            {
                float along = -32f + i * 9.15f;
                if (!core || Mathf.Abs(along - CoreAlong) > 6.5f) look.Lay(i % 2 == 0 ? "PlanterA" : "PlanterB", At(along, 0f, RimMiddle + 0.3f), yaw);
                along += 4.575f;
                if (i < 7 && (!core || Mathf.Abs(along - CoreAlong) > 9f)) look.Lay("Bench", At(along, 0f, RimMiddle + 0.4f), yaw);
            }
            if (!core) return;
            look.Lay("LiftHouse", At(CoreAlong, 0f, CoreAway), yaw);
            look.Lay("ValetStand", At(3.6f, 0f, RimMiddle - 0.8f), yaw);
            look.Lay("Trolley", At(15.6f, 0f, RimMiddle - 1.2f), yaw + 20f);
            // the sign over the lift is a blank panel; the letter is the game's
            LocTextMesh.Follow(RaceGateKit.Word(root, "ParkingSign", At(CoreAlong + 1.3f, 4f, CoreAway - 2.8f), turn, Loc.T("sign.parking"), 1.5f, SignWhite), "sign.parking");
        }

        /// <summary>Loose clusters of buildings round the hotel, sky between them, and one landmark</summary>
        void Town(ValetLook look)
        {
            var random = new System.Random(5531);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            float[] clusters = { 15f, 72f, 138f, 205f, 262f, 322f };
            int next = 0;
            foreach (float heading in clusters)
            {
                int count = 3 + random.Next(3);
                for (int i = 0; i < count; i++)
                {
                    float spread = (i + 0.5f) / count * 2f - 1f;
                    float a = (heading + spread * 17f + R(-2f, 2f)) * Mathf.Deg2Rad;
                    float away = i % 2 == 0 ? R(105f, 150f) : R(175f, 235f);
                    // nearer ones stay lower so the deck keeps its sky
                    float top = R(-48f, 12f) + (away - 105f) * 0.28f;
                    look.Lay(Towers[next++ % Towers.Length], center + new Vector3(Mathf.Cos(a) * away, top, Mathf.Sin(a) * away), -a * Mathf.Rad2Deg + R(-12f, 12f));
                }
            }
            float mark = 100f * Mathf.Deg2Rad;
            look.Lay("Landmark", center + new Vector3(Mathf.Cos(mark) * 175f, 66f, Mathf.Sin(mark) * 175f), -10f);
        }
    }
}
