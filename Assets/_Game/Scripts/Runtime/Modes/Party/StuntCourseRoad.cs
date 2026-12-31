using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Surfaces;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;
using Skin = CarParty.Modes.StuntCourseShape.Skin;

namespace CarParty.Modes
{
    /// <summary>Builds a worked-out course (<see cref="StuntCourse"/>) into the world as a <see cref="StuntTrack"/> the mode can race on:
    /// a mesh per piece, a collider per unbroken road, speed pads, gates, pylons, and the sea and islands under it.</summary>
    public static class StuntCourseRoad
    {
        const float SeaUnder = 34f, PylonEvery = 38f;
        /// <summary>Metres between two points of the line bots and standings go by.</summary>
        const float LineStep = 1f;

        static readonly Color Concrete = new(0.74f, 0.75f, 0.77f), Steel = new(0.24f, 0.29f, 0.38f), RailWhite = new(0.9f, 0.9f, 0.87f), Lamp = new(0.35f, 0.95f, 1f);

        // what each kind of piece is told by: its rails' tops, open ends and ribs
        static Color Accent(string name) => name switch
        {
            "jump" => new Color(1f, 0.48f, 0.08f),
            "loop" => new Color(0.95f, 0.16f, 0.2f),
            "helix" => new Color(0.55f, 0.28f, 0.95f),
            "tube" => new Color(0.05f, 0.62f, 0.9f),
            _ when System.Array.IndexOf(StuntPieceKit.ObstacleNames, name) >= 0 => new Color(0.96f, 0.08f, 0.46f),
            _ => new Color(1f, 0.76f, 0.1f),
        };

        struct Bake : IJobParallelFor
        {
            [ReadOnly] public NativeArray<EntityId> meshes;
            public void Execute(int i) => Physics.BakeMesh(meshes[i], false);
        }

        /// <summary>The seed's course with its start here, going +Z; null if no seed near it works out.</summary>
        public static StuntTrack Build(string name, Vector3 start, int seed)
        {
            var course = StuntAssembler.Build(seed);
            return course == null ? null : Build(name, start, course);
        }

        public static StuntTrack Build(string name, Vector3 start, StuntCourse course)
        {
            var track = new StuntTrack(name, start, Vector3.forward);
            var made = track.Root.gameObject.AddComponent<StuntCleanup>();
            var root = new GameObject("Course").transform;
            root.SetParent(track.Root, false);
            root.position = start;
            var paints = new Paints(made);

            var solids = new List<Mesh>();
            var solid = new StuntCourseShape.Builder(1);
            StuntSpot? end = null;
            foreach (var placed in course.Pieces)
            {
                var look = new StuntCourseShape.Builder(StuntCourseShape.Skins);
                if (placed.piece.HasGap)
                {
                    // a jump ends one unbroken road and starts the next, so its two sides go to two solids
                    var parts = Split(placed);
                    StuntCourseShape.Add(parts.before, look, solid, ref end);
                    solids.Add(solid.Make("StuntSolid", out _));
                    solid = new StuntCourseShape.Builder(1);
                    StuntCourseShape.Add(parts.after, look, solid, ref end);
                }
                else StuntCourseShape.Add(placed, look, solid, ref end);
                foreach (var hazard in placed.piece.Hazards) StuntHazardShape.Mark(look, placed, hazard);
                var mesh = look.Make("Stunt_" + placed.piece.Name, out var used);
                Show(root, "Piece_" + placed.piece.Name, mesh, made, paints.For(placed.piece.Name, used));
                foreach (var pad in placed.piece.Pads) AddPad(root, placed, pad, made);
                if (placed.piece.Hazards.Count == 0) continue;
                foreach (var hazard in placed.piece.Hazards)
                    StuntHazardShape.Stand(root, placed, hazard, track.Movers);
                track.Runs.Add(new StuntHazardRun(start + placed.joint.position, placed.joint.Turn * Vector3.forward, placed.piece.Length, placed.piece.Hazards));
            }
            solids.Add(solid.Make("StuntSolid", out _));
            Solidify(root, solids, made);

            FillLine(track, start, course);
            Gates(track, root, course);
            float sea = track.LowestY - start.y - SeaUnder;
            Pylons(root, course, sea, made, paints);
            Sea(root, course, sea, made);
            Air(root, course);
            DriveSurfaces.Forget();
            return track;
        }

        // the two sides of a jump as pieces of their own (one line, so their joints meet the neighbours' as before)
        static (StuntCourse.Placed before, StuntCourse.Placed after) Split(StuntCourse.Placed placed)
        {
            var whole = placed.piece;
            StuntPiece Part(System.Func<float, StuntSpot> at, float length) => new() { Name = whole.Name, Kind = whole.Kind, Step = whole.Step, At = at, Length = length };
            float gap = whole.Gap;
            var before = Part(whole.At, gap - StuntPieceKit.LipEnd);
            before.OpenEnd = true;
            var after = Part(u => whole.At(gap + u), whole.Length - gap);
            after.OpenStart = true;
            return (new StuntCourse.Placed(before, placed.joint, placed.along), new StuntCourse.Placed(after, placed.joint, placed.along + gap));
        }

        /// <summary>The look's materials, one set for all pieces of a colour.</summary>
        sealed class Paints
        {
            readonly StuntCleanup made;
            readonly Dictionary<Color, Material> caps = new();
            readonly Material[] shared = new Material[StuntCourseShape.Skins];

            public Paints(StuntCleanup made)
            {
                this.made = made;
                var look = StuntCourseLook.Instance;
                if (!look) Debug.LogError("[Stunt] Resources/StuntCourseLook is missing; plain colours instead.");
                shared[(int)Skin.Asphalt] = look && look.asphalt ? look.asphalt : ArenaKit.Lit(new Color(0.25f, 0.25f, 0.27f));
                shared[(int)Skin.Line] = look && look.line ? look.line : ArenaKit.Lit(Color.white);
                shared[(int)Skin.Kerb] = look && look.kerb ? look.kerb : ArenaKit.Lit(new Color(0.8f, 0.12f, 0.1f));
                shared[(int)Skin.Rail] = Painted(RailWhite, Fx.MapPaint.Kind.Paint);
                shared[(int)Skin.Shell] = Painted(Steel, Fx.MapPaint.Kind.Metal);
                shared[(int)Skin.Panel] = Painted(Concrete, Fx.MapPaint.Kind.Concrete);
                var glass = Own(ArenaKit.Fade(new Color(0.55f, 0.82f, 0.95f, 0.16f)));
                glass.SetFloat("_Cull", 0f);
                shared[(int)Skin.Glass] = glass;
                shared[(int)Skin.Glow] = Own(ArenaKit.Glow(Lamp, 2.2f));
            }

            Material Own(Material material)
            {
                made.Add(material);
                return material;
            }

            Material Painted(Color color, Fx.MapPaint.Kind kind)
            {
                var paint = Fx.MapPaint.Create(color, 0.3f, kind);
                return Own(paint ? paint : new Material(ArenaKit.Lit(color)));
            }

            public Material[] For(string piece, List<int> used)
            {
                var accent = Accent(piece);
                if (!caps.TryGetValue(accent, out var cap)) caps[accent] = cap = Painted(accent, Fx.MapPaint.Kind.Paint);
                var set = new Material[used.Count];
                for (int i = 0; i < set.Length; i++) set[i] = used[i] == (int)Skin.Cap ? cap : shared[used[i]];
                return set;
            }
        }

        static MeshRenderer Show(Transform parent, string name, Mesh mesh, StuntCleanup made, params Material[] with)
        {
            made.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var shown = go.AddComponent<MeshRenderer>();
            shown.sharedMaterials = with;
            return shown;
        }

        static void Solidify(Transform root, List<Mesh> solids, StuntCleanup made)
        {
            var ids = new NativeArray<EntityId>(solids.Count, Allocator.TempJob);
            for (int i = 0; i < solids.Count; i++) ids[i] = solids[i].GetEntityId();
            new Bake { meshes = ids }.Schedule(solids.Count, 1).Complete();
            ids.Dispose();
            var asphalt = DriveSurfaces.Registry ? DriveSurfaces.Registry.Find("Asphalt") : null;
            if (!asphalt) Debug.LogError("[Stunt] No drive surface named Asphalt.");
            for (int i = 0; i < solids.Count; i++)
            {
                made.Add(solids[i]);
                var go = new GameObject("RoadCollider_" + i);
                go.transform.SetParent(root, false);
                var collider = go.AddComponent<MeshCollider>();
                collider.sharedMesh = solids[i];
                go.AddComponent<StuntSurface>();
                StuntContacts.Add(collider);
                if (asphalt) DriveSurfaceTag.Set(go, asphalt);
            }
        }

        static void AddPad(Transform root, StuntCourse.Placed placed, StuntPiece.Pad pad, StuntCleanup made)
        {
            var spot = placed.At(pad.at);
            var go = new GameObject("BoostPad");
            go.transform.SetParent(root, false);
            go.transform.localPosition = spot.middle;
            go.transform.localRotation = Quaternion.LookRotation(spot.forward, spot.up);
            // the pad animates its own glow, and lets go of it
            var glow = ArenaKit.Glow(Lamp, 3f);
            var arrows = Show(root, "PadArrows", StuntCourseShape.PadArrows(placed, pad), made, glow);
            arrows.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<StuntBoostPad>().Configure(StuntPieceKit.Half * 2f, pad.length, new Renderer[] { arrows }, glow, pad.speed);
        }

        // cars put back stand level and four abreast, their wheels on the road and nothing coming at them
        static bool HasRoom(StuntPiece piece, in StuntSpot spot, float u)
        {
            const float wide = 4.7f, step = 0.15f;
            if (spot.up.y < 0.995f) return false;
            for (int side = -1; side <= 1; side += 2)
                if (Mathf.Abs(spot.On(side * wide, out _).y - spot.middle.y) > step) return false;
            foreach (var hazard in piece.Hazards)
                if (Mathf.Abs(u - hazard.U) < (hazard.Kind == StuntHazard.Sort.Arm ? StuntHazard.ArmLong : hazard.Kind == StuntHazard.Sort.Door ? hazard.Size : 2f) + 4f) return false;
            return true;
        }

        static void FillLine(StuntTrack track, Vector3 start, StuntCourse course)
        {
            foreach (var placed in course.Pieces)
            {
                float lowest = float.MaxValue;
                foreach (var (from, to) in placed.piece.Stretches())
                {
                    int count = Mathf.CeilToInt((to - from) / LineStep);
                    // a piece's first point is the last one's end
                    for (int i = from == 0f && track.Line.Count > 0 ? 1 : 0; i <= count; i++)
                    {
                        float u = Mathf.Lerp(from, to, i / (float)count);
                        var spot = placed.At(u);
                        Vector3 p = start + spot.middle;
                        track.Line.Add(p);
                        track.LineUp.Add(spot.up);
                        track.LineRoom.Add(HasRoom(placed.piece, spot, u));
                        track.LineSpeed.Add(placed.piece.Limit(u));
                        lowest = Mathf.Min(lowest, p.y);
                    }
                }
                track.LowestY = Mathf.Min(track.LowestY, lowest);
                var end = placed.joint.Then(placed.piece.Exit);
                track.Checkpoints.Add(new StuntTrack.Checkpoint
                {
                    position = start + end.position + Vector3.up * 0.6f, rotation = end.Turn, lineIndex = track.Line.Count - 1, minY = lowest,
                });
            }
        }

        // the race tracks' own arches: chequers over start and finish, a lit portal over the rest
        static void Gates(StuntTrack track, Transform root, StuntCourse course)
        {
            var look = RaceGateLook.Instance;
            const float leg = StuntPieceKit.Half + 0.75f;
            Physics.SyncTransforms();
            for (int c = 0; c < track.Checkpoints.Count; c++)
            {
                var at = track.Checkpoints[c];
                Vector3 place = at.position - Vector3.up * 0.6f;
                bool start = c == 0, finish = c == track.Checkpoints.Count - 1;
                if (start) place += at.rotation * Vector3.forward * 29f;
                // no arch where the next piece flies or loops off at once: the finish and every other joint are flat
                var gate = new GameObject(start ? "StartGate" : finish ? "FinishGate" : "CheckpointGate").transform;
                gate.SetParent(root, false);
                gate.SetPositionAndRotation(place, at.rotation);
                track.Lights.Add(RaceGateKit.Arch(gate, start || finish ? 0 : c, leg, leg));
                track.Gates.Add(gate.GetComponent<GateOpening>());
                if ((start || finish) && look && look.paint) RaceGateKit.StartPaint(root, gate, StuntPieceKit.Half - 0.95f, StuntPieceKit.Half - 0.95f, new List<Transform>());
            }
        }

        static void Pylons(Transform root, StuntCourse course, float sea, StuntCleanup made, Paints paints)
        {
            var look = new StuntCourseShape.Builder(StuntCourseShape.Skins);
            float since = PylonEvery;
            foreach (var placed in course.Pieces)
                foreach (var (from, to) in placed.piece.Stretches())
                    for (float u = from + 2f; u < to - 2f; u += 2f)
                    {
                        since += 2f;
                        var spot = placed.At(u);
                        float along = u;
                        if (placed.piece.Hazards.Exists(h => h.Kind == StuntHazard.Sort.Door && Mathf.Abs(h.U - along) < h.Size + 2f)) continue;
                        if (since < PylonEvery || spot.up.y < 0.93f || spot.curl > 0f && spot.curl < 0.9f) continue;
                        Vector3 top = spot.middle - spot.up * (spot.curl > 0f ? 0.4f : 1.45f);
                        if (Blocked(course, top, placed.along + u)) continue;
                        StuntCourseShape.Pylon(look, top, sea - 6f, spot.forward);
                        since = 0f;
                    }
            var mesh = look.Make("StuntPylons", out var used);
            Show(root, "Pylons", mesh, made, paints.For("pylon", used));
        }

        // other road under it that a pylon would stand in
        static bool Blocked(StuntCourse course, Vector3 top, float along)
        {
            foreach (var c in course.Room)
            {
                if (c.low > top.y || Mathf.Abs(c.along - along) < 14f) continue;
                float dx = c.x - top.x, dz = c.z - top.z, apart = c.radius + 2f;
                if (dx * dx + dz * dz < apart * apart) return true;
            }
            return false;
        }

        static void Sea(Transform root, StuntCourse course, float sea, StuntCleanup made)
        {
            var look = StuntCourseLook.Instance;
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            foreach (var c in course.Room)
            {
                min = Vector3.Min(min, new Vector3(c.x, 0f, c.z));
                max = Vector3.Max(max, new Vector3(c.x, 0f, c.z));
            }
            Vector3 middle = (min + max) * 0.5f;
            const float far = 2400f;
            var mesh = new Mesh { name = "StuntSea" };
            mesh.vertices = new[] { new Vector3(-far, 0f, -far), new Vector3(-far, 0f, far), new Vector3(far, 0f, far), new Vector3(far, 0f, -far) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            // Map Water: red is foam, green flow, blue swell
            mesh.colors = new[] { Color.black, Color.black, Color.black, Color.black };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, far), new Vector2(far, far), new Vector2(far, 0f) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            var water = Show(root, "Sea", mesh, made, look && look.water ? look.water : ArenaKit.Lit(new Color(0.08f, 0.36f, 0.52f)));
            water.transform.localPosition = new Vector3(middle.x, sea, middle.z);
            water.shadowCastingMode = ShadowCastingMode.Off;
            water.gameObject.AddComponent<Fx.MapBackdrop>();
            if (look) Islands(root, course, look, sea, min, max);
        }

        // rocks with pines standing out of the sea, clear of all road
        static void Islands(Transform root, StuntCourse course, StuntCourseLook look, float sea, Vector3 min, Vector3 max)
        {
            if (look.rocks == null || look.rocks.Length == 0) return;
            var dice = new System.Random(course.Seed ^ 0x5EA);
            float Between(float a, float b) => a + (float)dice.NextDouble() * (b - a);
            int stood = 0;
            for (int tries = 0; tries < 160 && stood < 26; tries++)
            {
                float x = Between(min.x - 160f, max.x + 160f), z = Between(min.z - 160f, max.z + 160f);
                float wide = Between(20f, 42f), tall = Between(12f, 40f);
                bool clear = true;
                foreach (var c in course.Room)
                {
                    float dx = c.x - x, dz = c.z - z, apart = c.radius + wide + 5f;
                    if (dx * dx + dz * dz >= apart * apart) continue;
                    clear = false;
                    break;
                }
                if (!clear) continue;
                stood++;
                var rock = Object.Instantiate(look.rocks[dice.Next(look.rocks.Length)], root, false);
                rock.name = "Island";
                rock.transform.localRotation = Quaternion.Euler(0f, Between(0f, 360f), 0f);
                Fit(rock, new Vector3(x, sea - tall * 0.35f, z), wide, tall * 1.35f, out float top);
                if (look.trees == null || look.trees.Length == 0) continue;
                for (int k = dice.Next(3, 7); k > 0; k--)
                {
                    float a = Between(0f, Mathf.PI * 2f), r = Between(0f, wide * 0.42f);
                    Vector3 from = root.TransformPoint(new Vector3(x + Mathf.Cos(a) * r, top + 2f, z + Mathf.Sin(a) * r));
                    if (!Ground(rock, from, out Vector3 stand)) continue;
                    var tree = Object.Instantiate(look.trees[dice.Next(look.trees.Length)], root, false);
                    tree.name = "IslandPine";
                    tree.transform.SetPositionAndRotation(stand - Vector3.up * 0.4f, Quaternion.Euler(0f, Between(0f, 360f), 0f));
                    // the pines are modelled a metre tall
                    tree.transform.localScale = Vector3.one * Between(8f, 14f);
                }
            }
        }

        // scaled to be this wide (half) and tall with its foot at a place in the root's space
        static void Fit(GameObject thing, Vector3 foot, float wide, float tall, out float top)
        {
            var bounds = new Bounds();
            bool any = false;
            foreach (var filter in thing.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.sharedMesh) continue;
                var b = filter.sharedMesh.bounds;
                if (any) bounds.Encapsulate(b);
                else bounds = b;
                any = true;
            }
            // corner to corner, and about its own middle: some rocks are modelled well off their pivot
            var size = Vector3.Max(bounds.size, Vector3.one * 0.01f);
            float across = wide * 2f / new Vector2(size.x, size.z).magnitude, up = tall / size.y;
            thing.transform.localScale = new Vector3(across, up, across);
            thing.transform.localPosition = foot - thing.transform.localRotation * new Vector3(bounds.center.x * across, bounds.min.y * up, bounds.center.z * across);
            top = foot.y + tall;
        }

        // the highest point of a rock's mesh under a place (it has no collider)
        static bool Ground(GameObject rock, Vector3 from, out Vector3 hit)
        {
            hit = default;
            float best = float.MinValue;
            var filter = rock.GetComponentInChildren<MeshFilter>();
            if (!filter || !filter.sharedMesh || !filter.sharedMesh.isReadable) return false;
            var points = filter.sharedMesh.vertices;
            var corners = filter.sharedMesh.triangles;
            var toWorld = filter.transform.localToWorldMatrix;
            for (int i = 0; i < points.Length; i++) points[i] = toWorld.MultiplyPoint3x4(points[i]);
            for (int i = 0; i < corners.Length; i += 3)
            {
                Vector3 a = points[corners[i]], b = points[corners[i + 1]], c = points[corners[i + 2]];
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(d) < 1e-6f) continue;
                float u = ((b.z - c.z) * (from.x - c.x) + (c.x - b.x) * (from.z - c.z)) / d, v = ((c.z - a.z) * (from.x - c.x) + (a.x - c.x) * (from.z - c.z)) / d;
                if (u < 0f || v < 0f || u + v > 1f) continue;
                best = Mathf.Max(best, u * a.y + v * b.y + (1f - u - v) * c.y);
            }
            if (best == float.MinValue) return false;
            hit = new Vector3(from.x, best, from.z);
            return true;
        }

        static void Air(Transform root, StuntCourse course)
        {
            Vector3 middle = Vector3.zero;
            foreach (var c in course.Room) middle += new Vector3(c.x, c.low, c.z) / course.Room.Count;
            float radius = 0f;
            foreach (var c in course.Room) radius = Mathf.Max(radius, Vector3.Distance(middle, new Vector3(c.x, c.low, c.z)));
            var air = new GameObject("Sky");
            air.transform.SetParent(root, false);
            air.transform.localPosition = middle;
            air.AddComponent<Fx.DriftAtmosphere>()
                .Within(radius + 200f)
                .ClearToSky()
                .Sky(Fx.SkyStyle.Day)
                .Configure(new Vector3(47f, -35f, 0f), new Color(1f, 0.95f, 0.86f), 1.6f, new Color(0.7f, 0.85f, 0.96f), 0.0011f,
                    new Color(0.36f, 0.63f, 0.95f), new Color(0.52f, 0.7f, 0.98f), new Color(0.85f, 0.87f, 0.9f), new Color(0.42f, 0.52f, 0.6f), 1f);
        }
    }
}
