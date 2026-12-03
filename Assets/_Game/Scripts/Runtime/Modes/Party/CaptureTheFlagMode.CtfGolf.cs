using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Golf Kulübü: the reference 140 x 76 field, point symmetric, bases on greens, ten sand bunkers sunk 0.3 m; bots use BotGrid (reads the colliders); bunkers and GolfCourseHeight match ArtSource/Maps/_build/CtfGolf.py</summary>
    public partial class CaptureTheFlagMode
    {
        static readonly Vector2[] GolfBunkers =
        {
            new(-56f, 20f), new(-56f, -20f), new(56f, 20f), new(56f, -20f),
            new(-36f, 0f), new(36f, 0f),
            new(-34f, 28f), new(34f, -28f),
            new(0f, 17f), new(0f, -17f),
        };

        const float GolfBunkerX = 4f, GolfBunkerZ = 3f, GolfBunkerDepth = 0.3f, GolfBunkerLip = 1.2f;

        // course model size and its middle's height over the floor (CtfGolf_report.json)
        const float GolfCourseTall = 41.861f, GolfCourseMiddle = 14.931f;
        const float GolfLawn = -0.12f;

        // x, z, radius; same as PONDS in the model's script
        static readonly Vector3[] GolfPonds =
        {
            new(-128f, 74f, 22f), new(136f, -86f, 26f), new(150f, 92f, 18f), new(-140f, -96f, 20f),
        };

        static readonly Color GolfTurf = new(0.42f, 0.66f, 0.29f);
        static readonly Color GolfStone = new(0.62f, 0.62f, 0.6f);
        static readonly Color GolfHedge = new(0.23f, 0.48f, 0.23f);

        void BuildCtfGolf()
        {
            root = ArenaKit.Root("FlagArena_Golf");
            var rig = root.gameObject.AddComponent<CtfGolfRig>();
            rig.Setup(center, GolfBunkers, new Vector2(GolfBunkerX, GolfBunkerZ));

            GolfFloor(rig);
            GolfWalls();
            GolfCover(rig);

            foreach (var team in new[] { RedTeam, BlueTeam })
            {
                // green rim runs 6 cm under the fairway, surface 5 cm proud; wheels run on the collider at fairway level
                string art = team == RedTeam ? "CtfGolfGreenRed" : "CtfGolfGreenBlue";
                Color c = team == RedTeam ? (Color)Red : Blue;
                ArenaKit.Box(root, $"Base_{team}", BaseOf(team) + Vector3.up * 0.005f, new Vector3(24f, 0.13f, 24f), c, collider: false, art: art);
            }
            redVisual = FlagVisual(Red, "CtfGolfFlag_Red");
            blueVisual = FlagVisual(Blue, "CtfGolfFlag_Blue");

            GolfGrounds(rig);
            GolfAir();
        }

        void GolfFloor(CtfGolfRig rig)
        {
            // model top at floor level, white dashes 1.5 cm over it, a hole per bunker
            var look = ArenaKit.Box(root, "Floor", center + Vector3.up * (0.015f - 1.015f * 0.5f), new Vector3(size.x, 1.015f, size.y), GolfTurf,
                collider: false, art: "CtfGolfFloor");
            bool modelled = ArenaKit.HasModel("CtfGolfFloor");
            if (!modelled) look.transform.position = center + Vector3.up * (-GolfBunkerDepth - 0.05f - 0.5075f);

            var solid = new GameObject("FloorCollider");
            solid.transform.SetParent(root, false);
            solid.transform.position = center;
            var mesh = GolfFloorMesh();
            solid.AddComponent<MeshCollider>().sharedMesh = mesh;
            rig.Own(mesh);

            foreach (var b in GolfBunkers)
            {
                var tile = ArenaKit.Box(root, "Bunker", center + new Vector3(b.x, -GolfBunkerDepth * 0.5f, b.y),
                    new Vector3(GolfBunkerX * 2f, GolfBunkerDepth, GolfBunkerZ * 2f), new Color(0.9f, 0.83f, 0.66f), collider: false, art: "CtfGolfBunker");
                if (!ArenaKit.HasModel("CtfGolfBunker")) tile.transform.position += Vector3.up * 0.02f;
            }
        }

        Mesh GolfFloorMesh()
        {
            var xs = new System.Collections.Generic.SortedSet<float> { -size.x * 0.5f - 1.5f, size.x * 0.5f + 1.5f };
            var zs = new System.Collections.Generic.SortedSet<float> { -size.y * 0.5f - 1.5f, size.y * 0.5f + 1.5f };
            foreach (var b in GolfBunkers)
            {
                xs.Add(b.x - GolfBunkerX);
                xs.Add(b.x - GolfBunkerX + GolfBunkerLip);
                xs.Add(b.x + GolfBunkerX - GolfBunkerLip);
                xs.Add(b.x + GolfBunkerX);
                zs.Add(b.y - GolfBunkerZ);
                zs.Add(b.y - GolfBunkerZ + GolfBunkerLip);
                zs.Add(b.y + GolfBunkerZ - GolfBunkerLip);
                zs.Add(b.y + GolfBunkerZ);
            }
            var xa = new float[xs.Count];
            var za = new float[zs.Count];
            xs.CopyTo(xa);
            zs.CopyTo(za);
            var vertices = new Vector3[xa.Length * za.Length];
            for (int i = 0; i < xa.Length; i++)
            for (int j = 0; j < za.Length; j++)
                vertices[i * za.Length + j] = new Vector3(xa[i], GolfFloorHeight(xa[i], za[j]), za[j]);
            var triangles = new int[(xa.Length - 1) * (za.Length - 1) * 6];
            int t = 0;
            for (int i = 0; i < xa.Length - 1; i++)
            for (int j = 0; j < za.Length - 1; j++)
            {
                int a = i * za.Length + j, b = a + 1, d = a + za.Length, c = d + 1;
                triangles[t++] = a;
                triangles[t++] = b;
                triangles[t++] = c;
                triangles[t++] = a;
                triangles[t++] = c;
                triangles[t++] = d;
            }
            var mesh = new Mesh { name = "GolfFloorSolid", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static float GolfFloorHeight(float x, float z)
        {
            float h = 0f;
            foreach (var b in GolfBunkers)
            {
                float inX = GolfBunkerX - Mathf.Abs(x - b.x), inZ = GolfBunkerZ - Mathf.Abs(z - b.y);
                if (inX <= 0f || inZ <= 0f) continue;
                h = Mathf.Min(h, -GolfBunkerDepth * Mathf.Min(1f, Mathf.Min(inX, inZ) / GolfBunkerLip));
            }
            return h;
        }

        void GolfWalls()
        {
            const float h = 3f;
            // pieces of ~10 m along local Z at exactly their length; models have no end caps, end walls run to the side walls' outer faces
            void Run(Vector3 middle, float length, bool alongX)
            {
                int pieces = Mathf.Max(1, Mathf.RoundToInt(length / 10f));
                float each = length / pieces;
                var turn = alongX ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
                Vector3 along = alongX ? Vector3.right : Vector3.forward;
                for (int i = 0; i < pieces; i++)
                    ArenaKit.Box(root, "Wall", middle + along * ((i + 0.5f) * each - length * 0.5f) + Vector3.up * h * 0.5f,
                        new Vector3(1f, h, each), GolfHedge, turn, art: "CtfGolfWall");
            }
            Run(center + new Vector3(0f, 0f, size.y * 0.5f), size.x + 1f, true);
            Run(center + new Vector3(0f, 0f, -size.y * 0.5f), size.x + 1f, true);
            Run(center + new Vector3(size.x * 0.5f, 0f, 0f), size.y - 1f, false);
            Run(center + new Vector3(-size.x * 0.5f, 0f, 0f), size.y - 1f, false);
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                GolfProp("Post", center + new Vector3(sx * size.x * 0.5f, -0.01f, sz * size.y * 0.5f), new Vector3(1.6f, 3.7f, 1.6f), GolfStone, 0f, "CtfGolfPost");
            GolfShell();
        }

        // no renderer: 12 m+ of nothing round the walls, and a lid, for what a jump might throw over
        void GolfShell()
        {
            const float thick = 2f, tall = 30f, bottom = -2f, lid = 25f;
            float x = size.x * 0.5f + 0.6f + thick * 0.5f, z = size.y * 0.5f + 0.6f + thick * 0.5f;
            Vector3 up = Vector3.up * (bottom + tall * 0.5f);
            GolfSolid("Shell", center + up + Vector3.right * x, new Vector3(thick, tall, z * 2f + thick));
            GolfSolid("Shell", center + up - Vector3.right * x, new Vector3(thick, tall, z * 2f + thick));
            GolfSolid("Shell", center + up + Vector3.forward * z, new Vector3(x * 2f + thick, tall, thick));
            GolfSolid("Shell", center + up - Vector3.forward * z, new Vector3(x * 2f + thick, tall, thick));
            GolfSolid("Ceiling", center + Vector3.up * (lid + 0.5f), new Vector3(x * 2f + thick, 1f, z * 2f + thick));
        }

        void GolfSolid(string name, Vector3 middle, Vector3 box)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = middle;
            go.AddComponent<BoxCollider>().size = box;
        }

        void GolfCover(CtfGolfRig rig)
        {
            var wood = new Color(0.6f, 0.44f, 0.25f);
            ArenaKit.Box(root, "Middle", center + new Vector3(0f, 1.5f, 0f), new Vector3(8f, 3f, 14f), wood, art: "CtfGolfMiddle");
            for (int side = -1; side <= 1; side += 2)
            {
                ArenaKit.Box(root, "Flank", center + new Vector3(side * 26f, 1.5f, side * 16f), new Vector3(14f, 3f, 4f), GolfTurf, art: "CtfGolfFlankLong");
                ArenaKit.Box(root, "Flank", center + new Vector3(-side * 26f, 1.5f, side * 16f), new Vector3(4f, 3f, 10f), GolfHedge, art: "CtfGolfFlankShort");
                ArenaKit.Box(root, "Ramp", center + new Vector3(side * 10f, 0.6f, side * -25f), new Vector3(10f, 0.5f, 8f),
                    wood, Quaternion.Euler(0f, 0f, side * 12f), art: "CtfGolfRamp");
                GolfRampBase(rig, side);
            }

            // carts kept from their walls by less than a car's width so nothing wedges behind
            foreach (var (x, z, yaw) in new[]
                     {
                         (-20f, 36f, 90f), (20f, -36f, 270f), (-46f, 36f, 90f), (46f, -36f, 270f), (0f, 8.6f, 90f), (0f, -8.6f, 270f),
                     })
                ArenaKit.Box(root, "Cart", center + new Vector3(x, 2.09f * 0.5f, z), new Vector3(1.6f, 2.09f, 3.2f), Color.white,
                    Quaternion.Euler(0f, yaw, 0f), art: "CtfGolfCart");
        }

        // a ramp slab stands free at its high end (outward) and would wedge a car, so a solid stone abutment fills under it; numbers are the slab's lower face at 12 degrees
        void GolfRampBase(CtfGolfRig rig, int side)
        {
            const float high = 14.94f, foot = 8.37f, top = 1.396f, halfWide = 3.95f;
            float length = high - foot;
            float z = side * -25f;
            ArenaKit.Box(root, "RampBase", center + new Vector3(side * (high - length * 0.5f), top * 0.5f, z), new Vector3(length, top, halfWide * 2f),
                GolfStone, side > 0 ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity, collider: false, art: "CtfGolfRampBase");

            float hx = side * high, fx = side * foot;
            var mesh = new Mesh
            {
                name = "GolfRampBaseSolid",
                vertices = new[]
                {
                    new Vector3(hx, 0f, z - halfWide), new Vector3(hx, top, z - halfWide), new Vector3(fx, 0f, z - halfWide),
                    new Vector3(hx, 0f, z + halfWide), new Vector3(hx, top, z + halfWide), new Vector3(fx, 0f, z + halfWide),
                },
                triangles = new[] { 0, 1, 2, 3, 5, 4, 0, 3, 4, 0, 4, 1, 1, 4, 5, 1, 5, 2, 0, 2, 5, 0, 5, 3 },
            };
            mesh.RecalculateBounds();
            rig.Own(mesh);
            var go = new GameObject("RampBaseSolid");
            go.transform.SetParent(root, false);
            go.transform.position = center;
            var solid = go.AddComponent<MeshCollider>();
            solid.convex = true;
            solid.sharedMesh = mesh;
        }

        void GolfGrounds(CtfGolfRig rig)
        {
            var ground = GolfProp("Course", center + Vector3.up * (GolfCourseMiddle - GolfCourseTall * 0.5f), new Vector3(900f, GolfCourseTall, 860f), GolfTurf, 0f, "CtfGolfCourse");
            if (!ground.activeSelf)
                ArenaKit.Box(root, "Ground", center - Vector3.up * 2.5f, new Vector3(900f, 1f, 860f), GolfTurf, collider: false);

            Vector3 house = center + new Vector3(0f, GolfLawn - 0.01f, 62f);
            GolfProp("Clubhouse", house, new Vector3(48f, 14f, 18f), new Color(0.92f, 0.88f, 0.78f), 0f, "CtfGolfClubhouse");
            foreach (float s in new[] { -1f, 1f })
            {
                var mast = GolfProp("Mast", center + new Vector3(s * 30f, GolfLawn - 0.01f, 56f), new Vector3(1.2f, 10.8f, 9f), Color.white, s * 20f, "CtfGolfPin");
                rig.AddSway(mast.transform, 18f, s);
            }

            Vector3 tee = center + new Vector3(0f, GolfLawn - 0.01f, -62f);
            GolfProp("BigTee", tee, new Vector3(6f, 6f, 6f), new Color(0.8f, 0.25f, 0.23f), 0f, "CtfGolfBigTee");
            var ball = GolfProp("BigBall", tee + Vector3.up * 5.6f, new Vector3(14f, 14f, 14f), Color.white, 0f, "CtfGolfBigBall");
            rig.AddSpin(ball.transform, 9f);

            var holes = new[] { new Vector2(-100f, -20f), new Vector2(105f, 25f), new Vector2(40f, -82f), new Vector2(-40f, 82f) };
            for (int i = 0; i < holes.Length; i++)
            {
                Vector3 at = center + new Vector3(holes[i].x, GolfCourseHeight(holes[i].x, holes[i].y) - 0.02f, holes[i].y);
                GolfProp("FarGreen", at, new Vector3(14f, 0.3f, 14f), GolfTurf, 0f, "CtfGolfFarGreen");
                var flag = GolfProp("FarPin", at + Vector3.up * 0.28f, new Vector3(0.4f, 3.6f, 3f), Color.white, i * 40f, "CtfGolfPin");
                rig.AddSway(flag.transform, 25f, i);
            }

            foreach (var (x, z) in new[] { (-92f, 46f), (92f, -46f), (46f, 68f), (-46f, -68f) })
            {
                var spray = GolfProp("Sprinkler", center + new Vector3(x, GolfCourseHeight(x, z) - 0.02f, z), new Vector3(20.2f, 4.6f, 0.6f), new Color(0.47f, 0.76f, 0.91f), x, "CtfGolfSprinkler");
                rig.AddSpin(spray.transform, 45f);
            }

            for (int i = 0; i < 2; i++)
            {
                var cart = GolfProp("PathCart", center + Vector3.up * GolfLawn, new Vector3(1.6f, 2.09f, 3.2f), Color.white, 0f, "CtfGolfCart");
                rig.AddPathCart(cart.transform, center + Vector3.up * (GolfLawn + 2.09f * 0.5f), 82f, 50f, 5f, i * 0.5f);
            }

            for (int i = 0; i < 6; i++)
            {
                var bird = GolfProp("Bird", center, new Vector3(2.2f, 0.28f, 1f), Color.white, 0f, "CtfGolfBird");
                float reach = 70f + i * 22f;
                rig.AddFlyer(bird.transform, center + new Vector3(i % 2 == 0 ? 30f : -40f, 26f + i * 3f, i % 3 * 18f), reach, (i % 2 == 0 ? 1f : -1f) * 7f / reach, i * 1.3f);
            }

            GolfTrees();
        }

        void GolfTrees()
        {
            var random = new System.Random(23);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            int placed = 0;
            for (int i = 0; i < 400 && placed < 90; i++)
            {
                bool near = placed < 30;
                float a = R(0f, Mathf.PI * 2f);
                float reach = near ? R(20f, 55f) : R(55f, 340f);
                float x = Mathf.Cos(a) * (size.x * 0.5f + reach), z = Mathf.Sin(a) * (size.y * 0.5f + reach);
                if (!GolfTreeRoom(x, z)) continue;
                float k = R(0.8f, 1.4f);
                Vector3 at = center + new Vector3(x, GolfCourseHeight(x, z) - 0.25f, z);
                if (placed % 3 == 2)
                    GolfProp("Poplar", at, new Vector3(3.6f * k, 12f * k, 3.6f * k), GolfHedge, R(0f, 360f), "CtfGolfPoplar");
                else
                    GolfProp("Tree", at, new Vector3(9f * k, 10f * k, 9f * k), GolfHedge, R(0f, 360f), "CtfGolfTree");
                placed++;
            }
        }

        static bool GolfTreeRoom(float x, float z)
        {
            if (Mathf.Abs(x) < 92f && Mathf.Abs(z) < 60f) return false;
            if (Mathf.Abs(x) < 40f && z > 40f && z < 90f) return false;
            if (Mathf.Abs(x) < 20f && z < -40f && z > -90f) return false;
            foreach (var p in GolfPonds)
                if (new Vector2(x - p.x, z - p.y).magnitude < p.z * 1.6f) return false;
            foreach (var (hx, hz) in new[] { (-100f, -20f), (105f, 25f), (40f, -82f), (-40f, 82f), (-92f, 46f), (92f, -46f), (46f, 68f), (-46f, -68f) })
                if (new Vector2(x - hx, z - hz).magnitude < 14f) return false;
            return true;
        }

        static float GolfSmooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        // H in the model's script
        static float GolfCourseHeight(float x, float z)
        {
            float dx = Mathf.Max(Mathf.Abs(x) - 70f, 0f), dz = Mathf.Max(Mathf.Abs(z) - 38f, 0f);
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d <= 0f) return 0.05f;
            float roll = 7f + 5f * Mathf.Sin(x * 0.017f + 1f) + 4f * Mathf.Sin(z * 0.021f + 2f) + 2.5f * Mathf.Sin((x + z) * 0.041f);
            float h = GolfLawn + GolfSmooth(45f, 240f, d) * roll + GolfSmooth(200f, 400f, d) * 18f;
            foreach (var p in GolfPonds)
            {
                float q = new Vector2(x - p.x, z - p.y).magnitude;
                if (q < p.z * 1.5f) h = -1.2f + (h + 1.2f) * GolfSmooth(p.z, p.z * 1.5f, q);
            }
            return h;
        }

        // looks only: no collider, left out without its model
        GameObject GolfProp(string name, Vector3 at, Vector3 box, Color colour, float yaw, string art)
        {
            var go = ArenaKit.Box(root, name, at + Vector3.up * box.y * 0.5f, box, colour, Quaternion.Euler(0f, yaw, 0f), collider: false, art: art);
            if (!ArenaKit.HasModel(art)) go.SetActive(false);
            return go;
        }

        void GolfAir()
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            at.AddComponent<Fx.DriftAtmosphere>().Within(500f).ClearToSky()
                .Configure(new Vector3(46f, -62f, 0f), new Color(1f, 0.93f, 0.78f), 1.55f, new Color(0.76f, 0.87f, 0.96f), 0.0016f,
                    new Color(0.42f, 0.7f, 0.98f), new Color(0.6f, 0.76f, 0.98f), new Color(0.82f, 0.87f, 0.76f), new Color(0.44f, 0.52f, 0.32f), 1.05f);
        }
    }
}
