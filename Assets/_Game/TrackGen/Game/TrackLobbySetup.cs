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
        // the pit garage: the race tracks' own bay (GV_PitGarage, 12 m), a room for each player, glass between them, a
        // stair tower at each end. Its front's middle (infield frame) faces the lane (-z), the bays run in towards +z. The
        // row sits on the start line, all of it inside the pit lane (x -48..48, towers to 52.4; the wall runs to 51)
        const int PitGarages = 8, CarsPerGarage = 1, LobbySpots = PitGarages * CarsPerGarage;
        const float PitBayWidth = 12f, PitDepth = 20f, PitFloor = 0.05f;
        static readonly Vector3 PitAt = new(0f, 0f, -3f);
        // the car's spot in a bay (bay frame), the middle of the box GV_PitGarage paints (gulf_venue.py PIT_BOX)
        static readonly float[] SpotX = { 0f };
        const float SpotZ = 8f;
        // the west paddock (tents, containers, stands) behind the pit, past the paddock's north edge
        const float PlazaZ = 23f;
        // the drift park beside the pit's east end (x 54..118, z -6..58: past 118 its far corner would meet the bank under
        // the raised bend), the tyre bay beside its west end
        const float DriftDX = 28f;
        static readonly Vector3 TireBayAt = new(-66f, 0f, 1f);
        // the prize wheel past the pit's east end, facing back down the lane: straight on where the way out bends off to the road
        static readonly Vector3 PrizeWheelAt = new(80f, 0f, -13f);

        [Header("Materials")]
        [SerializeField] Material concreteMaterial;
        [SerializeField] Material driftAsphaltMaterial;
        [SerializeField] Material pavingMaterial;
        [Tooltip("The yards cars drive on (CarParty/Lobby Ground). Empty: the plain ones above.")]
        [SerializeField] Material pitFloorMaterial;
        [SerializeField] Material driftFloorMaterial;
        [SerializeField] Material plazaFloorMaterial;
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
        [Tooltip("GV_PitGarage: the race tracks' bay, a room for one player's car.")]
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
            BuildTireBay(root, TireBayAt);
            PrizeWheel.Place(root, PrizeWheelAt, Quaternion.Euler(0f, 90f, 0f));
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
                PitGround, asphaltSurface, tileMeters: 4f);

            // drift park, 64 x 64 m (x 54..118, z -6..58)
            CreateGroundSlab(pads, "DriftParkPad", new Vector3(58f + DriftDX, 0.01f, 26f), new Vector2(64f, 64f), 0.25f,
                driftFloorMaterial ? driftFloorMaterial : driftAsphaltMaterial ? driftAsphaltMaterial : concreteMaterial, asphaltSurface, tileMeters: 4f);

            // west paddock plaza behind the pit (x -76..-29, z 22..44)
            CreateGroundSlab(pads, "WestPaddockPlaza", new Vector3(-52.5f, 0.012f, 33f), new Vector2(47f, 22f), 0.25f,
                plazaFloorMaterial ? plazaFloorMaterial : pavingMaterial ? pavingMaterial : concreteMaterial, asphaltSurface, tileMeters: 4f);
        }

        Material PitGround => pitFloorMaterial ? pitFloorMaterial : concreteMaterial;

        // the pit lane beside the start straight (z -36): its wall, and how far either side of the start line things lie
        const float RoadEdge = -28.5f, WallZ = -26f, LaneZ = -17f, LaneOuter = -9.2f, DrainZ = -13.5f;
        const float WallEnd = 51f, GantryAt = 52f, MouthInner = 56f, MouthOuter = 86f;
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
                var seg = new GameObject($"PitWall_{k + 1:00}");
                seg.transform.SetParent(pit, false);
                seg.transform.localPosition = new Vector3(-WallEnd + (k + 0.5f) * step, wallH * 0.5f, WallZ);
                seg.AddComponent<BoxCollider>().size = new Vector3(step, wallH, wallT);
                ImpactSurfaceTag.Set(seg, ImpactSurface.Concrete);
            }
            var sections = PitSections.Instance;
            if (sections)
            {
                void Straight(string section, string name, float half, float y, float z, Vector3 outward) =>
                    sections.Lay(section, pit, name, new[] { new Vector3(-half, y, z), new Vector3(half, y, z) }, new[] { outward, outward }, Vector2.one);

                // the wall's front, its cable tray and sockets, is the lane's side
                Straight(PitSections.Wall, "Pit_Wall", WallEnd, 0f, WallZ, Vector3.back);
                Straight(PitSections.Cap, "Pit_Cap", WallEnd, wallH, WallZ, Vector3.back);
                Straight(PitSections.Drain, "Pit_Drain", GantryAt - 1f, 0f, DrainZ, Vector3.forward);
                // on the slope up to the garages' floor
                Straight(PitSections.Lip, "Pit_Lip", PitGarages * PitBayWidth * 0.5f, 0f, PitAt.z - 0.2f, Vector3.forward);
                foreach (float side in new[] { -1f, 1f }) MouthKerb(pit, sections, side);
            }
            // the wall's bare ends, where a late turn-in lands
            if (tireBarrierPrefab)
                foreach (float side in new[] { -1f, 1f })
                    PlaceProp(pit, tireBarrierPrefab, new Vector3(side * (WallEnd + 0.9f), 0f, WallZ), 90f, loose: false);

            // the race tracks' own pit pieces
            if (venue != null && venue.pit.gantry)
            {
                PitGantry(pit, venue.pit.gantry, "PitEntryGantry", -GantryAt, "sign.pit");
                PitGantry(pit, venue.pit.gantry, "PitExitGantry", GantryAt, "sign.pit.exit");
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
            if (sections)
            {
                sections.Place(PitSections.Board, board, "Pit_Board", Vector3.zero, Quaternion.Euler(0f, 90f, 0f));
                foreach (float z in new[] { -1.5f, 1.5f })
                {
                    var leg = board.gameObject.AddComponent<BoxCollider>();
                    leg.center = new Vector3(0.3f, 1.6f, z);
                    leg.size = new Vector3(1.4f, 3.2f, 0.7f);
                }
                ImpactSurfaceTag.Set(board.gameObject, ImpactSurface.MetalBarrier);
            }
            LocTextMesh.Follow(RaceGateKit.Word(board, "Word", new Vector3(-0.18f, 4.15f, 0f), Quaternion.Euler(0f, 90f, 0f), Loc.T("sign.pit"), 1.3f, PaintWhite), "sign.pit");
        }

        /// <summary>The kerb round the outside of a way in or out, following its curve; to look at only, as every kerb.</summary>
        static void MouthKerb(Transform pit, PitSections sections, float side)
        {
            var path = new List<Vector3>();
            var outward = new List<Vector3>();
            for (float x = MouthOuter - 1f; ; x = Mathf.Max(MouthInner, x - 1f))
            {
                Vector2 way = Outwards(x, side), at = new Vector2(x * side, MouthEdge(x)) + way * 0.125f; // beside the line, not under it
                path.Add(new Vector3(at.x, 0f, at.y));
                outward.Add(new Vector3(way.x, 0f, way.y));
                if (x <= MouthInner) break;
            }
            sections.Lay(PitSections.Kerb, pit, side < 0f ? "Pit_KerbIn" : "Pit_KerbOut", path, outward, Vector2.one);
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
                // on from the slab's own corner, so its joints run through
                uvs.Add(new Vector2(road.x + MouthOuter, road.z - RoadEdge));
                uvs.Add(new Vector2(pad.x + MouthOuter, pad.z - RoadEdge));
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
            if (PitGround) renderer.sharedMaterial = PitGround;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            if (surface) DriveSurfaceTag.Set(go, surface);
        }

        static void PitGantry(Transform parent, GameObject prefab, string name, float x, string key)
        {
            var gantry = Instantiate(prefab, parent);
            gantry.name = name;
            // its face towards the cars coming down the lane (+x)
            gantry.transform.SetLocalPositionAndRotation(new Vector3(x, 0f, LaneZ), Quaternion.Euler(0f, -90f, 0f));
            foreach (float side in new[] { -10.25f, 10.25f })
            {
                var box = gantry.AddComponent<BoxCollider>();
                box.center = new Vector3(side, 3f, 0f);
                box.size = new Vector3(0.65f, 6f, 0.85f);
            }
            ImpactSurfaceTag.Set(gantry, ImpactSurface.MetalBarrier);
            LocTextMesh.Follow(RaceGateKit.Word(gantry.transform, "Word", new Vector3(1.6f, 7.2f, 0.53f), Quaternion.Euler(0f, 180f, 0f), Loc.T(key), 0.75f, SignNavy), key);
        }

        /// <summary>The lane's outer edge, <paramref name="x"/> metres from the start line: off the road's edge, swinging out to the lane's full width.</summary>
        static float MouthEdge(float x)
        {
            float t = Mathf.Clamp01((MouthOuter - Mathf.Abs(x)) / (MouthOuter - MouthInner));
            return Mathf.Lerp(RoadEdge + 0.3f, LaneOuter, t * t * (3f - 2f * t));
        }

        /// <summary>Painted ways in and out: the outer edge's line, hatched point before the wall, arrows; mirrored at the exit.</summary>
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
                // a white line round the outside, along the kerb
                for (float x = MouthOuter - 1f; x > MouthInner; )
                {
                    float next = Mathf.Max(MouthInner, x - 1f);
                    Line(new Vector2(x * side, MouthEdge(x)), new Vector2(next * side, MouthEdge(next)), 0.25f, PaintWhite);
                    x = next;
                }
                Line(new Vector2(MouthInner * side, LaneOuter), new Vector2((GantryAt + 0.5f) * side, LaneOuter), 0.25f, PaintWhite);

                // the point between road and lane, hatched: not for driving
                const float tip = 72f, foot = WallEnd + 2f;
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
            foreach (var (at, yaw) in new[] { (new Vector2(-72f, -22.5f), 24f), (new Vector2(-61f, -18f), 14f), (new Vector2(61f, -18f), -14f), (new Vector2(72f, -22.5f), -24f) })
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

        // the drift park's two rings (infield frame): their middles, the lane between the lines, the kerb outside it
        static readonly Vector2 RingSouth = new(58f + DriftDX, 12f), RingNorth = new(58f + DriftDX, 40f);
        const float RingInner = 6.5f, RingOuter = 12.7f, RingKerb = 13.6f;
        const float SlalomX = 81f + DriftDX, SlalomFrom = 4f, SlalomStep = 8f;
        const int SlalomCones = 6;

        void BuildPitAndDriftMarkings(Transform root)
        {
            var markings = new GameObject("Markings").transform;
            markings.SetParent(root, false);
            var paint = new FloorPaint();
            PaintEdges(paint);
            PaintPits(paint);
            PaintPlaza(paint);
            PaintDriftPark(paint, markings);
            paint.Show(markings, "FloorPaint");
        }

        /// <summary>A pale border where the yards meet the grass.</summary>
        static void PaintEdges(FloorPaint paint)
        {
            const float w = 0.7f, h = w * 0.5f;
            var stone = FloorPaint.Stone;
            paint.layer = 0;
            paint.ground = 0f;
            paint.Line(new Vector2(-86f + h, -28.5f), new Vector2(-86f + h, 22f), w, stone);
            paint.Line(new Vector2(-86f + w, 22f - h), new Vector2(-76f, 22f - h), w, stone);
            paint.Line(new Vector2(-29f, 22f - h), new Vector2(26f, 22f - h), w, stone);
            // round the west paddock behind the pit
            paint.Line(new Vector2(-76f + h, 22f), new Vector2(-76f + h, 44f), w, stone);
            paint.Line(new Vector2(-76f, 44f - h), new Vector2(-29f, 44f - h), w, stone);
            paint.Line(new Vector2(-29f - h, 22f), new Vector2(-29f - h, 44f), w, stone);
            paint.Line(new Vector2(86f - h, -28.5f), new Vector2(86f - h, -6f), w, stone);
            // the drift park's foot, past the paddock's east edge
            paint.Line(new Vector2(86f - w, -6f + h), new Vector2(90f + DriftDX, -6f + h), w, stone);
        }

        static void PaintPits(FloorPaint paint)
        {
            paint.ground = 0f;
            float left = PitAt.x - PitGarages * PitBayWidth * 0.5f, right = PitAt.x + PitGarages * PitBayWidth * 0.5f;
            const float near = -4.6f, far = -12.6f; // the working lane before the garages
            paint.layer = 0;
            paint.Rect(left - 4.4f, right + 4.4f, far, near, FloorPaint.Navy);
            // the fast lane's edges and middle
            paint.layer = 1;
            paint.Line(new Vector2(-GantryAt, far - 0.35f), new Vector2(GantryAt - 20f, far - 0.35f), 0.2f, FloorPaint.White);
            paint.Line(new Vector2(-GantryAt, -23.4f), new Vector2(GantryAt, -23.4f), 0.2f, FloorPaint.White);
            for (float x = -48f; x <= 48f; x += 6f) paint.Line(new Vector2(x - 1.7f, LaneZ), new Vector2(x + 1.7f, LaneZ), 0.24f, FloorPaint.Yellow);
            // a stop box before every room, lying along the lane as a car stops in it, the team's bar on its garage side
            const float boxNear = -6.3f, boxFar = -9.9f, boxHalf = 2.9f;
            for (int i = 0; i < LobbySpots; i++)
            {
                float x = SpotAt(i).x;
                paint.layer = 1;
                paint.Frame(x - boxHalf, x + boxHalf, boxFar, boxNear, 0.14f, FloorPaint.White);
                paint.Rect(x - boxHalf + 0.07f, x + boxHalf - 0.07f, boxNear - 0.6f, boxNear - 0.07f, i / CarsPerGarage % 2 == 0 ? FloorPaint.Red : FloorPaint.Teal);
            }
            // hazard band along the garages' lip
            paint.layer = 1;
            for (float x = left; x < right - 0.2f; x += 1f)
            {
                var a = new Vector2(x, PitAt.z - 1.45f);
                paint.Quad(a, a + new Vector2(0.45f, 0.7f), a + new Vector2(0.95f, 0.7f), a + new Vector2(0.5f, 0f), FloorPaint.Yellow);
            }
            // chevrons into the tyre bay
            for (int i = 0; i < 3; i++) paint.Chevron(new Vector2(TireBayAt.x, -6.2f + i * 1.5f), Vector2.up, 1.5f, 0.55f, FloorPaint.Yellow);
        }

        static void PaintPlaza(FloorPaint paint)
        {
            paint.ground = 0.012f;
            paint.layer = 1;
            paint.Blocks(new Vector2(-76f, PlazaZ + 1.4f), new Vector2(-29f, PlazaZ + 1.4f), 0.8f, 1.5f, FloorPaint.Red, FloorPaint.White);
            foreach (float x in new[] { -50f, -62f })
            {
                paint.layer = 0;
                paint.Rect(x - 3.8f, x + 3.8f, PlazaZ + 3f, PlazaZ + 10.6f, FloorPaint.Navy);
                paint.layer = 1;
                paint.Frame(x - 3.8f, x + 3.8f, PlazaZ + 3f, PlazaZ + 10.6f, 0.18f, FloorPaint.White);
                paint.Rect(x - 3.7f, x + 3.7f, PlazaZ + 9.5f, PlazaZ + 10.5f, x > -55f ? FloorPaint.Orange : FloorPaint.Teal);
            }
        }

        static void PaintDriftPark(FloorPaint paint, Transform words)
        {
            const float ground = 0.01f, west = 26f + DriftDX, east = 90f + DriftDX, south = -6f, north = 58f;
            paint.ground = ground;
            // kerbed all round inside the tyres, open towards the pits
            paint.layer = 1;
            const float inset = 2.4f;
            paint.Blocks(new Vector2(west + inset, north - inset), new Vector2(east - inset, north - inset), 1f, 1.5f, FloorPaint.Red, FloorPaint.White);
            paint.Blocks(new Vector2(east - inset, north - inset - 0.5f), new Vector2(east - inset, south + 1f), 1f, 1.5f, FloorPaint.White, FloorPaint.Red);
            paint.Blocks(new Vector2(west + inset, 22f), new Vector2(west + inset, north - inset - 0.5f), 1f, 1.5f, FloorPaint.Red, FloorPaint.White);
            // chequers across the way in
            for (int k = 0; k < 20; k++)
                for (int row = 0; row < 3; row++)
                    paint.Rect(west + 0.4f + row * 0.8f, west + 1.2f + row * 0.8f, south + 1f + k * 0.8f, south + 1.8f + k * 0.8f, (k + row) % 2 == 0 ? FloorPaint.White : FloorPaint.Dark);

            // two rings driven as a figure of eight: one round each way
            foreach (var (middle, colour, way) in new[] { (RingSouth, FloorPaint.Orange, 1f), (RingNorth, FloorPaint.Teal, -1f) })
            {
                paint.layer = 0;
                paint.Ring(middle, 1.5f, RingInner - 0.55f, 16, colour, Color.Lerp(colour, FloorPaint.Dark, 0.28f));
                paint.Ring(middle, 0f, 1.2f, 1, FloorPaint.White, FloorPaint.White);
                paint.layer = 1;
                paint.Ring(middle, RingInner - 0.25f, RingInner, 1, FloorPaint.White, FloorPaint.White);
                paint.Ring(middle, RingOuter - 0.12f, RingOuter + 0.1f, 1, FloorPaint.White, FloorPaint.White);
                paint.Ring(middle, RingOuter + 0.1f, RingKerb, 56, FloorPaint.Red, FloorPaint.White);
                for (int k = 0; k < 8; k++)
                {
                    float a = (k + 0.5f) * Mathf.PI / 4f;
                    Vector2 out1 = new(Mathf.Cos(a), Mathf.Sin(a));
                    paint.Chevron(middle + out1 * ((RingInner + RingOuter) * 0.5f), new Vector2(-out1.y, out1.x) * way, 1.35f, 0.75f, FloorPaint.Yellow);
                }
            }

            // the slalom down the east side: a spot under each cone and the line round them
            float end = SlalomFrom + SlalomStep * (SlalomCones - 1);
            paint.layer = 1;
            for (int k = 0; k < SlalomCones; k++)
            {
                var at = new Vector2(SlalomX, SlalomFrom + k * SlalomStep);
                paint.Ring(at, 0.75f, 1.05f, 1, FloorPaint.Orange, FloorPaint.Orange);
            }
            Vector2 Weave(float z) => new(SlalomX + Mathf.Sin((z - SlalomFrom) / SlalomStep * Mathf.PI + Mathf.PI * 0.5f) * 3f, z);
            for (float z = SlalomFrom - 5f; z < end + 5f; z += 2.4f) paint.Line(Weave(z), Weave(z + 1.3f), 0.2f, FloorPaint.White);

            // the park's name, read on the way in from the pits
            paint.Line(new Vector2(west + 5.2f, 26f), new Vector2(west + 5.2f, 52f), 0.5f, FloorPaint.Orange);
            paint.Line(new Vector2(west + 14.2f, 26f), new Vector2(west + 14.2f, 52f), 0.5f, FloorPaint.Teal);
            LocTextMesh.Follow(FloorPaint.Word(words, "ParkName", new Vector2(west + 9.7f, 39f), ground, Vector2.right, Loc.T("sign.drift"), 5.6f, FloorPaint.White), "sign.drift");
        }

        // the pit garage: a room for each player in a row, the room spawning in their boxes nose out, each room's band
        // showing who it is (LobbyPitBoards).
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

            var signFont = RaceGateLook.Instance ? RaceGateLook.Instance.font : null;
            var signMaterial = RaceGateLook.Instance ? RaceGateLook.Instance.text : null;
            var placed = new GameObject[PitGarages];
            var bands = new TextMesh[PitGarages];
            float side = PitBayWidth * 0.5f - 0.25f; // the bay's inside, to the glass on either hand (5.75)
            for (int g = 0; g < PitGarages; g++)
            {
                float gx = GarageX(g);
                var bay = Place(pitGarage, $"PitBay_{g + 1}", gx, Vector3.one);
                Recolour(bay, "GV_Team", paintRedMaterial);
                placed[g] = bay;
                bands[g] = PitSigns.Dress(bay.transform, PitBayWidth * 0.5f, PitSigns.Teams[g % PitSigns.Teams.Length], g + 1, signFont, signMaterial).band;
                // the tyres, bottles and data rack down the bay's +x side; the cabinets and bench along the glass on its -x;
                // the engineers' desk across the back
                Col($"PitBay_{g + 1}_Racks", new Vector3(gx + side - 1.75f, 0f, 2.9f), new Vector3(gx + side, 2.2f, 15.0f));
                Col($"PitBay_{g + 1}_Bench", new Vector3(gx - side, 0f, 2.9f), new Vector3(gx - side + 0.9f, 1.4f, 11.7f));
                Col($"PitBay_{g + 1}_Desk", new Vector3(gx - side, 0f, 15.2f), new Vector3(gx + side, 5.75f, 16.7f));
            }
            var teams = MergeBays(hall, placed, paintRedMaterial);
            var boards = hall.gameObject.AddComponent<LobbyPitBoards>();
            boards.Set(teams, new int[teams.Length], bands, (PitBayWidth * 0.5f - 0.5f) * 2f, 0.62f);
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

        /// <summary>
        /// The rooms drawn as one mesh per material rather than eight of twenty-odd each; a room's team-coloured parts stay
        /// a mesh of their own (returned, one per room) so it can take its player's colour. The rooms' objects stay, their
        /// signs on them.
        /// </summary>
        static Renderer[] MergeBays(Transform hall, GameObject[] bays, Material team)
        {
            var byMaterial = new Dictionary<Material, List<CombineInstance>>();
            var order = new List<Material>();
            var teams = new Renderer[bays.Length];
            var toLocal = hall.worldToLocalMatrix;
            for (int b = 0; b < bays.Length; b++)
            {
                if (!bays[b]) continue;
                var renderer = bays[b].GetComponentInChildren<MeshRenderer>();
                var filter = renderer ? renderer.GetComponent<MeshFilter>() : null;
                var mesh = filter ? filter.sharedMesh : null;
                if (!mesh || !mesh.isReadable) continue;
                var matrix = toLocal * filter.transform.localToWorldMatrix;
                var materials = renderer.sharedMaterials;
                var own = new List<CombineInstance>();
                for (int i = 0; i < mesh.subMeshCount && i < materials.Length; i++)
                {
                    var piece = new CombineInstance { mesh = mesh, subMeshIndex = i, transform = matrix };
                    if (materials[i] == team) own.Add(piece);
                    else if (materials[i])
                    {
                        if (!byMaterial.TryGetValue(materials[i], out var list))
                        {
                            byMaterial[materials[i]] = list = new List<CombineInstance>();
                            order.Add(materials[i]);
                        }
                        list.Add(piece);
                    }
                }
                if (own.Count > 0)
                {
                    var teamMesh = new Mesh { name = $"PitBay_{b + 1}_Team" };
                    if (!Application.isPlaying) teamMesh.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
                    teamMesh.CombineMeshes(own.ToArray(), true, true);
                    teamMesh.RecalculateBounds();
                    var go = new GameObject($"PitBay_{b + 1}_Team");
                    go.transform.SetParent(hall, false);
                    go.AddComponent<MeshFilter>().sharedMesh = teamMesh;
                    var teamRenderer = go.AddComponent<MeshRenderer>();
                    teamRenderer.sharedMaterial = team;
                    teams[b] = teamRenderer;
                }
                RemoveComponent(renderer);
                RemoveComponent(filter);
            }
            if (order.Count == 0) return teams;

            var parts = new CombineInstance[order.Count];
            for (int k = 0; k < order.Count; k++)
            {
                var part = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                part.CombineMeshes(byMaterial[order[k]].ToArray(), true, true);
                parts[k] = new CombineInstance { mesh = part, transform = Matrix4x4.identity };
            }
            var merged = new Mesh { name = "PitBays_Mesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            if (!Application.isPlaying) merged.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            merged.CombineMeshes(parts, false, false);
            merged.RecalculateBounds();
            foreach (var part in parts)
            {
                if (Application.isPlaying) Destroy(part.mesh);
                else DestroyImmediate(part.mesh);
            }
            var all = new GameObject("PitBays");
            all.transform.SetParent(hall, false);
            all.AddComponent<MeshFilter>().sharedMesh = merged;
            all.AddComponent<MeshRenderer>().sharedMaterials = order.ToArray();
            return teams;
        }

        static void RemoveComponent(Component c)
        {
            if (!c) return;
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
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

            // driven through along z; the racks of wheels close its sides
            foreach (float side in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -3.9f, 3.9f })
                    BayCollider(bayRoot, "Pillar", new Vector3(side * 5.1f, 2.15f, z), new Vector3(0.6f, 4.3f, 0.6f), ImpactSurface.MetalBarrier);
                BayCollider(bayRoot, "Rack", new Vector3(side * 5.05f, 1.2f, 0f), new Vector3(0.75f, 2.4f, 7.2f), ImpactSurface.Rubber);
            }

            var pad = new GameObject("TireBayPad").transform;
            pad.SetParent(bayRoot, false);

            Renderer state = null;
            Transform wheel = null;
            var sections = PitSections.Instance;
            if (sections)
            {
                sections.Place(PitSections.TyreBay, bayRoot, "Shelter", Vector3.zero, Quaternion.identity);
                var edge = sections.Place(PitSections.TyreBayState, bayRoot, "State", Vector3.zero, Quaternion.identity);
                if (edge) state = edge.GetComponent<Renderer>();
                var turning = sections.Place(PitSections.TyreBayWheel, bayRoot, "Wheel", new Vector3(0f, 2.65f, 0f), Quaternion.identity);
                if (turning) wheel = turning.transform;
            }
            var labels = new[] { BaySign(bayRoot, -0.15f, 0f), BaySign(bayRoot, 0.15f, 180f) };
            bayRoot.gameObject.AddComponent<LobbyTireBay>().Configure(pad, 4.2f, labels, state, wheel);
        }

        static void BayCollider(Transform bay, string name, Vector3 at, Vector3 size, ImpactSurface surface)
        {
            var go = new GameObject(name);
            go.transform.SetParent(bay, false);
            go.transform.localPosition = at;
            go.AddComponent<BoxCollider>().size = size;
            ImpactSurfaceTag.Set(go, surface);
        }

        // the board on the ridge, in the race's lettering; LobbyTireBay writes on it
        static TextMesh BaySign(Transform bay, float z, float yaw)
        {
            var go = new GameObject("TireBayLabel");
            go.transform.SetParent(bay, false);
            go.transform.SetLocalPositionAndRotation(new Vector3(0f, 5.95f, z), Quaternion.Euler(0f, yaw, 0f));
            var text = go.AddComponent<TextMesh>();
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 96;
            text.characterSize = 0.062f;
            text.lineSpacing = 0.85f;
            var look = RaceGateLook.Instance;
            if (look && look.font)
            {
                text.font = look.font;
                go.GetComponent<MeshRenderer>().sharedMaterial = look.text ? look.text : look.font.material;
            }
            LobbyTireBay.Write(text, false);
            return text;
        }

        void BuildProps(Transform root)
        {
            var props = new GameObject("Props").transform;
            props.SetParent(root, false);

            if (tireBarrierPrefab)
            {
                for (float x = 32f; x <= 84f; x += 6.5f)
                    PlaceProp(props, tireBarrierPrefab, new Vector3(x + DriftDX, 0f, 57.5f), 0f, loose: false);
                for (float z = 0f; z <= 52f; z += 6.5f)
                    PlaceProp(props, tireBarrierPrefab, new Vector3(89.5f + DriftDX, 0f, z), 90f, loose: false);
                for (float z = 24f; z <= 52f; z += 6.5f)
                    PlaceProp(props, tireBarrierPrefab, new Vector3(26.5f + DriftDX, 0f, z), 90f, loose: false);
            }

            if (conePrefab)
            {
                Vector3[] coneSpots =
                {
                    new(43.9f, 0f, 12f), new(72.1f, 0f, 12f), new(58f, 0f, -2.2f), new(47f, 0f, 26f), new(69f, 0f, 26f),
                    new(43.9f, 0f, 40f), new(72.1f, 0f, 40f), new(58f, 0f, 54.2f),
                    new(32f, 0f, 12.5f), new(32f, 0f, -4f), new(40f, 0f, 22f),
                };
                foreach (var p in coneSpots)
                    PlaceProp(props, conePrefab, p + new Vector3(DriftDX, 0f, 0f), 0f, loose: true, mass: 4f);
                for (int k = 0; k < SlalomCones; k++)
                    PlaceProp(props, conePrefab, new Vector3(SlalomX, 0f, SlalomFrom + k * SlalomStep), 0f, loose: true, mass: 4f);
            }

            if (tireRackPrefab)
            {
                PlaceProp(props, tireRackPrefab, new Vector3(-59.2f, 0f, PlazaZ + 15.5f), 180f, loose: false);
            }
            if (toolChestPrefab)
            {
                PlaceProp(props, toolChestPrefab, new Vector3(-52.5f, 0f, PlazaZ + 15.5f), 180f, loose: false);
                PlaceProp(props, toolChestPrefab, new Vector3(-64.5f, 0f, PlazaZ + 15.5f), 180f, loose: false);
            }
            if (floorJackPrefab)
            {
                PlaceProp(props, floorJackPrefab, new Vector3(-49.8f, 0f, PlazaZ + 12.2f), 195f, loose: false);
            }
            if (spareWheelPrefab)
            {
                PlaceProp(props, spareWheelPrefab, new Vector3(-60.2f, 0f, PlazaZ + 12.8f), -30f, loose: false);
            }

            if (serviceTentPrefab)
            {
                PlaceProp(props, serviceTentPrefab, new Vector3(-50f, 0f, PlazaZ + 14.5f), 180f, loose: false);
                PlaceProp(props, serviceTentPrefab, new Vector3(-62f, 0f, PlazaZ + 14.5f), 180f, loose: false);
                PlaceProp(props, serviceTentPrefab, new Vector3(-6f, 0f, 20f), 180f, loose: false);
                PlaceProp(props, serviceTentPrefab, new Vector3(8f, 0f, 20f), 180f, loose: false);
            }

            if (containerPrefab)
            {
                PlaceProp(props, containerPrefab, new Vector3(-73.5f, 0f, PlazaZ + 15.5f), 90f, loose: false);
                PlaceProp(props, containerPrefab, new Vector3(-73.5f, 0f, PlazaZ + 7.2f), 90f, loose: false);
            }

            if (grandstandPrefab)
            {
                PlaceProp(props, grandstandPrefab, new Vector3(-44f, 0f, PlazaZ + 24.5f), 180f, loose: false);
                PlaceProp(props, grandstandPrefab, new Vector3(-56f, 0f, PlazaZ + 24.5f), 180f, loose: false);
            }

            if (crowdFencePrefab)
            {
                for (float x = -66f; x <= -34f; x += 2.8f)
                    PlaceProp(props, crowdFencePrefab, new Vector3(x, 0f, PlazaZ + 20.9f), 0f, loose: false);
            }

            if (spectatorCheeringPrefab || spectatorStandingPrefab)
            {
                Vector3[] fanSpots =
                {
                    new(-41.5f, 0f, PlazaZ + 21.8f), new(-43.8f, 0f, PlazaZ + 21.6f), new(-46.2f, 0f, PlazaZ + 21.9f),
                    new(-53.5f, 0f, PlazaZ + 21.7f), new(-55.9f, 0f, PlazaZ + 21.6f), new(-58.2f, 0f, PlazaZ + 21.9f),
                };
                for (int i = 0; i < fanSpots.Length; i++)
                {
                    var fan = (i % 2 == 0 && spectatorCheeringPrefab) ? spectatorCheeringPrefab : (spectatorStandingPrefab ?? spectatorCheeringPrefab);
                    PlaceProp(props, fan, fanSpots[i], 180f + (i % 3 - 1) * 14f, loose: false);
                }
            }

            if (generatorPrefab)
            {
                PlaceProp(props, generatorPrefab, new Vector3(-70.2f, 0f, PlazaZ + 17.8f), 0f, loose: false);
            }
            if (flightCasePrefab)
            {
                PlaceProp(props, flightCasePrefab, new Vector3(-47.5f, 0f, PlazaZ + 15.2f), 175f, loose: false);
                PlaceProp(props, flightCasePrefab, new Vector3(-54.8f, 0f, PlazaZ + 14.2f), 190f, loose: false);
            }
            if (cargoCratePrefab)
            {
                PlaceProp(props, cargoCratePrefab, new Vector3(-70.2f, 0f, PlazaZ + 11.5f), 12f, loose: false);
                PlaceProp(props, cargoCratePrefab, new Vector3(-70.2f, 0f, PlazaZ + 9.8f), -8f, loose: false);
            }
            if (palletPrefab)
            {
                PlaceProp(props, palletPrefab, new Vector3(-69.8f, 0f, PlazaZ + 5.2f), 5f, loose: false);
                PlaceProp(props, palletPrefab, new Vector3(-43.8f, 0f, PlazaZ + 15.8f), 0f, loose: false);
            }
            if (oilDrumPrefab)
            {
                PlaceProp(props, oilDrumPrefab, new Vector3(-69.5f, 0f, PlazaZ + 14.2f), 0f, loose: false);
                PlaceProp(props, oilDrumPrefab, new Vector3(-68.6f, 0f, PlazaZ + 14.6f), 20f, loose: false);
            }

            if (floodlightPrefab)
            {
                PlaceProp(props, floodlightPrefab, new Vector3(27f + DriftDX, 0f, 56f), 135f, loose: false);
                PlaceProp(props, floodlightPrefab, new Vector3(88f + DriftDX, 0f, 56f), -135f, loose: false);
                PlaceProp(props, floodlightPrefab, new Vector3(88f + DriftDX, 0f, -4f), -45f, loose: false);
                PlaceProp(props, floodlightPrefab, new Vector3(-56f, 0f, PlazaZ + 19.5f), 180f, loose: false);
                PlaceProp(props, floodlightPrefab, new Vector3(-75f, 0f, PlazaZ + 19.5f), 150f, loose: false);
            }

            if (flagBannerPrefab)
            {
                foreach (float x in new[] { -40f, -22f, -4f, 4f, 22f, 40f })
                    PlaceProp(props, flagBannerPrefab, new Vector3(x, 0f, -24.5f), 0f, loose: false);
                foreach (float x in new[] { -68f, -56f, -44f })
                    PlaceProp(props, flagBannerPrefab, new Vector3(x, 0f, PlazaZ + 1.8f), 180f, loose: false);
            }
            if (sponsorBarrierPrefab)
            {
                for (float x = -80f; x <= -68f; x += 6f)
                    PlaceProp(props, sponsorBarrierPrefab, new Vector3(x, 0f, PlazaZ + 21f), 0f, loose: false);
            }
        }

        void PlaceProp(Transform parent, GameObject prefab, Vector3 localPos, float yaw, bool loose, float mass = 10f)
        {
            var go = Instantiate(prefab, parent);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (loose)
            {
                // the cone's model brings no colliders: cars would drive through it
                if (!go.GetComponentInChildren<Collider>() && go.TryGetComponent(out MeshFilter look) && look.sharedMesh)
                {
                    var bounds = look.sharedMesh.bounds;
                    float foot = bounds.size.y * 0.08f, wide = Mathf.Min(bounds.size.x, bounds.size.z);
                    var sole = go.AddComponent<BoxCollider>();
                    sole.center = new Vector3(bounds.center.x, bounds.min.y + foot * 0.5f, bounds.center.z);
                    sole.size = new Vector3(bounds.size.x, foot, bounds.size.z);
                    var cone = go.AddComponent<CapsuleCollider>();
                    cone.radius = wide * 0.22f;
                    cone.height = bounds.size.y - foot;
                    cone.center = new Vector3(bounds.center.x, bounds.min.y + foot + cone.height * 0.5f, bounds.center.z);
                }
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

        static DriveSurface FindDriveSurface(string surfaceName) =>
            DriveSurfaceRegistry.Instance ? DriveSurfaceRegistry.Instance.Find(surfaceName) : null;

        static void Remove(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}
