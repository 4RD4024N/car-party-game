using System.Collections.Generic;
using System.Linq;
using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Mars Üssü on two levels: bases on 4 m mesas (|x| >= 44, front railed) reached by flank ramps, a 2 m crater bowl with a lander, two habitat tubes; bots use a road graph (CtfMarsMesaNav); heights from center.y</summary>
    public partial class CaptureTheFlagMode
    {
        const float MesaHeight = 4f, MesaEdgeX = 44f;
        const float RampFootX = 24f, RampInnerZ = 27.4f, RampCentreZ = 32.4f;
        const float CraterDepth = 2f, CraterFlatR = 13f, CraterRimR = 22f;
        const float TubeZ = 34.4f;
        static readonly Color MesaRock = new(0.553f, 0.518f, 0.471f);
        static readonly Color MesaDust = new(0.776f, 0.416f, 0.239f);
        static readonly Color MesaMetal = new(0.56f, 0.59f, 0.62f);
        static readonly Color MesaHab = new(0.9f, 0.9f, 0.92f);

        BotNavGraph ctfMarsMesaNav;

        float CtfMarsMesaBaseLift => Arena == MarsArena ? MesaHeight : 0f;

        /// <summary>Bots' road graph, built on first ask after the map is built (it reads the colliders)</summary>
        BotNavGraph CtfMarsMesaNav => ctfMarsMesaNav ??= new BotNavGraph(CtfMarsMesaRoadPoints());

        float CtfMarsMesaGroundY(Vector3 world)
        {
            float x = Mathf.Abs(world.x - center.x), z = Mathf.Abs(world.z - center.z);
            if (x >= MesaEdgeX) return center.y + MesaHeight;
            if (x >= RampFootX && z >= RampInnerZ) return center.y + MesaHeight * (x - RampFootX) / (MesaEdgeX - RampFootX);
            float r = new Vector2(x, z).magnitude;
            if (r <= CraterFlatR) return center.y - CraterDepth;
            if (r < CraterRimR) return center.y - CraterDepth * (CraterRimR - r) / (CraterRimR - CraterFlatR);
            return center.y;
        }

        /// <summary>Starts on the mesa either side of the base, two rows of two lanes turned toward the nearer ramp; front rows clear of the rail (6 m), rear of radars and domes</summary>
        Pose CtfMarsMesaSpawn(int slot)
        {
            var player = NetworkPlayer.All.FirstOrDefault(p => p.Slot == slot);
            string team = player ? TeamOf(player) : slot % 2 == 0 ? RedTeam : BlueTeam;
            int index = player ? Teams.IndexInTeam(NetworkPlayer.All.Where(p => TeamOf(p) == team), player) : slot / 2;
            float side = team == RedTeam ? -1f : 1f;
            float z = (index % 4) switch { 0 => -12f, 1 => 12f, 2 => -21f, _ => 21f };
            float x = side * (index % 8 < 4 ? 50f : 60f);
            Vector3 at = center + new Vector3(x, MesaHeight + 0.6f, z);
            Vector3 toRamp = center + new Vector3(side * (MesaEdgeX + 2f), MesaHeight, Mathf.Sign(z) * RampCentreZ) - at;
            return new Pose(at, ArenaKit.Flat(toRamp));
        }

        void BuildCtfMarsMesa()
        {
            root = ArenaKit.Root("FlagArena_MarsMesa");
            ctfMarsMesaNav = null;

            // model is only looks, the collider is its height function
            ArenaKit.Box(root, "LowGround", center + new Vector3(0f, -0.9f, 0f), new Vector3(88.4f, 2.2f, 76.8f), MesaDust, collider: false, art: "CtfMarsMesaCrater");
            MesaLowGroundCollider();

            foreach (float sx in new[] { -1f, 1f })
            {
                // the model is built for +X: turned half round for -X
                ArenaKit.Box(root, "Mesa", center + new Vector3(sx * 58f, 1.775f, 0f), new Vector3(28f, 4.55f, 80f), MesaDust,
                    sx > 0f ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f), collider: false, art: "CtfMarsMesaTop");
                MesaSolid("MesaBody", center + new Vector3(sx * 57.25f, 1.5f, 0f), new Vector3(26.5f, 5f, 77f));

                MesaRail(sx);
                foreach (float sz in new[] { -1f, 1f }) MesaRamp(sx, sz);

                MesaWall(center + new Vector3(sx * 70f, 0f, 0f), 75f, false, MesaHeight);
                foreach (float sz in new[] { -1f, 1f })
                    MesaWall(center + new Vector3(sx * 57.25f, 0f, sz * 38f), 26.5f, true, MesaHeight);

                foreach (float sz in new[] { -1f, 1f })
                {
                    ArenaKit.Box(root, "Dome", center + new Vector3(sx * 62.5f, MesaHeight + 3.19f, sz * 30.5f), new Vector3(12.8f, 6.4f, 12.8f), MesaHab,
                        Quaternion.Euler(0f, sx * sz * 40f, 0f), collider: false, art: "CtfMarsDome");
                    MesaSolid("DomeBody", center + new Vector3(sx * 62.5f, MesaHeight + 2f, sz * 30.5f), new Vector3(11.6f, 4f, 5.6f));
                    MesaSolid("DomeBody", center + new Vector3(sx * 62.5f, MesaHeight + 2f, sz * 30.5f), new Vector3(5.6f, 4f, 11.6f));

                    ArenaKit.Box(root, "RadarMast", center + new Vector3(sx * 65f, MesaHeight + 3.49f, sz * 12f), new Vector3(3f, 7f, 3f), MesaMetal, art: "CtfMarsMesaRadarBase");
                    var dish = ArenaKit.Box(root, "RadarDish", center + new Vector3(sx * 65f, MesaHeight + 7f + 1.756f, sz * 12f), new Vector3(4.8f, 3.737f, 4.484f),
                        MesaMetal, Quaternion.Euler(0f, sx * sz * 55f, 0f), collider: false, art: "CtfMarsMesaRadarDish");
                    dish.AddComponent<CtfMarsMesaMotion>().Spin(sz * 38f);
                }
                ArenaKit.Box(root, "Rover", center + new Vector3(sx * 65f, MesaHeight + 1.09f, 0f), new Vector3(3f, 2.2f, 5f), MesaHab, art: "CtfMarsRover");

                ArenaKit.Box(root, "Middle", center + new Vector3(sx * 34f, 1.49f, 0f), new Vector3(8f, 3f, 14f), MesaHab,
                    sx > 0f ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f), art: "CtfMarsMiddle");
                ArenaKit.Box(root, "Flank", center + new Vector3(sx * 32f, 1.49f, sx * 18f), new Vector3(14f, 3f, 4f), MesaHab, art: "CtfMarsFlankLong");
                ArenaKit.Box(root, "Flank", center + new Vector3(-sx * 32f, 1.49f, sx * 18f), new Vector3(4f, 3f, 10f), MesaHab, art: "CtfMarsFlankShort");
            }

            foreach (float sz in new[] { -1f, 1f })
            {
                MesaWall(center + new Vector3(0f, 0f, sz * 38f), 90f, true, 0f);
                MesaTube(sz);
            }
            MesaShell();
            MesaLander();

            foreach (var team in new[] { RedTeam, BlueTeam })
            {
                Color c = team == RedTeam ? (Color)Red : Blue;
                float sx = team == RedTeam ? -1f : 1f;
                // above the pad (top +4.02) and its hazard ring: flat on it would flicker
                ArenaKit.Cylinder(root, $"Base_{team}", center + new Vector3(sx * baseDistance, MesaHeight + 0.055f, 0f), captureRadius * 2f, 0.06f, c,
                    art: team == RedTeam ? "CtfBase_Red" : "CtfBase_Blue");
                foreach (float sz in new[] { -1f, 1f })
                {
                    var lamp = ArenaKit.Box(root, "Beacon", center + new Vector3(sx * (MesaEdgeX + 0.2f), MesaHeight + 1.42f, sz * (RampInnerZ - 0.2f)),
                        new Vector3(0.4f, 0.4f, 0.4f), c, collider: false);
                    lamp.AddComponent<CtfMarsMesaMotion>().Pulse(c, 3.5f, sz * 0.4f);
                }
            }
            redVisual = FlagVisual(Red, "Flag_Red");
            blueVisual = FlagVisual(Blue, "Flag_Blue");

            MesaWorld();
        }

        void MesaSolid(string name, Vector3 at, Vector3 boxSize, Quaternion? rotation = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(at, rotation ?? Quaternion.identity);
            go.AddComponent<BoxCollider>().size = boxSize;
        }

        // wall in ~10 m pieces on foot; every other piece slimmer and lower so the 2 cm overlap shows one face
        void MesaWall(Vector3 middle, float length, bool alongX, float foot)
        {
            const float H = 3f;
            int pieces = Mathf.Max(1, Mathf.RoundToInt(length / 10f));
            float each = length / pieces;
            var turn = alongX ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
            Vector3 along = alongX ? Vector3.right : Vector3.forward;
            for (int i = 0; i < pieces; i++)
            {
                float slim = i % 2 == 1 ? 0.02f : 0f;
                ArenaKit.Box(root, "Wall", middle + along * ((i + 0.5f) * each - length * 0.5f) + Vector3.up * (foot - 0.01f + (H - slim) * 0.5f),
                    new Vector3(1f - slim, H - slim, each + 0.02f), MesaMetal, turn, art: "CtfMarsWall");
            }
        }

        // 1.2 m rail along the front plus 3.5 m of air that still stops a car
        void MesaRail(float sx)
        {
            float length = RampInnerZ * 2f;
            const int Pieces = 6;
            float each = length / Pieces;
            for (int i = 0; i < Pieces; i++)
                ArenaKit.Box(root, "Rail", center + new Vector3(sx * (MesaEdgeX + 0.2f), MesaHeight + 0.59f, (i + 0.5f) * each - length * 0.5f),
                    new Vector3(0.4f, 1.2f, each), MesaMetal, collider: false, art: "CtfMarsMesaRail");
            MesaSolid("RailStop", center + new Vector3(sx * (MesaEdgeX + 0.2f), MesaHeight + 1.75f, 0f), new Vector3(0.4f, 3.5f, length));
        }

        // ramp model on the slab that carries cars; sides shut by 3.5 m rail colliders running down into the floor so nothing gets under
        void MesaRamp(float sx, float sz)
        {
            float z = sz * RampCentreZ;
            ArenaKit.Box(root, "Ramp", center + new Vector3(sx * ((RampFootX + MesaEdgeX) * 0.5f), 2.59f, z), new Vector3(10f, 5.2f, 20f), MesaRock,
                Quaternion.Euler(0f, sx * 90f, 0f), collider: false, art: "CtfMarsMesaRamp");
            Vector3 low = center + new Vector3(sx * RampFootX, 0f, z), high = center + new Vector3(sx * MesaEdgeX, MesaHeight, z);
            var slope = Quaternion.LookRotation(high - low, Vector3.up);
            float length = Vector3.Distance(low, high);
            Vector3 middle = (low + high) * 0.5f, up = slope * Vector3.up, across = slope * Vector3.right;
            MesaSolid("RampSlab", middle - up * 0.5f, new Vector3(10f, 1f, length), slope);
            foreach (float s in new[] { -1f, 1f })
                MesaSolid("RampSide", middle + across * (s * 4.85f) - up * 0.25f, new Vector3(0.3f, 7.5f, length), slope);
        }

        // wall each side and a roof, full model height; mouths stay open (5 m wide, 4.4 m high)
        void MesaTube(float sz)
        {
            ArenaKit.Box(root, "Tube", center + new Vector3(0f, 2.49f, sz * TubeZ), new Vector3(6f, 5f, 30f), MesaHab,
                Quaternion.Euler(0f, 90f, 0f), collider: false, art: "CtfMarsMesaTube");
            MesaSolid("TubeSide", center + new Vector3(0f, 2.5f, sz * (TubeZ - 2.75f)), new Vector3(30f, 5f, 0.5f));
            MesaSolid("TubeSide", center + new Vector3(0f, 2.5f, sz * (TubeZ + 2.75f)), new Vector3(30f, 5f, 0.5f));
            MesaSolid("TubeRoof", center + new Vector3(0f, 4.7f, sz * TubeZ), new Vector3(30f, 0.6f, 6f));
        }

        // invisible shell round the field and a ceiling at +25: nothing gets over the walls
        void MesaShell()
        {
            const float Top = 25f, Foot = -3f;
            float height = Top - Foot, midY = (Top + Foot) * 0.5f;
            foreach (float s in new[] { -1f, 1f })
            {
                MesaSolid("Shell", center + new Vector3(s * 71.1f, midY, 0f), new Vector3(1f, height, 80f));
                MesaSolid("Shell", center + new Vector3(0f, midY, s * 39.1f), new Vector3(144f, height, 1f));
            }
            MesaSolid("ShellTop", center + Vector3.up * (Top + 0.5f), new Vector3(144f, 1f, 80f));
        }

        void MesaLander()
        {
            float floor = -CraterDepth;
            ArenaKit.Box(root, "Lander", center + new Vector3(0f, floor + 7.49f, 0f), new Vector3(12f, 15f, 12f), MesaHab, collider: false, art: "CtfMarsMesaLander");
            MesaSolid("LanderHull", center + new Vector3(0f, floor + 5f, 0f), new Vector3(5.2f, 10f, 5.2f));
            for (int q = 0; q < 4; q++)
            {
                Vector3 toward = Quaternion.Euler(0f, q * 90f, 0f) * Vector3.forward;
                MesaSolid("LanderLeg", center + toward * 5.5f + Vector3.up * (floor + 0.7f), new Vector3(1f, 1.4f, 1f));
            }
            FxEmitters.SmokeColumn(root, center + Vector3.up * (floor + 0.6f), 0.6f);
            var lamp = ArenaKit.Box(root, "LanderLamp", center + Vector3.up * (floor + 15.25f), new Vector3(0.45f, 0.45f, 0.45f), new Color(1f, 0.35f, 0.25f), collider: false);
            lamp.AddComponent<CtfMarsMesaMotion>().Pulse(new Color(1f, 0.35f, 0.25f), 5f, 0f);
        }

        // low ground collider matching the model: flat disc, the bowl's cone, flat out to a rectangle under the mesas and walls
        void MesaLowGroundCollider()
        {
            const float HalfX = 44.5f, HalfZ = 38.5f;
            float corner = Mathf.Atan2(HalfZ, HalfX);
            var angles = new List<float> { corner, Mathf.PI - corner, Mathf.PI + corner, 2f * Mathf.PI - corner };
            for (int i = 0; i < 48; i++) angles.Add(2f * Mathf.PI * i / 48f);
            angles.Sort();
            int n = angles.Count;

            var vertices = new List<Vector3> { new(0f, -CraterDepth, 0f) };
            foreach (float a in angles)
            {
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                float reach = Mathf.Min(Mathf.Abs(c) > 1e-5f ? HalfX / Mathf.Abs(c) : 1e9f, Mathf.Abs(s) > 1e-5f ? HalfZ / Mathf.Abs(s) : 1e9f);
                vertices.Add(new Vector3(CraterFlatR * c, -CraterDepth, CraterFlatR * s));
                vertices.Add(new Vector3(CraterRimR * c, 0f, CraterRimR * s));
                vertices.Add(new Vector3(reach * c, 0f, reach * s));
            }
            var triangles = new List<int>();
            void Tri(int a, int b, int d)
            {
                Vector3 normal = Vector3.Cross(vertices[b] - vertices[a], vertices[d] - vertices[a]);
                triangles.Add(a);
                triangles.Add(normal.y >= 0f ? b : d);
                triangles.Add(normal.y >= 0f ? d : b);
            }
            for (int i = 0; i < n; i++)
            {
                int here = 1 + i * 3, next = 1 + (i + 1) % n * 3;
                Tri(0, here, next);
                for (int ring = 0; ring < 2; ring++)
                {
                    Tri(here + ring, next + ring, next + ring + 1);
                    Tri(here + ring, next + ring + 1, here + ring + 1);
                }
            }
            var mesh = new Mesh { name = "MarsMesaLowGround" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            var go = new GameObject("LowGroundCollider");
            go.transform.SetParent(root, false);
            go.transform.position = center;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.AddComponent<CtfMarsMesaMotion>().OwnMesh(mesh);
        }

        void MesaWorld()
        {
            const float Far = 250f;
            foreach (float s in new[] { -1f, 1f })
            {
                ArenaKit.Box(root, "Ground", center + new Vector3(0f, -0.56f, s * (38.5f + Far) * 0.5f), new Vector3(Far * 2f, 1f, Far - 38.5f), MesaDust, collider: false);
                ArenaKit.Box(root, "Ground", center + new Vector3(s * (70.5f + Far) * 0.5f, -0.56f, 0f), new Vector3(Far - 70.5f, 1f, 77f), MesaDust, collider: false);
            }
            var random = new System.Random(78);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            for (int i = 0; i < 44; i++)
            {
                Vector3 at = new(R(-220f, 220f), -0.3f, R(-220f, 220f));
                if (Mathf.Abs(at.x) < 78f && Mathf.Abs(at.z) < 46f) continue;
                float k = R(0.7f, 3.2f);
                Prop("Rock", center + at, new Vector3(6f * k, 3f * k, 6f * k), new Color(0.55f, 0.32f, 0.22f), R(0f, 360f), "CtfMarsRock");
            }
            foreach (var (x, z, k) in new[] { (-30f, 76f, 1.3f), (28f, 76f, 1f), (40f, -76f, 1.5f), (-45f, -72f, 1f), (-125f, -10f, 1.2f), (128f, 14f, 1.2f) })
                Prop("Dome", center + new Vector3(x, -0.1f, z), new Vector3(16f * k, 8f * k, 16f * k), MesaHab, x * 3f, "CtfMarsDome");
            foreach (var (x, z) in new[] { (-84f, -48f), (86f, 48f) })
                Prop("Antenna", center + new Vector3(x, -0.1f, z), new Vector3(3f, 10f, 3f), MesaMetal, 0f, "CtfMarsAntenna");
            foreach (var (phase, rx, rz) in new[] { (0f, 100f, 62f), (2.6f, 108f, 64f) })
            {
                var rover = Prop("Rover", center + new Vector3(rx, -0.1f, 0f), new Vector3(3f, 2.2f, 5f), MesaHab, 0f, "CtfMarsRover");
                rover.AddComponent<CtfMarsMesaMotion>().Orbit(center, rx, rz, 0.05f, phase);
            }
            Air(new Vector3(26f, -35f, 0f), new Color(1f, 0.82f, 0.64f), 1.4f, new Color(0.78f, 0.5f, 0.35f), 0.0045f,
                new Color(0.78f, 0.52f, 0.38f), new Color(0.82f, 0.58f, 0.46f), new Color(0.88f, 0.58f, 0.42f), new Color(0.5f, 0.27f, 0.18f), 1.12f);
        }

        // road points: every (x, z) with x, z > 0 stands for its four mirror images (two on centre lines)
        IEnumerable<Vector3> CtfMarsMesaRoadPoints()
        {
            var half = new (float x, float y, float z)[]
            {
                (26f, 0f, 10f), (40f, 0f, 10f), (38f, 0f, 24f), (22f, 0f, 24f), (10f, 0f, 26f), (0f, 0f, 27f), (26f, 0f, 0f), (41f, 0f, 0f),
                // apron, up the ramp to the mesa (sweep line over the lip: top within 1 m past it)
                (20f, 0f, 33f), (34f, 2f, RampCentreZ), (45f, MesaHeight, RampCentreZ),
                (13f, 0f, TubeZ), (0f, 0f, TubeZ),
                (52f, MesaHeight, 26f), (50f, MesaHeight, 14f), (50f, MesaHeight, 0f), (61f, MesaHeight, 18f), (61f, MesaHeight, 0f),
            };
            var seen = new HashSet<(float, float, float)>();
            foreach (var (x, y, z) in half)
                foreach (float sx in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                        if (seen.Add((sx * x + 0f, y, sz * z + 0f))) yield return center + new Vector3(sx * x, y, sz * z);
            for (int i = 0; i < 12; i++)
            {
                float a = (i * 30f + 15f) * Mathf.Deg2Rad;
                yield return center + new Vector3(CraterRimR * Mathf.Cos(a), 0f, CraterRimR * Mathf.Sin(a));
            }
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                yield return center + new Vector3(9.5f * Mathf.Cos(a), -CraterDepth, 9.5f * Mathf.Sin(a));
            }
        }
    }
}
