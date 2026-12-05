using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Modes;
using UnityEngine;

namespace CarParty.CityGen
{
    /// <summary>A generated city as Trafikte Saklambaç's map: built in code on every machine from the definition (same seed, same city), its streets become the <see cref="TrafficCity"/>'s lanes.</summary>
    public static class CityGenTraffic
    {
        public static void Build(TrafficCity city, CityMapDefinition definition, CarModelLibrary library)
        {
            var layout = CityLayoutPlanner.Plan(definition);
            if (layout.nodes.Count > city.Out.Length)
            {
                Debug.LogError($"[CityGen] {definition.name}: {layout.nodes.Count} crossings, TrafficCity holds {city.Out.Length}.");
                return;
            }
            Vector3 center = city.Center;
            Vector3 World(Vector2 p) => center + new Vector3(p.x, 0f, p.y);

            city.Nodes.Clear();
            city.Lanes.Clear();
            foreach (var list in city.Out) list.Clear();
            city.HiderSpawns.Clear();
            city.HunterSpawns.Clear();
            foreach (var node in layout.nodes) city.Nodes.Add(World(node));
            for (int i = 0; i < layout.lanes.Count; i++)
            {
                var source = layout.lanes[i];
                var dir = new Vector3(source.dir.x, 0f, source.dir.y);
                city.Lanes.Add(new TrafficCity.Lane
                {
                    index = i,
                    from = source.from,
                    to = source.to,
                    start = World(source.start),
                    end = World(source.end),
                    dir = dir,
                    right = new Vector3(dir.z, 0f, -dir.x),
                    length = source.length,
                });
            }
            for (int n = 0; n < layout.outLanes.Count; n++) city.Out[n].AddRange(layout.outLanes[n]);
            foreach (var p in layout.hiderSpawns) city.HiderSpawns.Add(new Pose(center + p.position, p.Rotation));
            foreach (var p in layout.copSpawns) city.HunterSpawns.Add(new Pose(center + p.position, p.Rotation));

            var root = ArenaKit.Root("TrafficCity");
            var container = new GameObject("City").transform;
            container.SetParent(root, false);
            container.position = center;
            var owned = new List<Object>();
            CityBuilder.Build(layout, container, library, owned);
            root.gameObject.AddComponent<CityGenOwned>().Take(owned);

            var navParent = new GameObject("NavPoints").transform;
            navParent.SetParent(root, false);
            var nav = new List<Transform>();
            foreach (var p in layout.nav)
            {
                var t = new GameObject("Nav").transform;
                t.SetParent(navParent, false);
                t.position = World(p);
                nav.Add(t);
            }
            city.AdoptPreset(root, World(layout.station), nav, null);
        }
    }
}
