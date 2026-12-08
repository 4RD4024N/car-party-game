using System.Collections.Generic;
using CarParty.Core;
using CarParty.Impact;
using CarParty.Modes;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen.Game
{
    /// <summary>
    /// After every build, makes the map a combat race track: gates, grid and the bots' path in a <see cref="RaceTrackSet"/>,
    /// boxes, pads and corridor in a <see cref="CombatTrackData"/> beside it, boost pads on the road, impact surfaces, and
    /// the map link that hands the set to the combat race when the scene loads.
    /// </summary>
    [DisallowMultipleComponent]
    public class CombatRaceSetup : MonoBehaviour, ICombatBuildStep
    {
        const string RaceRootName = "Race";
        const float GateHeight = 5f;

        [Tooltip("Shown as the track's name in the race.")]
        [SerializeField] string trackName = "Yeni Harita";
        [SerializeField] Material pillarMaterial, bannerMaterial, padMaterial;

        public string TrackName => string.IsNullOrWhiteSpace(trackName) ? name : trackName;

        public void SetLook(string shownName, Material pillar, Material banner, Material pad)
        {
            trackName = shownName;
            pillarMaterial = pillar;
            bannerMaterial = banner;
            padMaterial = pad;
        }

        public RaceLayout LastLayout { get; private set; }
        public RaceExtras LastExtras { get; private set; }

        public void OnCombatBuilt(CombatBuild build)
        {
            var plan = build.plan;
            var issues = new List<TrackIssue>();
            var layout = RaceLayoutPlanner.Plan(plan.line, plan.analysis, plan.sections, plan.definition.race, issues);
            plan.issues.AddRange(issues);
            LastLayout = layout;
            if (layout.gates.Length == 0) return;
            var extras = RaceExtrasPlanner.Plan(plan);
            LastExtras = extras;

            var root = new GameObject(RaceRootName).transform;
            root.SetParent(build.root, false);
            var toWorld = build.generator.transform;

            var gates = new Transform[layout.gates.Length];
            var banners = new Renderer[layout.gates.Length];
            for (int i = 0; i < gates.Length; i++)
            {
                var gate = new GameObject(i == 0 ? "Gate_Start" : $"Gate_{i}").transform;
                gate.SetParent(root, false);
                gate.SetLocalPositionAndRotation(layout.gates[i].position, layout.gates[i].rotation);
                float half = layout.gateHalfWidths[i];
                for (int side = -1; side <= 1; side += 2)
                {
                    var pillar = Primitive(PrimitiveType.Cylinder, "Pillar", gate, pillarMaterial);
                    pillar.localPosition = new Vector3(side * half, GateHeight * 0.5f, 0f);
                    pillar.localScale = new Vector3(0.6f, GateHeight * 0.5f, 0.6f);
                }
                var banner = Primitive(PrimitiveType.Cube, "Banner", gate, bannerMaterial);
                banner.localPosition = new Vector3(0f, GateHeight, 0f);
                banner.localScale = new Vector3(half * 2f + 0.5f, 1.2f, 0.4f);
                gates[i] = gate;
                banners[i] = banner.GetComponent<Renderer>();
            }

            var spawns = new Transform[layout.spawns.Length];
            for (int i = 0; i < spawns.Length; i++)
            {
                var spawn = new GameObject($"Spawn_{i + 1}").transform;
                spawn.SetParent(root, false);
                spawn.SetLocalPositionAndRotation(layout.spawns[i].position, layout.spawns[i].rotation);
                spawns[i] = spawn;
            }

            var path = new Vector3[layout.path.Length];
            for (int i = 0; i < path.Length; i++) path[i] = toWorld.TransformPoint(layout.path[i]);
            float fallY = toWorld.TransformPoint(new Vector3(0f, layout.fallY, 0f)).y;

            var set = root.gameObject.AddComponent<RaceTrackSet>();
            set.SetTracks(new RaceTrackSet.Track
            {
                name = TrackName,
                gates = gates,
                gateHalfWidths = (float[])layout.gateHalfWidths.Clone(),
                banners = banners,
                spawns = spawns,
                fallY = fallY,
                path = path,
                gatePathIndex = (int[])layout.gatePathIndex.Clone(),
            });
            root.gameObject.AddComponent<CombatTrackData>().Set(Spots(extras, toWorld), Pads(extras, toWorld),
                Points(extras.corridor, toWorld), (float[])extras.corridorHalfWidth.Clone(), Falls(plan, toWorld));
            BuildPads(root, extras);
            TagSurfaces(build);
            var railings = 0;
            foreach (var (thing, role) in build.props)
                if (thing && role == CombatRoles.Railing)
                {
                    thing.AddComponent<BreakableRailing>();
                    ImpactSurfaceTag.Set(thing, ImpactSurface.MetalBarrier);
                    railings++;
                }
            if (railings > 0)
            {
                build.root.gameObject.AddComponent<CombatRoundReset>();
                build.root.gameObject.AddComponent<RailingSweep>();
            }

            // built inactive so the links wake up only once filled in (matters when built on load)
            var linksObject = new GameObject("MapLinks");
            linksObject.SetActive(false);
            linksObject.transform.SetParent(root, false);
            linksObject.AddComponent<MapLinks>().SetLinks(new List<MapLinks.Link>
            {
                new()
                {
                    target = "GameSystems",
                    component = $"{typeof(CombatRaceMode).FullName}, {typeof(CombatRaceMode).Assembly.GetName().Name}",
                    index = 0,
                    field = "tracks",
                    array = false,
                    values = new Object[] { set },
                },
            });
            linksObject.SetActive(true);
        }

        static CombatTrackData.Spot[] Spots(RaceExtras extras, Transform toWorld)
        {
            var spots = new CombatTrackData.Spot[extras.spots.Count];
            for (int i = 0; i < spots.Length; i++)
                spots[i] = new CombatTrackData.Spot
                {
                    position = toWorld.TransformPoint(extras.spots[i].position),
                    kind = extras.spots[i].reward ? CombatTrackData.SpotKind.Reward : CombatTrackData.SpotKind.Row,
                    airborne = extras.spots[i].airborne,
                };
            return spots;
        }

        static CombatTrackData.Pad[] Pads(RaceExtras extras, Transform toWorld)
        {
            var pads = new CombatTrackData.Pad[extras.pads.Count];
            for (int i = 0; i < pads.Length; i++)
                pads[i] = new CombatTrackData.Pad
                {
                    position = toWorld.TransformPoint(extras.pads[i].position),
                    forward = toWorld.TransformDirection(extras.pads[i].forward),
                    halfLength = extras.pads[i].halfLength,
                    halfWidth = extras.pads[i].halfWidth,
                };
            return pads;
        }

        static CombatTrackData.FallBox[] Falls(CombatPlan plan, Transform toWorld)
        {
            var boxes = new CombatTrackData.FallBox[plan.fallZones.Count];
            for (int i = 0; i < boxes.Length; i++)
                boxes[i] = new CombatTrackData.FallBox
                {
                    centre = toWorld.TransformPoint(plan.fallZones[i].centre),
                    halfSize = plan.fallZones[i].halfSize,
                    forward = toWorld.TransformDirection(plan.fallZones[i].forward),
                };
            return boxes;
        }

        static Vector3[] Points(Vector3[] local, Transform toWorld)
        {
            var world = new Vector3[local?.Length ?? 0];
            for (int i = 0; i < world.Length; i++) world[i] = toWorld.TransformPoint(local[i]);
            return world;
        }

        void BuildPads(Transform root, RaceExtras extras)
        {
            for (int i = 0; i < extras.pads.Count; i++)
            {
                var pad = extras.pads[i];
                var go = new GameObject($"BoostPad_{i + 1}");
                go.transform.SetParent(root, false);
                go.transform.SetLocalPositionAndRotation(pad.position, Quaternion.LookRotation(pad.forward, pad.up));
                go.AddComponent<MeshFilter>().sharedMesh = BoostPadMesh.Chevrons(pad.halfLength, pad.halfWidth);
                var meshRenderer = go.AddComponent<MeshRenderer>();
                meshRenderer.sharedMaterial = padMaterial;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // rocks ring like rock, trunks like wood
        static void TagSurfaces(CombatBuild build)
        {
            foreach (var (thing, role) in build.props)
            {
                if (!thing || role == CombatRoles.Railing) continue;
                ImpactSurfaceTag.Set(thing, ImpactSurface.Concrete);
                // a tyre on a rock throws grit, on a tank or a bunker scuffs concrete; untagged they read as asphalt and
                // left black skids across stone (the ramp's own material already says concrete)
                if (role == CombatRoles.Ramp || role == CombatRoles.Landmark) continue;
                var renderer = thing.GetComponentInChildren<Renderer>();
                string material = renderer && renderer.sharedMaterial ? renderer.sharedMaterial.name.ToLowerInvariant() : "";
                var ground = Surfaces.DriveSurfaceRegistry.Instance
                    ? Surfaces.DriveSurfaceRegistry.Instance.Find(material.Contains("rock") || material.Contains("stone") ? "Gravel" : "Concrete")
                    : null;
                if (ground) Surfaces.DriveSurfaceTag.Set(thing, ground);
            }
            var trees = build.root.Find("EdgeTrees");
            if (trees)
                foreach (Transform holder in trees) ImpactSurfaceTag.Set(holder.gameObject, ImpactSurface.Wood);
            var scattered = build.root.Find("ScatterColliders");
            if (scattered)
                foreach (Transform holder in scattered)
                    ImpactSurfaceTag.Set(holder.gameObject, holder.name.StartsWith("Rock") ? ImpactSurface.Concrete : ImpactSurface.Wood);
            if (build.terrain) ImpactSurfaceTag.Set(build.terrain.gameObject, ImpactSurface.Soft);
        }

        static Transform Primitive(PrimitiveType type, string name, Transform parent, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            var collider = go.GetComponent<Collider>();
            if (collider)
            {
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }
            if (material) go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }
    }
}
