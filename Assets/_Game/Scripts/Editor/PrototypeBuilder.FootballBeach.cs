using CarParty.Fx;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Beach theme of the football pitch (football_beach.py): tropical noon on a sand island, a tide that comes in over the last minute, gulls overhead.</summary>
    public static partial class PrototypeBuilder
    {
        // the lagoon stays under the sand at full tide (sea 0.5 m below it at rest)
        const float FootballBeachTideRise = 0.4f;

        static void DressFootballBeach(FootballPitch pitch)
        {
            var root = pitch.root;
            // golden hour: the sun low over the lagoon ahead of the broadcast side, peach haze, long shadows
            root.gameObject.AddComponent<DriftAtmosphere>().Sky(SkyStyle.GoldenHour).Configure(new Vector3(19f, 215f, 0f), new Color(1f, 0.88f, 0.74f), 1.3f,
                new Color(0.93f, 0.8f, 0.72f), 0.0008f, new Color(0.36f, 0.56f, 0.9f),
                new Color(0.5f, 0.64f, 0.92f), new Color(0.9f, 0.76f, 0.64f), new Color(0.5f, 0.42f, 0.36f), 1f);
            var sand = FootballPitchMaterial("Beach", "Sand", 1.4f, 1f, 1f);
            FootballSkin(pitch,
                ("ROAD_pitch", sand, true), ("ROAD_goal_", sand, true),
                ("DECO_boards_net", FootballCutoutMaterial("Fence", new Color(1.5f, 1.4f, 1.15f), 0.1f, 0.4f, "Rope"), false),
                ("DECO_ads_", FootballAdsMaterial("Painted", 0f), true),
                ("DECO_fronds", FootballCutoutMaterial("Frond", Color.white, 0.25f), true),
                ("DECO_ground_Sand", FootballGroundMaterial("Sand", 1f), true),
                ("WATER_sea", FootballWaterMaterial("Lagoon", new Color(0.01f, 0.16f, 0.3f), new Color(0.06f, 0.6f, 0.62f), new Color(0.4f, 0.6f, 0.9f), 0.08f, 6f, 1.1f), false),
                ("DECO_islands", FootballTerrainMaterial("Islands", pitch, new Color(0.17f, 0.3f, 0.1f), new Color(0.38f, 0.34f, 0.28f), new Color(0.8f, 0.68f, 0.46f),
                    new Vector2(0.6f, 0.82f), 1.6f, 2.5f, false, Color.black, 30f), false));
            FootballGrade(pitch, "Beach", 0.5f, 1.05f, -0.1f, 8f, 2f, Color.white, 3f, 0.2f);
            FootballReflections(pitch);
            FootballLife(pitch);

            var life = root.gameObject.AddComponent<FootballBeachAmbience>();
            life.SetTide(FootballBeachTideRise);

            int i = 0;
            foreach (var palm in FindAllPrefixed(root, "DECO_palm_"))
            {
                FootballMoving(palm);
                var axis = Quaternion.Euler(0f, i * 47f, 0f) * Vector3.right;
                palm.gameObject.AddComponent<DriftWave>().Configure(axis, 2.2f + (i % 3) * 0.5f, 3.6f + (i % 4) * 0.45f, i * 1.37f);
                i++;
            }

            i = 0;
            foreach (var ball in FindAllPrefixed(root, "DECO_beachball_"))
            {
                FootballMoving(ball);
                life.AddFloater(ball, 0.16f, 22f + i * 9f, 10f, i * 1.9f);
                i++;
            }
            var buoys = FindPrefixed(root, "DECO_buoys");
            if (buoys)
            {
                FootballMoving(buoys);
                life.AddFloater(buoys, 0.07f, 0f, 0f, 2f);
            }
            var boat = FindPrefixed(root, "DECO_sailboat");
            if (boat)
            {
                FootballMoving(boat);
                life.AddFloater(boat, 0.12f, 0f, 2.5f, 5f);
            }
            var sea = FindPrefixed(root, "WATER_sea");
            if (sea)
            {
                FootballMoving(sea);
                NoShadow(sea.GetComponent<Renderer>());
                life.AddTideMover(sea, Vector3.zero);
            }

            // gulls circle the pitch and the lagoon either side
            var gullRoot = new GameObject("Gulls").transform;
            gullRoot.SetParent(root, false);
            gullRoot.position = pitch.frame.position;
            var flights = new (Vector3 centre, float radius, float height, float speed)[]
            {
                (new Vector3(0f, 0f, -66f), 18f, 11f, 6.5f), (new Vector3(0f, 0f, -66f), 26f, 14f, -7f), (new Vector3(20f, 0f, 70f), 14f, 10f, 5.5f),
                (new Vector3(-24f, 0f, 68f), 20f, 16f, -6f), (Vector3.zero, 30f, 21f, 7f), (Vector3.zero, 40f, 23f, -6.5f),
            };
            var gulls = FindAllPrefixed(root, "DECO_gull_");
            for (int g = 0; g < gulls.Length && g < flights.Length; g++)
            {
                var gull = gulls[g];
                gull.SetParent(gullRoot, true);
                FootballMoving(gull);
                foreach (var r in gull.GetComponentsInChildren<Renderer>(true)) NoShadow(r);
                var left = FindPrefixed(gull, "DECO_wing_L");
                var right = FindPrefixed(gull, "DECO_wing_R");
                float period = 0.5f + g * 0.03f;
                if (left) left.gameObject.AddComponent<DriftWave>().Configure(Vector3.forward, 28f, period, g * 0.37f, 0f, 0.6f);
                if (right) right.gameObject.AddComponent<DriftWave>().Configure(Vector3.forward, 28f, period, g * 0.37f + period * 0.5f, 0f, 0.6f);
                var f = flights[g];
                life.AddGull(gull, f.centre, f.radius, f.height, f.speed, g * 1.7f);
            }
            EditorUtility.SetDirty(life);
        }
    }
}
