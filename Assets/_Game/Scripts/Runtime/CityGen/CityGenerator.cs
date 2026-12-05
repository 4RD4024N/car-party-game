using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Modes;
using UnityEngine;

namespace CarParty.CityGen
{
    /// <summary>
    /// Builds a generated city (<see cref="CityMapDefinition"/>) into its "Generated" child, with Hırsız Polis' loot bags, drop-off
    /// zones, starts and put-back points linked into the Playground's mode (<see cref="MapLinks"/>). With Build On Load the scene keeps
    /// only this component: the city is built as the scene loads, on every machine alike, and freed with it.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-500)]
    public class CityGenerator : MonoBehaviour
    {
        public const string GeneratedRootName = "Generated";
        const string CityName = "City", ModeName = "CopsAndRobbers";

        [SerializeField] CityMapDefinition definition;
        [Tooltip("Build when the scene loads (play mode and builds) and never save what is built.")]
        [SerializeField] bool buildOnLoad = true;
        [Tooltip("Make Hırsız Polis' loot, zones, starts and map links.")]
        [SerializeField] bool copsSetup = true;
        [Tooltip("The loot bag model (Art/Props/LootBag.fbx) and the palette it is shown in.")]
        [SerializeField] GameObject lootBag;
        [SerializeField] Material lootPalette;

        readonly List<Object> owned = new();

        public CityMapDefinition Definition
        {
            get => definition;
            set => definition = value;
        }

        public bool BuildOnLoad
        {
            get => buildOnLoad;
            set => buildOnLoad = value;
        }

        public void SetLootBag(GameObject model, Material palette)
        {
            lootBag = model;
            lootPalette = palette;
        }

        public CityLayout LastLayout { get; private set; }

        void Awake()
        {
            if (!buildOnLoad || !Application.isPlaying) return;
            Generate();
            var city = transform.Find(GeneratedRootName + "/" + CityName);
            if (!city) return;
            foreach (var part in new[] { CityBuilder.GroundName, CityBuilder.BuildingsName, CityBuilder.PropsName, CityBuilder.EdgeName })
            {
                var child = city.Find(part);
                if (child) StaticBatchingUtility.Combine(child.gameObject);
            }
        }

#if UNITY_EDITOR
        void OnEnable()
        {
            if (!buildOnLoad || Application.isPlaying) return;
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this && isActiveAndEnabled && !Application.isPlaying && !UnityEditor.BuildPipeline.isBuildingPlayer
                    && definition && !transform.Find(GeneratedRootName))
                    Generate();
            };
        }
#endif

        void OnDestroy()
        {
            var root = transform.Find(GeneratedRootName);
            if (root)
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                    if (filter.sharedMesh && filter.sharedMesh.name.StartsWith("Combined Mesh") && !owned.Contains(filter.sharedMesh))
                        owned.Add(filter.sharedMesh);
            FreeOwned();
        }

        void FreeOwned()
        {
            foreach (var o in owned)
                if (o) Destroy(o);
            owned.Clear();
        }

        public CityLayout Generate()
        {
            Clear();
            if (!definition) return null;
            var layout = CityLayoutPlanner.Plan(definition);
            LastLayout = layout;

            var root = new GameObject(GeneratedRootName).transform;
            root.SetParent(transform, false);
            var city = new GameObject(CityName).transform;
            city.SetParent(root, false);
            var visuals = FindAnyObjectByType<CarVisuals>();
            CityBuilder.Build(layout, city, visuals ? visuals.Library : null, owned);
            if (copsSetup) Cops(layout, root);

            if (!Application.isPlaying)
            {
                const HideFlags notSaved = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags |= notSaved;
            }
            return layout;
        }

        public void Clear()
        {
            var old = transform.Find(GeneratedRootName);
            if (old) Destroy(old.gameObject);
            FreeOwned();
        }

        void Cops(CityLayout layout, Transform root)
        {
            var mode = new GameObject(ModeName).transform;
            mode.SetParent(root, false);
            Vector3 origin = transform.position;
            Transform Marker(string name, Vector3 local, float yaw)
            {
                var t = new GameObject(name).transform;
                t.SetParent(mode, false);
                t.SetPositionAndRotation(origin + local, Quaternion.Euler(0f, yaw, 0f));
                return t;
            }
            Vector3 V3(Vector2 p) => new(p.x, 0f, p.y);

            var cops = layout.copSpawns.Select((p, i) => Marker($"MK_SPAWN_COP_{i + 1:00}", p.position, p.yaw)).ToList();
            var robbers = layout.robberSpawns.Select((p, i) => Marker($"MK_SPAWN_ROBBER_{i + 1:00}", p.position, p.yaw)).ToList();
            var respawns = layout.respawns.Select((p, i) => Marker($"MK_RESPAWN_{i + 1:00}", p.position, p.yaw)).ToList();
            var lootPoints = layout.loot.Select((p, i) => Marker($"MK_LOOT_{i + 1:00}", V3(p), 0f)).ToList();

            var beam = ArenaKit.Glow(new Color(1f, 0.75f, 0.2f, 0.35f), 1.6f);
            var glow = ArenaKit.Glow(new Color(0.2f, 1f, 0.35f, 0.3f), 1.4f);
            owned.Add(beam);
            owned.Add(glow);

            var bags = new List<Object>();
            for (int i = 0; i < lootPoints.Count; i++)
            {
                var bag = new GameObject($"Loot_{i + 1:00}");
                bag.transform.SetParent(mode, false);
                bag.transform.position = lootPoints[i].position;
                // LootState spins the first child
                Sack(bag.transform);
                Visual(PrimitiveType.Cylinder, "Beam", bag.transform, new Vector3(0f, 14f, 0f), new Vector3(0.8f, 14f, 0.8f), beam);
                bag.SetActive(false);
                bags.Add(bag);
            }

            var zones = new List<Object>();
            var looks = new List<Object>();
            void Zone(string name, CityZone zone)
            {
                var marker = Marker("Zone_" + name, V3(zone.at), zone.yaw);
                // CopsAndRobbersMode.DropRadius: scale * 0.5 + 1
                marker.localScale = Vector3.one * Mathf.Max(1.6f, (zone.radius - 1f) * 2f);
                zones.Add(marker);
                var look = new GameObject("DropZone_" + name);
                look.transform.SetParent(mode, false);
                look.transform.position = origin + V3(zone.at);
                Visual(PrimitiveType.Cylinder, "Ring", look.transform, new Vector3(0f, 0.12f, 0f), new Vector3(zone.radius * 2f, 0.04f, zone.radius * 2f), glow);
                Visual(PrimitiveType.Cylinder, "Column", look.transform, new Vector3(0f, 3f, 0f), new Vector3(zone.radius * 2f, 3f, zone.radius * 2f), glow);
                look.SetActive(false);
                looks.Add(look);
            }
            // the mode tells the hideout by its nearness to the robbers' starts
            if (layout.hideout != null) Zone("MK_HIDEOUT", layout.hideout);
            for (int i = 0; i < layout.escapes.Count; i++) Zone($"MK_ESCAPE_{i + 1:00}", layout.escapes[i]);

            var mixed = new List<Object>();
            for (int i = 0; i < 4; i++)
            {
                if (i < cops.Count) mixed.Add(cops[i]);
                if (i < robbers.Count) mixed.Add(robbers[i]);
            }
            string modeType = $"{typeof(CopsAndRobbersMode).FullName}, {typeof(CopsAndRobbersMode).Assembly.GetName().Name}";
            string lootType = $"{typeof(LootState).FullName}, {typeof(LootState).Assembly.GetName().Name}";
            MapLinks.Link Link(string component, string field, IEnumerable<Object> values) =>
                new() { target = "GameSystems", component = component, field = field, array = true, values = values.ToArray() };
            // built inactive so the links wake only once filled in (they are made in Awake when built on load)
            var linksObject = new GameObject("MapLinks");
            linksObject.SetActive(false);
            linksObject.transform.SetParent(mode, false);
            var links = linksObject.AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                Link(lootType, "loot", bags),
                Link(lootType, "dropZones", looks),
                Link(modeType, "spawnPoints", mixed),
                Link(modeType, "copSpawns", cops.Cast<Object>()),
                Link(modeType, "robberSpawns", robbers.Cast<Object>()),
                Link(modeType, "lootPoints", lootPoints.Cast<Object>()),
                Link(modeType, "dropZones", zones),
                Link(modeType, "respawnPoints", respawns.Cast<Object>()),
            });
            // in the editor's preview the links would write into the open Playground
            if (Application.isPlaying) linksObject.SetActive(true);
        }

        void Sack(Transform bag)
        {
            if (lootBag)
            {
                var model = Instantiate(lootBag, bag, false);
                model.name = "PropModel";
                model.transform.SetLocalPositionAndRotation(new Vector3(0f, 0.15f, 0f), Quaternion.identity);
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
                if (lootPalette)
                    foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = lootPalette;
                return;
            }
            var sack = new GameObject("Sack").transform;
            sack.SetParent(bag, false);
            Visual(PrimitiveType.Sphere, "Bag", sack, new Vector3(0f, 0.5f, 0f), new Vector3(1.2f, 1f, 1.2f), ArenaKit.Lit(new Color(0.55f, 0.42f, 0.25f)));
        }

        static void Visual(PrimitiveType type, string name, Transform parent, Vector3 local, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static new void Destroy(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
