using System.Collections.Generic;
using CarParty.Core;
using CarParty.Impact;
using CarParty.Localization;
using CarParty.Modes;
using CarParty.Surfaces;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.TrackGen.Game
{
    /// <summary>Builds the lobby's infield inside a generated circuit: pits, workshop, tyre bay, showroom, drift park, spawns.</summary>
    [DisallowMultipleComponent]
    public class TrackLobbySetup : MonoBehaviour, ITrackBuildStep
    {
        const string InfieldRootName = "LobbyInfield";
        // the pit garage: the race tracks' bays (GV_PitGarageLobby, 12 m, emptied) two cars to a bay, a stair tower at each
        // end. Its front's middle (infield frame) faces the lane (-z), the bays run in towards +z
        const int PitGarages = 4, CarsPerGarage = 2, LobbySpots = PitGarages * CarsPerGarage;
        const float PitBayWidth = 12f, PitDepth = 20f, PitFloor = 0.05f;
        static readonly Vector3 PitAt = new(-13f, 0f, -3f);
        // the cars' spots in a bay (bay frame), where GV_PitGarageLobby paints its two boxes
        static readonly float[] SpotX = { -2.4f, 1.3f };
        const float SpotZ = 6f;

        [Header("Materials")]
        [SerializeField] Material concreteMaterial;
        [SerializeField] Material driftAsphaltMaterial;
        [SerializeField] Material pavingMaterial;
        [SerializeField] Material showroomTileMaterial;
        [SerializeField] Material glassMaterial;
        [SerializeField] Material glowMaterial;
        [SerializeField] Material paintWhiteMaterial;
        [SerializeField] Material paintYellowMaterial;
        [SerializeField] Material paintRedMaterial;
        [SerializeField] Material paintGreenMaterial;
        [SerializeField] Material paintDarkMaterial;

        [Header("Workshop Prefabs")]
        [SerializeField] GameObject[] workshopStructures;
        [SerializeField] GameObject[] workshopRoofOccluders;
        [SerializeField] GameObject workshopConduit;
        [SerializeField] GameObject workshopBoundaryFront;
        [SerializeField] GameObject workshopBoundaryRear;
        [SerializeField] GameObject workshopOfficeEnd;
        [SerializeField] GameObject workshopStorageEnd;
        [Tooltip("GV_PitGarageLobby: one bay of the race tracks' pit, emptied for two cars.")]
        [SerializeField] GameObject pitGarage;
        [Tooltip("GV_PitEnd: closes the row, a stair tower outside.")]
        [SerializeField] GameObject pitGarageEnd;

        [Header("Pit & Drift Props")]
        [SerializeField] GameObject conePrefab;
        [SerializeField] GameObject tireBarrierPrefab;
        [SerializeField] GameObject floodlightPrefab;
        [SerializeField] GameObject serviceTentPrefab;
        [SerializeField] GameObject flagBannerPrefab;
        [SerializeField] GameObject toolChestPrefab;
        [SerializeField] GameObject tireRackPrefab;
        [SerializeField] GameObject sponsorBarrierPrefab;
        [SerializeField] GameObject grandstandPrefab;
        [SerializeField] GameObject containerPrefab;
        [SerializeField] GameObject eventDisplayPrefab;
        [SerializeField] GameObject crowdFencePrefab;
        [SerializeField] GameObject generatorPrefab;
        [SerializeField] GameObject floorJackPrefab;
        [SerializeField] GameObject spareWheelPrefab;
        [SerializeField] GameObject oilDrumPrefab;
        [SerializeField] GameObject cargoCratePrefab;
        [SerializeField] GameObject flightCasePrefab;
        [SerializeField] GameObject palletPrefab;
        [SerializeField] GameObject spectatorStandingPrefab;
        [SerializeField] GameObject spectatorCheeringPrefab;

        public void OnTrackBuilt(TrackGenerator generator, TrackBuildResult result, IReadOnlyList<GameObject> roadChunks)
        {
            TagTrackPhysics(result);

            var generated = generator.transform.Find(TrackGenerator.GeneratedRootName);
            if (!generated) return;
            var old = generated.Find(InfieldRootName);
            if (old) Remove(old.gameObject);

            var root = new GameObject(InfieldRootName).transform;
            root.SetParent(generated, false);

            var asphaltSurface = FindDriveSurface("Asphalt");

            BuildPaddockAndDriftPads(root, asphaltSurface);
            foreach (float side in new[] { -1f, 1f }) BuildPitMouth(root, result.samples, side, asphaltSurface);
            BuildPitLane(root, generator.Venue);
            BuildPitAndDriftMarkings(root);
            BuildPitGarage(root, asphaltSurface);
            BuildTireBay(root, new Vector3(21f, 0f, 1f));
            BuildProps(root);
            var spawns = BuildSpawns(root);
            BuildMapLinks(root, spawns);
            BuildLapCircuit(root, generator, result.race);
        }

        static void TagTrackPhysics(TrackBuildResult result)
        {
            foreach (var (piece, type) in result.barriers)
                ImpactSurfaceTag.Set(piece, type switch
                {
                    BarrierType.TyreWall => ImpactSurface.Rubber,
                    BarrierType.Armco => ImpactSurface.MetalBarrier,
                    _ => ImpactSurface.Concrete,
                });

            foreach (var bridge in result.bridges) ImpactSurfaceTag.Set(bridge, ImpactSurface.Concrete);
            foreach (var (thing, kind) in result.loose)
            {
                ImpactSurfaceTag.Set(thing, kind == LooseKind.Cone ? ImpactSurface.Plastic : ImpactSurface.Rubber);
                if (!thing.GetComponent<LightProp>()) thing.AddComponent<LightProp>();
            }
            if (result.loose.Count > 0)
            {
                var debris = result.loose[0].thing.transform.parent;
                if (debris && !debris.GetComponent<TrackRoundReset>()) debris.gameObject.AddComponent<TrackRoundReset>();
            }
        }

        void BuildPaddockAndDriftPads(Transform root, DriveSurface asphaltSurface)
        {
            var pads = new GameObject("Pads").transform;
            pads.SetParent(root, false);

            // pit lane and paddock slab, flush with the south straight's north edge (x -86..86, z -28.5..22)
            CreateGroundSlab(pads, "PitPaddockPad", new Vector3(0f, 0f, -3.25f), new Vector2(172f, 50.5f), 0.25f,
                concreteMaterial, asphaltSurface, tileMeters: 4f);

            // drift park, 64 x 64 m (x 26..90, z -6..58)
            CreateGroundSlab(pads, "DriftParkPad", new Vector3(58f, 0.01f, 26f), new Vector2(64f, 64f), 0.25f,
                driftAsphaltMaterial ? driftAsphaltMaterial : concreteMaterial, asphaltSurface, tileMeters: 4f);

            // west paddock plaza (x -76..-29, z 1..21)
            CreateGroundSlab(pads, "WestPaddockPlaza", new Vector3(-52.5f, 0.012f, 11f), new Vector2(47f, 20f), 0.25f,
                pavingMaterial ? pavingMaterial : concreteMaterial, asphaltSurface, tileMeters: 4f);
        }

        // the pit lane beside the start straight (z -36): its wall, and how far either side of the start line things lie
        const float RoadEdge = -28.5f, WallZ = -26f, LaneZ = -17f, LaneOuter = -9.2f;
        const float WallEnd = 45f, GantryAt = 46f, MouthInner = 50f, MouthOuter = 86f;
        static readonly Color PaintWhite = new(0.922f, 0.922f, 0.902f), PaintRed = new(0.84f, 0.16f, 0.16f), PaintYellow = new(0.96f, 0.78f, 0.14f),
            SignNavy = new(0.086f, 0.118f, 0.18f);

        void BuildPitLane(Transform root, TrackVenue venue)
        {
            var pit = new GameObject("PitLane").transform;
            pit.SetParent(root, false);

            const float wallH = 1.15f, wallT = 0.55f, step = 6f;
            int pieces = Mathf.RoundToInt(WallEnd * 2f / step);
            for (int k = 0; k < pieces; k++)
            {
                float cx = -WallEnd + (k + 0.5f) * step;
                var seg = Box(pit, $"PitWall_{k + 1:00}", new Vector3(cx, wallH * 0.5f, WallZ), new Vector3(step, wallH, wallT), concreteMaterial, collider: true);
                ImpactSurfaceTag.Set(seg, ImpactSurface.Concrete);
                Box(pit, $"PitWallCap_{k + 1:00}", new Vector3(cx, wallH + 0.06f, WallZ), new Vector3(step, 0.12f, wallT + 0.04f),
                    k % 2 == 0 ? paintRedMaterial : paintWhiteMaterial, collider: false);
            }
            // the wall's bare ends, where a late turn-in lands
            if (tireBarrierPrefab)
                foreach (float side in new[] { -1f, 1f })
                    PlaceProp(pit, tireBarrierPrefab, new Vector3(side * (WallEnd + 0.9f), 0f, WallZ), 90f, loose: false);

            // the race tracks' own pit pieces
            if (venue != null && venue.pit.gantry)
            {
                PitGantry(pit, venue.pit.gantry, "PitEntryGantry", -GantryAt, "PIT");
                PitGantry(pit, venue.pit.gantry, "PitExitGantry", GantryAt, "EXIT");
            }
            if (venue != null && venue.pit.wallStand)
                foreach (float x in new[] { -33f, -12f, 12f, 33f })
                {
                    var stand = Instantiate(venue.pit.wallStand, pit);
                    stand.name = "PitWallStand";
                    stand.transform.SetLocalPositionAndRotation(new Vector3(x, 0f, WallZ + 1.75f), Quaternion.Euler(0f, 180f, 0f));
                    var box = stand.AddComponent<BoxCollider>();
                    box.center = new Vector3(0f, 1.45f, 0.05f);
                    box.size = new Vector3(3.8f, 2.9f, 2.6f);
                    ImpactSurfaceTag.Set(stand, ImpactSurface.MetalBarrier);
                }

            // told before the lane opens: a board on the outside of the way in
            var board = new GameObject("PitBoard").transform;
            board.SetParent(pit, false);
            board.localPosition = new Vector3(-82f, 0f, -20f);
            Box(board, "Post", new Vector3(0f, 1.6f, 0f), new Vector3(0.4f, 3.2f, 0.4f), paintDarkMaterial, collider: true);
            Box(board, "Panel", new Vector3(0f, 4.1f, 0f), new Vector3(0.3f, 2f, 4.4f), paintDarkMaterial, collider: false);
            Box(board, "Trim", new Vector3(-0.02f, 3.02f, 0f), new Vector3(0.34f, 0.2f, 4.4f), paintYellowMaterial, collider: false);
            RaceGateKit.Word(board, "Word", new Vector3(-0.18f, 4.15f, 0f), Quaternion.Euler(0f, 90f, 0f), "PIT", 1.3f, PaintWhite);
        }

        /// <summary>Paves the track's sloping verge between the road's own edge and the paddock slab, so the way in and out is level.</summary>
        void BuildPitMouth(Transform root, TrackSample[] samples, float side, DriveSurface surface)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            foreach (var sample in samples)
            {
                Vector3 edge = sample.PointAt(-sample.widthLeft);
                // the start straight only, beside the slab
                if (edge.x * side < WallEnd || edge.x * side > MouthOuter + 4f || edge.z > 0f) continue;
                edge.x = Mathf.Clamp(edge.x, -MouthOuter, MouthOuter); // the sample past the slab's end closes it there
                vertices.Add(new Vector3(edge.x, 0f, Mathf.Min(edge.z, RoadEdge) - 0.02f));
                vertices.Add(new Vector3(edge.x, 0f, RoadEdge));
            }
            if (vertices.Count < 4) return;
            var rows = new List<(Vector3 road, Vector3 pad)>();
            for (int i = 0; i < vertices.Count; i += 2) rows.Add((vertices[i], vertices[i + 1]));
            rows.Sort((a, b) => a.road.x.CompareTo(b.road.x));
            vertices.Clear();
            var triangles = new List<int>();
            foreach (var (road, pad) in rows)
            {
                int k = vertices.Count;
                vertices.Add(road);
                vertices.Add(pad);
                uvs.Add(new Vector2(road.x, road.z));
                uvs.Add(new Vector2(pad.x, pad.z));
                if (k > 0) triangles.AddRange(new[] { k - 2, k - 1, k + 1, k - 2, k + 1, k });
            }

            var mesh = new Mesh { name = "PitMouth_Mesh" };
            if (!Application.isPlaying) mesh.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(side < 0f ? "PitMouth_In" : "PitMouth_Out");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            if (concreteMaterial) renderer.sharedMaterial = concreteMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            if (surface) DriveSurfaceTag.Set(go, surface);
        }

        static void PitGantry(Transform parent, GameObject prefab, string name, float x, string word)
        {
            var gantry = Instantiate(prefab, parent);
            gantry.name = name;
            // its face towards the cars coming down the lane (+x)
            gantry.transform.SetLocalPositionAndRotation(new Vector3(x, 0f, LaneZ), Quaternion.Euler(0f, -90f, 0f));
            foreach (float side in new[] { -8f, 8f })
            {
                var box = gantry.AddComponent<BoxCollider>();
                box.center = new Vector3(side, 3f, 0f);
                box.size = new Vector3(0.9f, 6f, 0.9f);
            }
            ImpactSurfaceTag.Set(gantry, ImpactSurface.MetalBarrier);
            RaceGateKit.Word(gantry.transform, "Word", new Vector3(0f, 6.72f, 0.82f), Quaternion.Euler(0f, 180f, 0f), word, 0.75f, SignNavy);
        }

        /// <summary>The lane's outer edge, <paramref name="x"/> metres from the start line: off the road's edge, swinging out to the lane's full width.</summary>
        static float MouthEdge(float x)
        {
            float t = Mathf.Clamp01((MouthOuter - Mathf.Abs(x)) / (MouthOuter - MouthInner));
            return Mathf.Lerp(RoadEdge + 0.3f, LaneOuter, t * t * (3f - 2f * t));
        }

        /// <summary>Painted ways in and out: kerbed outer edge, hatched point before the wall, arrows; mirrored at the exit.</summary>
        static void BuildPitPaint(Transform root)
        {
            var paint = new List<(Vector3, Vector3, Vector3, Vector3, Color)>();
            void Line(Vector2 from, Vector2 to, float wide, Color colour)
            {
                Vector2 side = Vector2.Perpendicular((to - from).normalized) * (wide * 0.5f);
                Vector3 P(Vector2 v) => new(v.x, 0f, v.y);
                paint.Add((P(from + side), P(to + side), P(to - side), P(from - side), colour));
            }

            foreach (float side in new[] { -1f, 1f })
            {
                // kerb round the outside, 1.5 m blocks, a white line along its lane side
                const float block = 1.5f, kerb = 1.1f;
                float x = MouthOuter - 1f;
                for (int k = 0; x > MouthInner; k++)
                {
                    // blocks of one length along the curve, not along x
                    float slope = (MouthEdge(x - 0.1f) - MouthEdge(x + 0.1f)) / 0.2f;
                    float next = Mathf.Max(MouthInner, x - block / Mathf.Sqrt(1f + slope * slope));
                    Vector2 a = new(x * side, MouthEdge(x)), b = new(next * side, MouthEdge(next));
                    Vector2 outA = Outwards(x, side), outB = Outwards(next, side);
                    Vector2 inA = a + outA * 0.125f, inB = b + outB * 0.125f; // beside the line, not under it
                    outA = inA + outA * kerb;
                    outB = inB + outB * kerb;
                    paint.Add((new(inA.x, 0f, inA.y), new(inB.x, 0f, inB.y), new(outB.x, 0f, outB.y), new(outA.x, 0f, outA.y),
                        k % 2 == 0 ? PaintRed : PaintWhite));
                    Line(a, b, 0.25f, PaintWhite);
                    x = next;
                }
                Line(new Vector2(MouthInner * side, LaneOuter), new Vector2((GantryAt + 0.5f) * side, LaneOuter), 0.25f, PaintWhite);

                // the point between road and lane, hatched: not for driving
                const float tip = 66f, foot = WallEnd + 2f;
                float top = WallZ + 0.6f, bottom = RoadEdge + 0.35f;
                float TopAt(float at) => Mathf.Lerp(top, bottom, Mathf.InverseLerp(foot, tip, at));
                Line(new Vector2(tip * side, bottom), new Vector2(foot * side, top), 0.25f, PaintWhite);
                for (float at = foot + 1.2f; at < tip - 4f; at += 2.4f)
                {
                    float lean = (TopAt(at) - bottom) * 0.8f;
                    Line(new Vector2(at * side, bottom), new Vector2((at + lean) * side, TopAt(at + lean)), 0.45f, PaintWhite);
                }

                // across the lane under the gantry: from here it is the pit
                Line(new Vector2(GantryAt * side, WallZ + 0.8f), new Vector2(GantryAt * side, LaneOuter), 0.4f, side < 0f ? PaintYellow : PaintWhite);
            }

            // arrows the way the lane is driven, bending with it
            foreach (var (at, yaw) in new[] { (new Vector2(-66f, -22.5f), 24f), (new Vector2(-55f, -18f), 14f), (new Vector2(55f, -18f), -14f), (new Vector2(66f, -22.5f), -24f) })
                Arrow(paint, at, yaw);
            RaceGateKit.RoadPaint(root, "PitPaint", paint);
        }

        static Vector2 Outwards(float x, float side)
        {
            float slope = (MouthEdge(x + 0.1f) - MouthEdge(x - 0.1f)) / 0.2f;
            return new Vector2(-slope * side, 1f).normalized;
        }

        /// <summary>A painted arrow pointing +x, turned by <paramref name="yaw"/> degrees towards the paddock.</summary>
        static void Arrow(List<(Vector3, Vector3, Vector3, Vector3, Color)> paint, Vector2 at, float yaw)
        {
            Vector2 ahead = new(Mathf.Cos(yaw * Mathf.Deg2Rad), Mathf.Sin(yaw * Mathf.Deg2Rad)), left = Vector2.Perpendicular(ahead);
            Vector3 P(float along, float across)
            {
                Vector2 p = at + ahead * along + left * across;
                return new Vector3(p.x, 0f, p.y);
            }
            paint.Add((P(-2.4f, 0.3f), P(0.6f, 0.3f), P(0.6f, -0.3f), P(-2.4f, -0.3f), PaintWhite));
            paint.Add((P(0.6f, 1f), P(2.4f, 0f), P(0.6f, -1f), P(0.6f, -1f), PaintWhite)); // a triangle: its last corner twice
        }

        void BuildPitAndDriftMarkings(Transform root)
        {
            var markings = new GameObject("Markings").transform;
            markings.SetParent(root, false);

            for (float x = -42f; x <= 42f; x += 6f)
                Strip(markings, "PitDash", new Vector3(x, 0.02f, LaneZ), new Vector3(3.4f, 0.01f, 0.24f), 0f, paintYellowMaterial);

            // hazard band along the garage's lip
            int hazards = Mathf.FloorToInt(PitGarages * PitBayWidth);
            for (int k = 0; k < hazards; k++)
                Strip(markings, $"BayHazard_{k:00}", new Vector3(PitAt.x - (hazards - 1) * 0.5f + k * 1f, 0.02f, PitAt.z - 1.1f),
                    new Vector3(0.55f, 0.01f, 0.5f), 0f, k % 2 == 0 ? paintYellowMaterial : paintDarkMaterial);

            // the plaza's kerb stops short of the garage's west tower
            for (int k = 0; k < 17; k++)
                Strip(markings, $"WestKerb_{k:00}", new Vector3(-75f + k * 2f, 0.024f, 0.75f),
                    new Vector3(1.96f, 0.02f, 0.45f), 0f, k % 2 == 0 ? paintRedMaterial : paintWhiteMaterial);
            foreach (float bx in new[] { -50f, -62f })
            {
                Strip(markings, $"TeamBayN_{bx:0}", new Vector3(bx, 0.026f, 10.6f), new Vector3(7.6f, 0.01f, 0.16f), 0f, paintWhiteMaterial);
                Strip(markings, $"TeamBayW_{bx:0}", new Vector3(bx - 3.8f, 0.026f, 6.8f), new Vector3(0.16f, 0.01f, 7.6f), 0f, paintWhiteMaterial);
                Strip(markings, $"TeamBayE_{bx:0}", new Vector3(bx + 3.8f, 0.026f, 6.8f), new Vector3(0.16f, 0.01f, 7.6f), 0f, paintWhiteMaterial);
            }

            for (int i = 0; i < 3; i++)
            {
                float cz = -7.4f + i * 1.5f;
                Strip(markings, $"TireApproachL_{i + 1}", new Vector3(20.42f, 0.022f, cz), new Vector3(1.45f, 0.01f, 0.26f), -35f, paintYellowMaterial);
                Strip(markings, $"TireApproachR_{i + 1}", new Vector3(21.58f, 0.022f, cz), new Vector3(1.45f, 0.01f, 0.26f), 35f, paintYellowMaterial);
            }

            BuildDriftRing(markings, "DriftRing_South", new Vector3(58f, 0.025f, 12f), 9.5f);
            BuildDriftRing(markings, "DriftRing_North", new Vector3(58f, 0.025f, 40f), 9.5f);

            for (int i = 0; i < 3; i++)
                Strip(markings, $"DriftArrow_{i + 1}", new Vector3(28f + i * 3.5f, 0.025f, 1f),
                    new Vector3(1.6f, 0.01f, 2.2f), 0f, paintYellowMaterial);
        }

        void BuildDriftRing(Transform parent, string name, Vector3 center, float radius)
        {
            var ring = new GameObject(name).transform;
            ring.SetParent(parent, false);
            ring.localPosition = center;

            const int segments = 32;
            float outerR = radius + 3.2f;
            float innerR = radius - 3.0f;
            float segAngle = 360f / segments;
            for (int i = 0; i < segments; i++)
            {
                float rad = (i + 0.5f) * segAngle * Mathf.Deg2Rad;
                float yaw = -(i + 0.5f) * segAngle;
                Vector3 dir = new(Mathf.Cos(rad), 0f, Mathf.Sin(rad));

                float kerbLen = 2f * Mathf.PI * (outerR + 0.45f) / segments + 0.06f;
                Strip(ring, $"Kerb_{i:00}", dir * (outerR + 0.45f), new Vector3(0.85f, 0.03f, kerbLen), yaw,
                    i % 2 == 0 ? paintRedMaterial : paintWhiteMaterial);

                float outLen = 2f * Mathf.PI * outerR / segments + 0.04f;
                Strip(ring, $"OutLine_{i:00}", dir * outerR, new Vector3(0.22f, 0.015f, outLen), yaw, paintWhiteMaterial);

                float inLen = 2f * Mathf.PI * innerR / segments + 0.04f;
                Strip(ring, $"InLine_{i:00}", dir * innerR, new Vector3(0.20f, 0.015f, inLen), yaw, paintWhiteMaterial);

                if (i % 2 == 0)
                {
                    float midLen = 2f * Mathf.PI * radius / segments * 0.72f;
                    Strip(ring, $"MidDash_{i:00}", dir * radius, new Vector3(0.18f, 0.015f, midLen), yaw, paintYellowMaterial);
                }
            }
        }

        // the pit garage: the race tracks' own bays in a row, two cars to each, the room spawning in their boxes nose out.
        // The models carry no colliders: the floor, the walls on the bay lines, the racks and the end towers get boxes here
        void BuildPitGarage(Transform root, DriveSurface asphaltSurface)
        {
            if (!pitGarage) return;
            var hall = new GameObject("PitGarage").transform;
            hall.SetParent(root, false);
            hall.localPosition = PitAt;
            // the models face +z; here the lane is -z
            var facing = Quaternion.Euler(0f, 180f, 0f);
            float half = PitGarages * PitBayWidth * 0.5f;

            GameObject Place(GameObject prefab, string name, float x, Vector3 scale)
            {
                var go = Instantiate(prefab, hall, false);
                go.name = name;
                go.transform.SetLocalPositionAndRotation(new Vector3(x, 0f, 0f), facing);
                go.transform.localScale = scale;
                return go;
            }

            GameObject Col(string name, Vector3 min, Vector3 max)
            {
                var go = new GameObject(name);
                go.transform.SetParent(hall, false);
                go.transform.localPosition = (min + max) * 0.5f;
                go.AddComponent<BoxCollider>().size = max - min;
                ImpactSurfaceTag.Set(go, ImpactSurface.Concrete);
                return go;
            }

            for (int g = 0; g < PitGarages; g++)
            {
                float gx = GarageX(g);
                var bay = Place(pitGarage, $"PitBay_{g + 1}", gx, Vector3.one);
                Recolour(bay, "GV_Team", paintRedMaterial);
                // the tyre trolley, bottles and racks down the bay's +x side, the tool wall on its -x
                Col($"PitBay_{g + 1}_Racks", new Vector3(gx + 4.1f, 0f, 3.1f), new Vector3(gx + 5.45f, 2.2f, 15.1f));
                Col($"PitBay_{g + 1}_ToolWall", new Vector3(gx - 5.75f, 0f, 0.9f), new Vector3(gx - 5.0f, 2.6f, 16.4f));
            }
            for (int k = 0; k <= PitGarages; k++)
            {
                // the wall between two bays, its pier out to the lip
                float x = -half + k * PitBayWidth;
                Col($"BayLine_{k}", new Vector3(x - 0.5f, 0f, -0.5f), new Vector3(x + 0.5f, 5.75f, PitDepth - 0.3f));
            }
            Col("BackWall", new Vector3(-half, 0f, PitDepth - 0.4f), new Vector3(half, 5.75f, PitDepth));
            var floor = Col("Floor", new Vector3(-half, -0.3f, -0.2f), new Vector3(half, PitFloor, PitDepth - 0.4f));
            if (asphaltSurface) DriveSurfaceTag.Set(floor, asphaltSurface);
            // up the 5 cm lip from the apron
            CreateRamp(hall, "EntryLip", new Vector3(0f, 0.002f, -0.2f), half * 2f, 0.6f, PitFloor - 0.002f, concreteMaterial, asphaltSurface);

            if (pitGarageEnd)
            {
                // the end piece closes the row's -x end as modelled (stair tower outside); turned to face the lane it closes
                // the +x end, and mirrored the -x one
                Place(pitGarageEnd, "PitEnd_East", half, Vector3.one);
                Place(pitGarageEnd, "PitEnd_West", -half, new Vector3(-1f, 1f, 1f));
                Col("PitEnd_EastTower", new Vector3(half + 0.4f, 0f, 0.8f), new Vector3(half + 4.4f, 17.5f, PitDepth));
                Col("PitEnd_WestTower", new Vector3(-half - 4.4f, 0f, 0.8f), new Vector3(-half - 0.4f, 17.5f, PitDepth));
            }

            // a warm light over each box
            for (int i = 0; i < LobbySpots; i++)
            {
                var go = new GameObject($"BoxLight_{i + 1}");
                go.transform.SetParent(hall, false);
                go.transform.localPosition = SpotAt(i) - PitAt + Vector3.up * 5.1f;
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var light = go.AddComponent<Light>();
                light.type = LightType.Spot;
                light.spotAngle = 85f;
                light.innerSpotAngle = 55f;
                light.color = Mathf.CorrelatedColorTemperatureToRGB(3300f).gamma;
                light.intensity = 8f;
                light.range = 8f;
                light.shadows = LightShadows.None;
            }
        }

        static float GarageX(int garage) => (garage - (PitGarages - 1) * 0.5f) * PitBayWidth;

        // a car's spot (infield frame), on the garage floor
        static Vector3 SpotAt(int spot) =>
            PitAt + new Vector3(GarageX(spot / CarsPerGarage) + SpotX[spot % CarsPerGarage], PitFloor, SpotZ);

        static void Recolour(GameObject go, string slot, Material material)
        {
            if (!material) return;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] && materials[i].name == slot)
                    {
                        materials[i] = material;
                        changed = true;
                    }
                if (changed) r.sharedMaterials = materials;
            }
        }

        static void CreateRamp(Transform parent, string name, Vector3 topEdgeCenter, float width, float depth, float height,
            Material material, DriveSurface driveSurface)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = topEdgeCenter;

            float hw = width * 0.5f;
            var mesh = new Mesh { name = name + "_Mesh" };
            if (!Application.isPlaying) mesh.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;

            var verts = new[]
            {
                new Vector3(-hw, 0f, -depth),
                new Vector3(-hw, height, 0f),
                new Vector3(hw, height, 0f),
                new Vector3(hw, 0f, -depth),
                new Vector3(-hw, 0f, -depth),
                new Vector3(-hw, 0f, 0f),
                new Vector3(-hw, height, 0f),
                new Vector3(hw, 0f, -depth),
                new Vector3(hw, height, 0f),
                new Vector3(hw, 0f, 0f),
            };
            var uvs = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, depth),
                new Vector2(width, depth),
                new Vector2(width, 0f),
                new Vector2(0f, 0f),
                new Vector2(depth, 0f),
                new Vector2(depth, height),
                new Vector2(0f, 0f),
                new Vector2(depth, height),
                new Vector2(depth, 0f),
            };
            var tris = new[]
            {
                0, 1, 2, 0, 2, 3,
                4, 5, 6,
                7, 8, 9,
            };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            if (material) renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            var col = go.AddComponent<MeshCollider>();
            col.sharedMesh = mesh;
            if (driveSurface) DriveSurfaceTag.Set(go, driveSurface);
        }

        void BuildTireBay(Transform root, Vector3 localPos)
        {
            var bayRoot = new GameObject("TireChangeBay").transform;
            bayRoot.SetParent(root, false);
            bayRoot.localPosition = localPos;

            // canopy with glowing fascia; LobbyTireBay drives the HDR glow at runtime
            var borderMat = paintYellowMaterial ? paintYellowMaterial : glowMaterial;
            Box(bayRoot, "CanopyRoof", new Vector3(0f, 4.3f, 0f), new Vector3(11f, 0.35f, 8.5f), paintDarkMaterial, collider: false);
            var trimS = Box(bayRoot, "CanopyTrimS", new Vector3(0f, 4.18f, -4.32f), new Vector3(11.08f, 0.16f, 0.12f), borderMat, collider: false);
            var trimN = Box(bayRoot, "CanopyTrimN", new Vector3(0f, 4.18f, 4.32f), new Vector3(11.08f, 0.16f, 0.12f), borderMat, collider: false);
            foreach (var sx in new[] { -5.1f, 5.1f })
            foreach (var sz in new[] { -3.9f, 3.9f })
                Box(bayRoot, "Pillar", new Vector3(sx, 2.15f, sz), new Vector3(0.32f, 4.3f, 0.32f), paintYellowMaterial, collider: true);

            var borderN = Strip(bayRoot, "PadBorderN", new Vector3(0f, 0.04f, 3.2f), new Vector3(8.4f, 0.06f, 0.28f), 0f, borderMat);
            var borderS = Strip(bayRoot, "PadBorderS", new Vector3(0f, 0.04f, -3.2f), new Vector3(8.4f, 0.06f, 0.28f), 0f, borderMat);
            var borderE = Strip(bayRoot, "PadBorderE", new Vector3(4.06f, 0.04f, 0f), new Vector3(0.28f, 0.06f, 6.12f), 0f, borderMat);
            var borderW = Strip(bayRoot, "PadBorderW", new Vector3(-4.06f, 0.04f, 0f), new Vector3(0.28f, 0.06f, 6.12f), 0f, borderMat);

            var pad = new GameObject("TireBayPad").transform;
            pad.SetParent(bayRoot, false);
            pad.localPosition = Vector3.zero;

            var label = ArenaKit.Label(bayRoot, "TireBayLabel", bayRoot.position + Vector3.up * 5.2f, Quaternion.identity,
                Loc.T("lobby.tires.off"), 0.042f, new Color(1f, 0.85f, 0.25f));
            var borders = new[]
            {
                borderN.GetComponent<Renderer>(),
                borderS.GetComponent<Renderer>(),
                borderE.GetComponent<Renderer>(),
                borderW.GetComponent<Renderer>(),
                trimS.GetComponent<Renderer>(),
                trimN.GetComponent<Renderer>(),
            };
            var component = bayRoot.gameObject.AddComponent<LobbyTireBay>();
            component.Configure(pad, 4.2f, label, borders);
        }

        void BuildProps(Transform root)
        {
            var props = new GameObject("Props").transform;
            props.SetParent(root, false);

            if (tireBarrierPrefab)
            {
                for (float x = 32f; x <= 84f; x += 6.5f)
                    PlaceProp(props, tireBarrierPrefab, new Vector3(x, 0f, 57.5f), 0f, loose: false);
                for (float z = 0f; z <= 52f; z += 6.5f)
                    PlaceProp(props, tireBarrierPrefab, new Vector3(89.5f, 0f, z), 90f, loose: false);
                for (float z = 24f; z <= 52f; z += 6.5f)
                    PlaceProp(props, tireBarrierPrefab, new Vector3(26.5f, 0f, z), 90f, loose: false);
            }

            if (conePrefab)
            {
                Vector3[] coneSpots =
                {
                    new(45f, 0f, 12f), new(71f, 0f, 12f), new(58f, 0f, -1f), new(58f, 0f, 26f),
                    new(45f, 0f, 40f), new(71f, 0f, 40f), new(58f, 0f, 53f),
                    new(32f, 0f, 6f), new(32f, 0f, -4f), new(40f, 0f, 26f), new(76f, 0f, 26f),
                };
                foreach (var p in coneSpots)
                    PlaceProp(props, conePrefab, p, 0f, loose: true, mass: 4f);
            }

            if (tireRackPrefab)
            {
                PlaceProp(props, tireRackPrefab, new Vector3(-59.2f, 0f, 15.5f), 180f, loose: false);
            }
            if (toolChestPrefab)
            {
                PlaceProp(props, toolChestPrefab, new Vector3(-52.5f, 0f, 15.5f), 180f, loose: false);
                PlaceProp(props, toolChestPrefab, new Vector3(-64.5f, 0f, 15.5f), 180f, loose: false);
            }
            if (floorJackPrefab)
            {
                PlaceProp(props, floorJackPrefab, new Vector3(-49.8f, 0f, 12.2f), 195f, loose: false);
            }
            if (spareWheelPrefab)
            {
                PlaceProp(props, spareWheelPrefab, new Vector3(-60.2f, 0f, 12.8f), -30f, loose: false);
            }

            if (serviceTentPrefab)
            {
                PlaceProp(props, serviceTentPrefab, new Vector3(-50f, 0f, 14.5f), 180f, loose: false);
                PlaceProp(props, serviceTentPrefab, new Vector3(-62f, 0f, 14.5f), 180f, loose: false);
                PlaceProp(props, serviceTentPrefab, new Vector3(-6f, 0f, 20f), 180f, loose: false);
                PlaceProp(props, serviceTentPrefab, new Vector3(8f, 0f, 20f), 180f, loose: false);
            }

            if (containerPrefab)
            {
                PlaceProp(props, containerPrefab, new Vector3(-73.5f, 0f, 15.5f), 90f, loose: false);
                PlaceProp(props, containerPrefab, new Vector3(-73.5f, 0f, 7.2f), 90f, loose: false);
            }

            if (grandstandPrefab)
            {
                PlaceProp(props, grandstandPrefab, new Vector3(-44f, 0f, 24.5f), 180f, loose: false);
                PlaceProp(props, grandstandPrefab, new Vector3(-56f, 0f, 24.5f), 180f, loose: false);
            }

            if (crowdFencePrefab)
            {
                for (float x = -66f; x <= -34f; x += 2.8f)
                    PlaceProp(props, crowdFencePrefab, new Vector3(x, 0f, 20.9f), 0f, loose: false);
            }

            if (spectatorCheeringPrefab || spectatorStandingPrefab)
            {
                Vector3[] fanSpots =
                {
                    new(-41.5f, 0f, 21.8f), new(-43.8f, 0f, 21.6f), new(-46.2f, 0f, 21.9f),
                    new(-53.5f, 0f, 21.7f), new(-55.9f, 0f, 21.6f), new(-58.2f, 0f, 21.9f),
                };
                for (int i = 0; i < fanSpots.Length; i++)
                {
                    var fan = (i % 2 == 0 && spectatorCheeringPrefab) ? spectatorCheeringPrefab : (spectatorStandingPrefab ?? spectatorCheeringPrefab);
                    PlaceProp(props, fan, fanSpots[i], 180f + (i % 3 - 1) * 14f, loose: false);
                }
            }

            if (generatorPrefab)
            {
                PlaceProp(props, generatorPrefab, new Vector3(-70.2f, 0f, 17.8f), 0f, loose: false);
            }
            if (flightCasePrefab)
            {
                PlaceProp(props, flightCasePrefab, new Vector3(-47.5f, 0f, 15.2f), 175f, loose: false);
                PlaceProp(props, flightCasePrefab, new Vector3(-54.8f, 0f, 14.2f), 190f, loose: false);
            }
            if (cargoCratePrefab)
            {
                PlaceProp(props, cargoCratePrefab, new Vector3(-70.2f, 0f, 11.5f), 12f, loose: false);
                PlaceProp(props, cargoCratePrefab, new Vector3(-70.2f, 0f, 9.8f), -8f, loose: false);
            }
            if (palletPrefab)
            {
                PlaceProp(props, palletPrefab, new Vector3(-69.8f, 0f, 5.2f), 5f, loose: false);
                PlaceProp(props, palletPrefab, new Vector3(-43.8f, 0f, 15.8f), 0f, loose: false);
            }
            if (oilDrumPrefab)
            {
                PlaceProp(props, oilDrumPrefab, new Vector3(-69.5f, 0f, 14.2f), 0f, loose: false);
                PlaceProp(props, oilDrumPrefab, new Vector3(-68.6f, 0f, 14.6f), 20f, loose: false);
            }

            if (floodlightPrefab)
            {
                PlaceProp(props, floodlightPrefab, new Vector3(27f, 0f, 56f), 135f, loose: false);
                PlaceProp(props, floodlightPrefab, new Vector3(88f, 0f, 56f), -135f, loose: false);
                PlaceProp(props, floodlightPrefab, new Vector3(88f, 0f, -4f), -45f, loose: false);
                PlaceProp(props, floodlightPrefab, new Vector3(-56f, 0f, 19.5f), 180f, loose: false);
                PlaceProp(props, floodlightPrefab, new Vector3(-75f, 0f, 19.5f), 150f, loose: false);
            }

            if (flagBannerPrefab)
            {
                foreach (float x in new[] { -40f, -22f, -4f, 4f, 22f, 40f })
                    PlaceProp(props, flagBannerPrefab, new Vector3(x, 0f, -24.5f), 0f, loose: false);
                foreach (float x in new[] { -68f, -56f, -44f })
                    PlaceProp(props, flagBannerPrefab, new Vector3(x, 0f, 1.8f), 180f, loose: false);
            }
            if (sponsorBarrierPrefab)
            {
                for (float x = -80f; x <= -68f; x += 6f)
                    PlaceProp(props, sponsorBarrierPrefab, new Vector3(x, 0f, 21f), 0f, loose: false);
            }
        }

        void PlaceProp(Transform parent, GameObject prefab, Vector3 localPos, float yaw, bool loose, float mass = 10f)
        {
            var go = Instantiate(prefab, parent);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (loose)
            {
                var body = go.GetComponent<Rigidbody>();
                if (!body) body = go.AddComponent<Rigidbody>();
                body.mass = mass;
                body.linearDamping = 0.05f;
                body.angularDamping = 0.3f;
                TrackLooseProp.MakeSwept(body);
                var prop = go.GetComponent<TrackLooseProp>();
                if (!prop) prop = go.AddComponent<TrackLooseProp>();
                prop.SetHome(go.transform.localPosition, go.transform.localRotation);
                ImpactSurfaceTag.Set(go, ImpactSurface.Plastic);
                if (!go.GetComponent<LightProp>()) go.AddComponent<LightProp>();
            }
        }

        Transform[] BuildSpawns(Transform root)
        {
            var spawnRoot = new GameObject("LobbySpawnPoints").transform;
            spawnRoot.SetParent(root, false);

            // one per box in the pit garage, nose out to the lane
            var spawns = new Transform[LobbySpots];
            for (int i = 0; i < LobbySpots; i++)
            {
                var go = new GameObject($"LobbySpawn_{i + 1}");
                go.transform.SetParent(spawnRoot, false);
                go.transform.localPosition = SpotAt(i) + Vector3.up * 0.35f;
                go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                spawns[i] = go.transform;
            }
            return spawns;
        }

        /// <summary>The start line's arch, its grid, the pit's paint, and the unseen gates that make a lap of the circuit count (<see cref="LapCircuit"/>).</summary>
        static void BuildLapCircuit(Transform root, TrackGenerator generator, RaceLayout layout)
        {
            if (layout == null || layout.gates.Length < 3) return;
            var circuitRoot = new GameObject("LapCircuit").transform;
            circuitRoot.SetParent(root, false);
            Physics.SyncTransforms(); // the arch and the paint measure the road just built

            var gates = new Transform[layout.gates.Length];
            for (int i = 0; i < gates.Length; i++)
            {
                gates[i] = new GameObject(i == 0 ? "Gate_Start" : $"Gate_{i}").transform;
                gates[i].SetParent(circuitRoot, false);
                gates[i].SetLocalPositionAndRotation(layout.gates[i].position, layout.gates[i].rotation);
            }
            RaceGateKit.Arch(gates[0], 0, layout.gateLegLeft[0], layout.gateLegRight[0]);
            RaceGateKit.StartPaint(circuitRoot, gates[0], layout.startLeft, layout.startRight, GridSlots(circuitRoot, layout));
            BuildPitPaint(circuitRoot.parent);

            circuitRoot.gameObject.AddComponent<LapCircuit>().Track = new RaceTrackSet.Track
            {
                name = "Lobby",
                gates = gates,
                gateHalfWidths = (float[])layout.gateHalfWidths.Clone(),
                path = System.Array.ConvertAll(layout.path, p => generator.transform.TransformPoint(p)),
                gatePathIndex = (int[])layout.gatePathIndex.Clone(),
            };
        }

        static Transform[] GridSlots(Transform parent, RaceLayout layout)
        {
            var slots = new Transform[layout.spawns.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = new GameObject($"Grid_{i + 1}").transform;
                slots[i].SetParent(parent, false);
                slots[i].SetLocalPositionAndRotation(layout.spawns[i].position, layout.spawns[i].rotation);
            }
            return slots;
        }

        static void BuildMapLinks(Transform root, Transform[] spawns)
        {
            var linksObject = new GameObject("MapLinks");
            linksObject.SetActive(false);
            linksObject.transform.SetParent(root, false);
            var links = linksObject.AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new()
                {
                    target = "GameSystems",
                    component = $"{typeof(GameManager).FullName}, {typeof(GameManager).Assembly.GetName().Name}",
                    field = "lobbySpawnPoints",
                    array = true,
                    values = System.Array.ConvertAll(spawns, s => (Object)s),
                },
            });
            linksObject.SetActive(true);
        }

        static void CreateGroundSlab(Transform parent, string name, Vector3 topCenter, Vector2 size, float thickness,
            Material material, DriveSurface driveSurface, float tileMeters)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = topCenter;

            float hx = size.x * 0.5f;
            float hz = size.y * 0.5f;
            // LobbyGround_*.mat materials already scale _BaseMap per metre, so UVs are in metres
            float u = size.x;
            float v = size.y;

            var mesh = new Mesh { name = name + "_Mesh" };
            if (!Application.isPlaying) mesh.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            mesh.vertices = new[]
            {
                new Vector3(-hx, 0f, -hz),
                new Vector3(-hx, 0f, hz),
                new Vector3(hx, 0f, hz),
                new Vector3(hx, 0f, -hz),
            };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, v),
                new Vector2(u, v),
                new Vector2(u, 0f),
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            if (material) renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, -thickness * 0.5f, 0f);
            col.size = new Vector3(size.x, thickness, size.y);

            if (driveSurface) DriveSurfaceTag.Set(go, driveSurface);
        }

        static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 size, Material material, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            if (material) go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider)
            {
                var c = go.GetComponent<Collider>();
                if (c) Remove(c);
            }
            return go;
        }

        static GameObject Strip(Transform parent, string name, Vector3 localPos, Vector3 size, float yaw, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = size;
            var renderer = go.GetComponent<Renderer>();
            if (material) renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var c = go.GetComponent<Collider>();
            if (c) Remove(c);
            return go;
        }

        static DriveSurface FindDriveSurface(string surfaceName) =>
            DriveSurfaceRegistry.Instance ? DriveSurfaceRegistry.Instance.Find(surfaceName) : null;

        static void Remove(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}
