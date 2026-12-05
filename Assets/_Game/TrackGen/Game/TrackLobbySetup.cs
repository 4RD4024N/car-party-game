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
    /// <summary>
    /// Builds the lobby's central infield inside a generated TrackGenerator circuit:
    /// pit lane &amp; pit wall, 4-bay pit workshop, tire-change bay (normal &lt;-&gt; drift tires),
    /// car showroom, dedicated 64x64 m drift park with twin figure-8 donut rings, loose cones/props,
    /// 8 lobby spawn points and MapLinks wiring to GameManager.
    /// </summary>
    [DisallowMultipleComponent]
    public class TrackLobbySetup : MonoBehaviour, ITrackBuildStep
    {
        const string InfieldRootName = "LobbyInfield";
        const float WorkshopBayWidth = 4.6f;
        const float WorkshopEndWidth = 4f;
        const int WorkshopBays = 4;

        [Header("Materials")]
        [SerializeField] Material concreteMaterial;
        [SerializeField] Material driftAsphaltMaterial;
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

        [Header("Pit & Drift Props")]
        [SerializeField] GameObject conePrefab;
        [SerializeField] GameObject tireBarrierPrefab;
        [SerializeField] GameObject floodlightPrefab;
        [SerializeField] GameObject serviceTentPrefab;
        [SerializeField] GameObject flagBannerPrefab;
        [SerializeField] GameObject toolChestPrefab;
        [SerializeField] GameObject tireRackPrefab;
        [SerializeField] GameObject sponsorBarrierPrefab;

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
            BuildPitWallAndGantry(root);
            BuildPitAndDriftMarkings(root);
            BuildWorkshop(root, new Vector3(-12f, 0.28f, 6f), asphaltSurface);
            BuildTireBay(root, new Vector3(14f, 0f, 1f));
            BuildProps(root);
            var spawns = BuildSpawns(root);
            BuildMapLinks(root, spawns);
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

            // Main pit lane & paddock concrete slab (connects flush to south straight north edge at z = -28.5)
            // x: -86 .. +86 (172 m), z: -28.5 .. +22 (50.5 m)
            CreateGroundSlab(pads, "PitPaddockPad", new Vector3(0f, 0f, -3.25f), new Vector2(172f, 50.5f), 0.25f,
                concreteMaterial, asphaltSurface, tileMeters: 4f);

            // Dedicated Drift Park: 64 x 64 m worn asphalt arena right beside the Tire Change Bay
            // x: +26 .. +90 (center 58), z: -6 .. +58 (center 26)
            CreateGroundSlab(pads, "DriftParkPad", new Vector3(58f, 0.01f, 26f), new Vector2(64f, 64f), 0.25f,
                driftAsphaltMaterial ? driftAsphaltMaterial : concreteMaterial, asphaltSurface, tileMeters: 4f);
        }

        void BuildPitWallAndGantry(Transform root)
        {
            var pit = new GameObject("PitLane").transform;
            pit.SetParent(root, false);

            // Concrete pit wall separating main straight (z = -36) and pit lane (z = -17)
            // Leaves wide Pit Entry on the West (x = -80..-24) and wide Pit Exit on the East (x = +24..+80)
            const float wallY = 0f;
            const float wallZ = -26.0f;
            const float wallH = 1.15f;
            const float wallT = 0.55f;
            for (int k = 0; k < 8; k++)
            {
                float cx = -21f + k * 6f;
                var seg = Box(pit, $"PitWall_{k + 1:00}", new Vector3(cx, wallY + wallH * 0.5f, wallZ),
                    new Vector3(6f, wallH, wallT), concreteMaterial, collider: true);
                ImpactSurfaceTag.Set(seg, ImpactSurface.Concrete);
                Box(pit, $"PitWallCap_{k + 1:00}", new Vector3(cx, wallY + wallH + 0.06f, wallZ),
                    new Vector3(6f, 0.12f, wallT + 0.04f), k % 2 == 0 ? paintRedMaterial : paintWhiteMaterial, collider: false);
            }

            // Pit exit overhead gantry at x = +25 spanning z = -25 .. -10
            var gantry = new GameObject("PitExitGantry").transform;
            gantry.SetParent(pit, false);
            gantry.localPosition = new Vector3(25f, 0f, -17.5f);
            Box(gantry, "PostSouth", new Vector3(0f, 2.8f, -7.5f), new Vector3(0.45f, 5.6f, 0.45f), paintDarkMaterial, collider: true);
            Box(gantry, "PostNorth", new Vector3(0f, 2.8f, 7.5f), new Vector3(0.45f, 5.6f, 0.45f), paintDarkMaterial, collider: true);
            Box(gantry, "Crossbar", new Vector3(0f, 5.6f, 0f), new Vector3(0.6f, 1.1f, 15.6f), paintDarkMaterial, collider: false);
            for (int i = -1; i <= 1; i++)
                Box(gantry, $"GoLight_{i + 2}", new Vector3(0f, 5.5f, i * 3.8f), new Vector3(0.7f, 0.38f, 1.2f),
                    glowMaterial ? glowMaterial : paintGreenMaterial, collider: false);
        }

        void BuildPitAndDriftMarkings(Transform root)
        {
            var markings = new GameObject("Markings").transform;
            markings.SetParent(root, false);

            // Pit lane dashed yellow centerline (x = -68 .. +24, z = -17)
            for (float x = -66f; x <= 22f; x += 6f)
                Strip(markings, "PitDash", new Vector3(x, 0.02f, -17f), new Vector3(3.4f, 0.01f, 0.24f), 0f, paintYellowMaterial);

            // Pit entry blend line (west: x = -74..-34)
            Strip(markings, "PitEntryLine", new Vector3(-54f, 0.02f, -22.5f), new Vector3(36f, 0.01f, 0.26f), -16f, paintYellowMaterial);
            // Pit exit blend line (east: x = +26..+66)
            Strip(markings, "PitExitLine", new Vector3(46f, 0.02f, -22.5f), new Vector3(36f, 0.01f, 0.26f), 16f, paintGreenMaterial);

            // Hazard stripes right in front of the 4-bay workshop entry ramp (x = -25..+1, z = -5.0)
            for (int k = 0; k < 26; k++)
                Strip(markings, $"BayHazard_{k:00}", new Vector3(-24.5f + k * 1f, 0.02f, -5.0f),
                    new Vector3(0.55f, 0.01f, 0.5f), 0f, k % 2 == 0 ? paintYellowMaterial : paintDarkMaterial);

            // Drift Park twin donut / figure-8 rings at (58, 12) and (58, 40)
            BuildDriftRing(markings, "DriftRing_South", new Vector3(58f, 0.025f, 12f), 9.5f);
            BuildDriftRing(markings, "DriftRing_North", new Vector3(58f, 0.025f, 40f), 9.5f);

            // Drift Park entry chevrons from Tire Bay (+22..+30, z = +1)
            for (int i = 0; i < 3; i++)
                Strip(markings, $"DriftArrow_{i + 1}", new Vector3(23f + i * 3.5f, 0.025f, 1f),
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

                // Red/white kerb ring around the outside
                float kerbLen = 2f * Mathf.PI * (outerR + 0.45f) / segments + 0.06f;
                Strip(ring, $"Kerb_{i:00}", dir * (outerR + 0.45f), new Vector3(0.85f, 0.03f, kerbLen), yaw,
                    i % 2 == 0 ? paintRedMaterial : paintWhiteMaterial);

                // White inner/outer track boundary lines
                float outLen = 2f * Mathf.PI * outerR / segments + 0.04f;
                Strip(ring, $"OutLine_{i:00}", dir * outerR, new Vector3(0.22f, 0.015f, outLen), yaw, paintWhiteMaterial);

                float inLen = 2f * Mathf.PI * innerR / segments + 0.04f;
                Strip(ring, $"InLine_{i:00}", dir * innerR, new Vector3(0.20f, 0.015f, inLen), yaw, paintWhiteMaterial);

                // Dashed yellow centerline
                if (i % 2 == 0)
                {
                    float midLen = 2f * Mathf.PI * radius / segments * 0.72f;
                    Strip(ring, $"MidDash_{i:00}", dir * radius, new Vector3(0.18f, 0.015f, midLen), yaw, paintYellowMaterial);
                }
            }
        }

        void BuildWorkshop(Transform root, Vector3 localPos, DriveSurface asphaltSurface)
        {
            if (workshopStructures == null || workshopStructures.Length == 0 || !workshopStructures[0]) return;

            var hall = new GameObject("Workshop").transform;
            hall.SetParent(root, false);
            // Open front of workshop modules is local -Z; identity rotation faces -Z (toward the pit lane)
            hall.localPosition = localPos;
            hall.localRotation = Quaternion.identity;

            GameObject Module(GameObject prefab, float x)
            {
                if (!prefab) return null;
                var go = Instantiate(prefab, hall);
                go.name = prefab.name;
                go.transform.localPosition = new Vector3(x, 0f, 0f);
                go.transform.localRotation = Quaternion.identity;
                return go;
            }

            void Col(Transform parent, string colName, Vector3 centre, Vector3 size)
            {
                var go = new GameObject(colName);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = centre;
                go.AddComponent<BoxCollider>().size = size;
            }

            void Lamp(Transform parent, string lampName, Vector3 at, float intensity, float range, float angle)
            {
                var go = new GameObject(lampName);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = at;
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var light = go.AddComponent<Light>();
                light.type = LightType.Spot;
                light.spotAngle = angle;
                light.innerSpotAngle = angle * 0.65f;
                light.color = Mathf.CorrelatedColorTemperatureToRGB(3300f).gamma;
                light.intensity = intensity;
                light.range = range;
                light.shadows = LightShadows.None;
            }

            for (int i = 0; i < WorkshopBays; i++)
            {
                var prefab = workshopStructures[i % workshopStructures.Length];
                var slice = Module(prefab, (i - (WorkshopBays - 1) * 0.5f) * WorkshopBayWidth)?.transform;
                if (!slice) continue;
                Col(slice, "FloorCollision", new Vector3(0f, -0.14f, 0f), new Vector3(WorkshopBayWidth, 0.28f, 16f));
                Col(slice, "RearWallCollision", new Vector3(0f, 2.35f, 7.9f), new Vector3(WorkshopBayWidth, 4.7f, 0.3f));
                if (workshopConduit) Instantiate(workshopConduit, slice);
                if (workshopRoofOccluders != null && workshopRoofOccluders.Length > 0)
                {
                    var roof = workshopRoofOccluders[i % workshopRoofOccluders.Length];
                    if (roof) Instantiate(roof, slice);
                }
                Lamp(slice, "WarmFront", new Vector3(0f, 6f, -3.5f), 10f, 11f, 80f);
                Lamp(slice, "WarmRear", new Vector3(0f, 6f, 3.4f), 10f, 11f, 80f);
            }

            for (int i = 0; i <= WorkshopBays; i++)
            {
                float x = (i - WorkshopBays * 0.5f) * WorkshopBayWidth;
                Module(workshopBoundaryRear, x);
                if (i == 0 || i == WorkshopBays) Module(workshopBoundaryFront, x);
            }

            float endX = (WorkshopBays * WorkshopBayWidth + WorkshopEndWidth) * 0.5f;
            foreach (var (prefab, x) in new[] { (workshopOfficeEnd, -endX), (workshopStorageEnd, endX) })
            {
                var end = Module(prefab, x)?.transform;
                if (!end) continue;
                Col(end, "EndFloorCollision", new Vector3(0f, -0.14f, 0f), new Vector3(WorkshopEndWidth, 0.28f, 16f));
                Col(end, "EndWallCollision", new Vector3(x < 0f ? -1.9f : 1.9f, 3.8f, 0f), new Vector3(0.24f, 7.6f, 16f));
                Col(end, "EndRearCollision", new Vector3(0f, 3.8f, 7.9f), new Vector3(WorkshopEndWidth, 7.6f, 0.3f));
                Lamp(end, "EndWarmFill", new Vector3(0f, 5.4f, 1f), 6f, 10f, 80f);
            }

            // Solid exterior roof & fascia shell around the interior workshop modules
            float totalW = WorkshopBays * WorkshopBayWidth + WorkshopEndWidth * 2f + 0.6f;
            float lift = localPos.y;
            Box(hall, "ExteriorRoof", new Vector3(0f, 8.15f, 0f), new Vector3(totalW, 0.45f, 16.6f), paintDarkMaterial, collider: false);
            Box(hall, "ExteriorFasciaFront", new Vector3(0f, 7.2f, -8.15f), new Vector3(totalW, 1.5f, 0.35f), paintDarkMaterial, collider: false);
            Box(hall, "ExteriorFasciaTrim", new Vector3(0f, 6.42f, -8.25f), new Vector3(totalW, 0.22f, 0.18f), paintRedMaterial, collider: false);
            Box(hall, "ExteriorRearShell", new Vector3(0f, 4.1f - lift * 0.5f, 8.15f), new Vector3(totalW, 8.2f + lift, 0.35f), paintDarkMaterial, collider: false);
            Box(hall, "ExteriorWestShell", new Vector3(-totalW * 0.5f, 4.1f - lift * 0.5f, 0f), new Vector3(0.35f, 8.2f + lift, 16.6f), paintDarkMaterial, collider: false);
            Box(hall, "ExteriorEastShell", new Vector3(totalW * 0.5f, 4.1f - lift * 0.5f, 0f), new Vector3(0.35f, 8.2f + lift, 16.6f), paintDarkMaterial, collider: false);

            // Solid plinth under the raised workshop and a smooth driveable entry ramp across all 4 bays
            if (lift > 0.01f)
            {
                Box(hall, "FoundationPlinth", new Vector3(0f, -lift * 0.5f, 0f), new Vector3(totalW, lift, 16.2f), paintDarkMaterial, collider: false);
                CreateRamp(hall, "EntryRamp", new Vector3(0f, -lift, -8.0f), WorkshopBays * WorkshopBayWidth + 0.4f, 2.8f, lift,
                    concreteMaterial, asphaltSurface);
            }
        }

        static void CreateRamp(Transform parent, string name, Vector3 topEdgeCenter, float width, float depth, float height,
            Material material, DriveSurface driveSurface)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = topEdgeCenter;

            float hw = width * 0.5f;
            // Ramp slopes from y=0 at z=-depth (paddock pad) up to y=height at z=0 (workshop floor)
            var mesh = new Mesh { name = name + "_Mesh" };
            if (!Application.isPlaying) mesh.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;

            var verts = new[]
            {
                // Top sloped face (0..3)
                new Vector3(-hw, 0f, -depth),
                new Vector3(-hw, height, 0f),
                new Vector3(hw, height, 0f),
                new Vector3(hw, 0f, -depth),
                // Left side triangle (4..6)
                new Vector3(-hw, 0f, -depth),
                new Vector3(-hw, 0f, 0f),
                new Vector3(-hw, height, 0f),
                // Right side triangle (7..9)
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

            // Visual canopy & glowing pad border
            Box(bayRoot, "CanopyRoof", new Vector3(0f, 4.3f, 0f), new Vector3(11f, 0.35f, 8.5f), paintDarkMaterial, collider: false);
            foreach (var sx in new[] { -5.1f, 5.1f })
            foreach (var sz in new[] { -3.9f, 3.9f })
                Box(bayRoot, "Pillar", new Vector3(sx, 2.15f, sz), new Vector3(0.32f, 4.3f, 0.32f), paintYellowMaterial, collider: true);

            Strip(bayRoot, "PadBorderN", new Vector3(0f, 0.025f, 3.2f), new Vector3(8.4f, 0.02f, 0.3f), 0f, glowMaterial ? glowMaterial : paintYellowMaterial);
            Strip(bayRoot, "PadBorderS", new Vector3(0f, 0.025f, -3.2f), new Vector3(8.4f, 0.02f, 0.3f), 0f, glowMaterial ? glowMaterial : paintYellowMaterial);

            var pad = new GameObject("TireBayPad").transform;
            pad.SetParent(bayRoot, false);
            pad.localPosition = Vector3.zero;

            var label = ArenaKit.Label(bayRoot, "TireBayLabel", bayRoot.position + Vector3.up * 3.8f, Quaternion.identity,
                Loc.T("lobby.tires.off"), 0.032f, new Color(1f, 0.85f, 0.25f));
            var component = bayRoot.gameObject.AddComponent<LobbyTireBay>();
            component.Configure(pad, 4.2f, label);
        }

        void BuildProps(Transform root)
        {
            var props = new GameObject("Props").transform;
            props.SetParent(root, false);

            // Drift Park perimeter tire barriers (north and east edges so drift cars stay framed)
            if (tireBarrierPrefab)
            {
                for (float x = 32f; x <= 84f; x += 6.5f)
                    PlaceProp(props, tireBarrierPrefab, new Vector3(x, 0f, 57.5f), 0f, loose: false);
                for (float z = 0f; z <= 52f; z += 6.5f)
                    PlaceProp(props, tireBarrierPrefab, new Vector3(89.5f, 0f, z), 90f, loose: false);
                for (float z = 24f; z <= 52f; z += 6.5f)
                    PlaceProp(props, tireBarrierPrefab, new Vector3(26.5f, 0f, z), 90f, loose: false);
            }

            // Loose knockable drift clipping cones around both donut rings & entry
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

            // Pit workshop & tire bay garage tools
            if (tireRackPrefab)
            {
                PlaceProp(props, tireRackPrefab, new Vector3(19f, 0f, 4.5f), 180f, loose: false);
                PlaceProp(props, tireRackPrefab, new Vector3(9f, 0f, 4.5f), 180f, loose: false);
            }
            if (toolChestPrefab)
            {
                PlaceProp(props, toolChestPrefab, new Vector3(11.5f, 0f, 4.5f), 180f, loose: false);
                PlaceProp(props, toolChestPrefab, new Vector3(-24f, 0f, 12f), 90f, loose: false);
            }

            // Floodlights lighting up the paddock & drift park
            if (floodlightPrefab)
            {
                PlaceProp(props, floodlightPrefab, new Vector3(27f, 0f, 56f), 135f, loose: false);
                PlaceProp(props, floodlightPrefab, new Vector3(88f, 0f, 56f), -135f, loose: false);
                PlaceProp(props, floodlightPrefab, new Vector3(88f, 0f, -4f), -45f, loose: false);
                PlaceProp(props, floodlightPrefab, new Vector3(-32f, 0f, 18f), 180f, loose: false);
            }

            // Service tents & flags for motorsport paddock atmosphere
            if (serviceTentPrefab)
            {
                PlaceProp(props, serviceTentPrefab, new Vector3(-6f, 0f, 20f), 180f, loose: false);
                PlaceProp(props, serviceTentPrefab, new Vector3(8f, 0f, 20f), 180f, loose: false);
            }
            if (flagBannerPrefab)
            {
                foreach (float x in new[] { -34f, -26f, 4f, 24f, 34f, 82f })
                    PlaceProp(props, flagBannerPrefab, new Vector3(x, 0f, -24.5f), 0f, loose: false);
            }
            if (sponsorBarrierPrefab)
            {
                for (float x = -80f; x <= -36f; x += 6f)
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

            var spawns = new Transform[8];
            for (int i = 0; i < 8; i++)
            {
                int col = i % 4;
                int row = i / 4;
                var go = new GameObject($"LobbySpawn_{i + 1}");
                go.transform.SetParent(spawnRoot, false);
                go.transform.localPosition = new Vector3(-22f + col * 9f, 0.35f, row == 0 ? -12.5f : -19.5f);
                go.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // facing East toward pit exit & drift park
                spawns[i] = go.transform;
            }
            return spawns;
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

        static void Strip(Transform parent, string name, Vector3 localPos, Vector3 size, float yaw, Material material)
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
