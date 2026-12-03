using System.Collections.Generic;
using CarParty.Core;
using CarParty.Impact;
using CarParty.Modes;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>
    /// Makes a generated track raceable in the game's YARIŞ mode, after every build:
    /// <list type="bullet">
    /// <item>gate arches (two pillars and a banner, the shape <see cref="RaceTrackSet"/> fits to the road at run time),
    /// starting grid markers;</item>
    /// <item>a <see cref="RaceTrackSet"/> with the one track: gates, their widths, banners, grid, fall height and the racing
    /// line as the bots' path;</item>
    /// <item><see cref="MapLinks"/> that hand that set to the always-loaded <see cref="RaceMode"/> when this scene loads as a
    /// map, the way the game's own track scenes do;</item>
    /// <item>what the barriers are made of for impacts: tyres rubber, armco steel, concrete concrete.</item>
    /// </list>
    /// The scene still has to be on the race's map list: this component's inspector has the button for that.
    /// </summary>
    [DisallowMultipleComponent]
    public class TrackRaceSetup : MonoBehaviour, ITrackBuildStep
    {
        const string RaceRootName = "Race";
        const float GateHeight = 5f;

        [Tooltip("Shown as the track's name in the race.")]
        [SerializeField] string trackName = "Yeni Pist";
        [SerializeField] Material pillarMaterial, bannerMaterial;

        public string TrackName => string.IsNullOrWhiteSpace(trackName) ? name : trackName;

        public void OnTrackBuilt(TrackGenerator generator, TrackBuildResult result, IReadOnlyList<GameObject> roadChunks)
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
                if (!thing.GetComponent<LightProp>()) thing.AddComponent<LightProp>(); // knocked by cars, not met
            }
            if (result.loose.Count > 0)
            {
                // Back in place at every round's countdown.
                var debris = result.loose[0].thing.transform.parent;
                if (debris && !debris.GetComponent<TrackRoundReset>()) debris.gameObject.AddComponent<TrackRoundReset>();
            }

            var generated = generator.transform.Find(TrackGenerator.GeneratedRootName);
            var old = generated ? generated.Find(RaceRootName) : null;
            if (old) Remove(old.gameObject);
            var layout = result.race;
            if (!generated || layout == null || layout.gates.Length == 0) return;

            var root = new GameObject(RaceRootName).transform;
            root.SetParent(generated, false);

            // Gates: the poses are in the generator's space; their objects live under it, so local is right.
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
                banner.localScale = new Vector3(half * 2f + 0.5f, 1.2f, 0.4f); // ends inside the pillars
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

            // The race reads world positions: the path and fall height go out of the generator's space.
            var toWorld = generator.transform;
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

            // Hand the set to the always-loaded race when this scene loads as one of its maps (as the game's own track scenes do).
            // Built inactive: the links wake up (and tell the loading screen the map is ready) only once they are filled in,
            // which matters for a track built as its scene loads.
            var linksObject = new GameObject("MapLinks");
            linksObject.SetActive(false);
            linksObject.transform.SetParent(root, false);
            var links = linksObject.AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new()
                {
                    target = "GameSystems",
                    component = $"{typeof(RaceMode).FullName}, {typeof(RaceMode).Assembly.GetName().Name}",
                    index = 0,
                    field = "tracks",
                    array = false,
                    values = new Object[] { set },
                },
            });
            linksObject.SetActive(true);
        }

        static Transform Primitive(PrimitiveType type, string name, Transform parent, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            // Only a look: nothing in a gate stops a car.
            var collider = go.GetComponent<Collider>();
            if (collider) Remove(collider);
            if (material) go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        static void Remove(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
