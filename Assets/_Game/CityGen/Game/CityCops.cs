using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes;
using UnityEngine;

namespace CarParty.Cities.Game
{
    /// <summary>Makes a <see cref="CityMap"/> a Hırsız Polis map: its starts, hideout, ways out and loot, handed to the Playground's mode through <see cref="MapLinks"/>.</summary>
    [RequireComponent(typeof(CityMap))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-490)]
    public class CityCops : MonoBehaviour
    {
        const string RootName = "CopsAndRobbers";

        [SerializeField] GameObject lootBag;
        [SerializeField] Material lootPalette;

        readonly List<Object> owned = new();

        public CityCopsPlan Points { get; private set; }

        public void SetLootBag(GameObject model, Material palette)
        {
            lootBag = model;
            lootPalette = palette;
        }

        void Awake() => Build();

        void OnDestroy()
        {
            foreach (var o in owned)
                if (o) Destroy(o);
            owned.Clear();
        }

        CityPlan plan;
        Transform root;

        void Build()
        {
            var map = GetComponent<CityMap>();
            plan = map.Plan;
            if (plan == null)
            {
                Debug.LogError("[City] No city to play Hırsız Polis in.", this);
                return;
            }
            Debug.Log($"[City] {map.Definition.displayName}, seed {map.Definition.seed}: plan {plan.Hash():X8}.");
            Points = map.Cops ?? new CityCopsPlan(plan, map.Definition.seed);
            foreach (var problem in Points.problems) Debug.LogWarning("[City] Hırsız Polis: " + problem, this);

            root = new GameObject(RootName).transform;
            root.SetParent(transform, false);
            var streets = root.gameObject.AddComponent<StreetMap>();
            foreach (var road in plan.roads)
                if (!road.outside && RoadSizes.Drivable(road.kind)) streets.Add(road.line, road.Half);
            var cops = Points.police.Select((p, i) => Marker($"MK_SPAWN_COP_{i + 1:00}", p.at, p.front)).ToList();
            var robbers = Points.robbers.Select((p, i) => Marker($"MK_SPAWN_ROBBER_{i + 1:00}", p.at, p.front)).ToList();
            var respawns = Points.roads.Select((p, i) => Marker($"MK_RESPAWN_{i + 1:000}", p.at, p.front)).ToList();
            var loot = Points.loot.Select((p, i) => Marker($"MK_LOOT_{i + 1:00}", p, Vector2.up)).ToList();

            var beam = Own(ArenaKit.Glow(new Color(1f, 0.75f, 0.2f, 0.35f), 1.6f));
            var glow = Own(ArenaKit.Glow(new Color(0.2f, 1f, 0.35f, 0.3f), 1.4f));
            var bags = loot.Select((at, i) => Bag(i, at.position, beam)).ToList();
            var zones = new List<Object>();
            var looks = new List<Object>();
            // the mode knows the hideout by its nearness to the robbers' starts
            Zone("MK_HIDEOUT", Points.hideout, Points.hideoutRadius, glow, zones, looks);
            for (int i = 0; i < Points.escapes.Count; i++) Zone($"MK_ESCAPE_{i + 1:00}", Points.escapes[i].at, Points.escapes[i].radius, glow, zones, looks);

            var mixed = new List<Object>();
            for (int i = 0; i < CityCopsPlan.Starts; i++)
            {
                if (i < cops.Count) mixed.Add(cops[i]);
                if (i < robbers.Count) mixed.Add(robbers[i]);
            }

            string Name(System.Type type) => $"{type.FullName}, {type.Assembly.GetName().Name}";
            MapLinks.Link Link(System.Type component, string field, IEnumerable<Object> values) =>
                new() { target = "GameSystems", component = Name(component), field = field, array = true, values = values.ToArray() };
            // asleep until it is filled in: it hands the links over in its Awake
            var links = new GameObject("MapLinks");
            links.SetActive(false);
            links.transform.SetParent(root, false);
            links.AddComponent<MapLinks>().SetLinks(new List<MapLinks.Link>
            {
                Link(typeof(LootState), "loot", bags),
                Link(typeof(LootState), "dropZones", looks),
                Link(typeof(CopsAndRobbersMode), "spawnPoints", mixed),
                Link(typeof(CopsAndRobbersMode), "copSpawns", cops),
                Link(typeof(CopsAndRobbersMode), "robberSpawns", robbers),
                Link(typeof(CopsAndRobbersMode), "lootPoints", loot),
                Link(typeof(CopsAndRobbersMode), "dropZones", zones),
                Link(typeof(CopsAndRobbersMode), "respawnPoints", respawns),
            });
            links.SetActive(true);
        }

        T Own<T>(T thing) where T : Object
        {
            owned.Add(thing);
            return thing;
        }

        // what a car stands on there: the street, or a block's raised ground
        float Ground(Vector2 p) => plan.Height(p) + (plan.blocks.Any(b => b.kerb.Count > 2 && CityGeometry.Inside(b.kerb, p)) ? CityMeshBuilder.PlotHeight : 0f);

        Transform Marker(string name, Vector2 at, Vector2 front)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            t.SetLocalPositionAndRotation(new Vector3(at.x, Ground(at), at.y), Quaternion.LookRotation(new Vector3(front.x, 0f, front.y)));
            return t;
        }

        Object Bag(int index, Vector3 at, Material beam)
        {
            var bag = new GameObject($"Loot_{index + 1:00}");
            bag.transform.SetParent(root, false);
            bag.transform.position = at;
            // LootState spins the first child
            if (lootBag)
            {
                var model = Instantiate(lootBag, bag.transform, false);
                model.name = "PropModel";
                model.transform.SetLocalPositionAndRotation(new Vector3(0f, 0.15f, 0f), Quaternion.identity);
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
                if (lootPalette)
                    foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = lootPalette;
            }
            Look(PrimitiveType.Cylinder, "Beam", bag.transform, new Vector3(0f, 14f, 0f), new Vector3(0.8f, 14f, 0.8f), beam);
            bag.SetActive(false);
            return bag;
        }

        void Zone(string name, Vector2 at, float radius, Material glow, List<Object> zones, List<Object> looks)
        {
            var marker = Marker(name, at, Vector2.up);
            // CopsAndRobbersMode.DropRadius: scale * 0.5 + 1
            marker.localScale = Vector3.one * Mathf.Max(1.6f, (radius - 1f) * 2f);
            zones.Add(marker);
            var look = new GameObject("DropZone_" + name);
            look.transform.SetParent(root, false);
            look.transform.localPosition = marker.localPosition;
            // lies on the hill
            const float e = 4f;
            var up = new Vector3(plan.Height(at - Vector2.right * e) - plan.Height(at + Vector2.right * e), 2f * e, plan.Height(at - Vector2.up * e) - plan.Height(at + Vector2.up * e));
            look.transform.localRotation = Quaternion.FromToRotation(Vector3.up, up);
            Look(PrimitiveType.Cylinder, "Ring", look.transform, new Vector3(0f, 0.2f, 0f), new Vector3(radius * 2f, 0.04f, radius * 2f), glow);
            Look(PrimitiveType.Cylinder, "Column", look.transform, new Vector3(0f, 3f, 0f), new Vector3(radius * 2f, 3f, radius * 2f), glow);
            look.SetActive(false);
            looks.Add(look);
        }

        static void Look(PrimitiveType type, string name, Transform parent, Vector3 at, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
