using System.Collections.Generic;
using CarParty.Core;
using CarParty.Impact;
using CarParty.Modes;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>After every build, makes a generated track raceable: gates, grid, a <see cref="RaceTrackSet"/>, map links and impact surfaces.</summary>
    [DisallowMultipleComponent]
    public class TrackRaceSetup : MonoBehaviour, ITrackBuildStep
    {
        const string RaceRootName = "Race";

        [Tooltip("Shown as the track's name in the race.")]
        [SerializeField] string trackName = "Yeni Pist";

        public string TrackName => string.IsNullOrWhiteSpace(trackName) ? name : trackName;

        public void OnTrackBuilt(TrackGenerator generator, TrackBuildResult result, IReadOnlyList<GameObject> roadChunks)
        {
            TagImpacts(result);

            var generated = generator.transform.Find(TrackGenerator.GeneratedRootName);
            var old = generated ? generated.Find(RaceRootName) : null;
            if (old) Remove(old.gameObject);
            var layout = result.race;
            if (!generated || layout == null || layout.gates.Length == 0) return;

            var root = new GameObject(RaceRootName).transform;
            root.SetParent(generated, false);

            // poses are in the generator's space and the objects live under it
            Physics.SyncTransforms(); // the arches and the paint measure the road just built
            var gates = new Transform[layout.gates.Length];
            var banners = new Renderer[layout.gates.Length];
            for (int i = 0; i < gates.Length; i++)
            {
                var gate = new GameObject(i == 0 ? "Gate_Start" : $"Gate_{i}").transform;
                gate.SetParent(root, false);
                gate.SetLocalPositionAndRotation(layout.gates[i].position, layout.gates[i].rotation);
                gates[i] = gate;
                banners[i] = RaceGateKit.Arch(gate, i, layout.gateLegLeft[i], layout.gateLegRight[i]);
            }

            var spawns = new Transform[layout.spawns.Length];
            for (int i = 0; i < spawns.Length; i++)
            {
                var spawn = new GameObject($"Spawn_{i + 1}").transform;
                spawn.SetParent(root, false);
                spawn.SetLocalPositionAndRotation(layout.spawns[i].position, layout.spawns[i].rotation);
                spawns[i] = spawn;
            }
            RaceGateKit.StartPaint(root, gates[0], layout.startLeft, layout.startRight, spawns);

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

            // built inactive so the links wake up only once filled in (matters when built on load)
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

        /// <summary>What the barriers, bridges and loose things sound and feel like when hit.</summary>
        internal static void TagImpacts(TrackBuildResult result)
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

        static void Remove(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
