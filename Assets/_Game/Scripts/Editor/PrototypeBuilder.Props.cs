using System.Linq;
using CarParty.Impact;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The modelled props (Assets/_Game/Art/Props, ArtSource/Props) and the football (Art/Arenas/FootballBall.fbx) dressed
    /// over the primitives that still carry the physics: the colliders, bodies and network ids stay, only the look
    /// changes. Used by the builders and by <see cref="ApplyPropModels"/> (Car Party → Update Playground From Models).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const string PropsFolder = Root + "/Art/Props";
        const string FootballBallPath = Root + "/Art/Arenas/FootballBall.fbx";
        const string PropModelName = "Model";

        /// <summary>
        /// Swaps the primitives in the existing Playground scene for the models: the balls (stadium and lobby), the loot
        /// bags, the race gate pillars, the playground's crates, cones and trees. Safe to run again.
        /// </summary>
        public static void ApplyPropModels()
        {
            var scene = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
            int balls = 0, bags = 0, pillars = 0, crates = 0, cones = 0, trees = 0;
            foreach (var t in all)
            {
                if (!t) continue;
                switch (t.name)
                {
                    case "Ball" or "LobbyBall" when t.GetComponent<SphereCollider>(): DressBall(t.gameObject); balls++; break;
                    case "Pillar" when t.parent && t.parent.name.StartsWith("Gate_"): DressGatePillar(t.gameObject); pillars++; break;
                    case "Crate" when t.GetComponent<BoxCollider>(): DressCrate(t.gameObject); crates++; break;
                    case "Cone" when t.GetComponent<Collider>(): DressCone(t.gameObject); cones++; break;
                    case "Tree" when t.Find("Trunk"): DressTree(t.gameObject, trees); trees++; break;
                    default:
                        if (t.name.StartsWith("Loot_")) { DressLootBag(t.gameObject); bags++; }
                        break;
                }
            }
            SaveWithNetworkIds(scene, PlaygroundScenePath);
            Debug.Log($"[CarParty] Prop models: {balls} balls, {bags} loot bags, {pillars} gate pillars, {crates} crates, {cones} cones, {trees} trees");
        }

        /// <summary>A palette-coloured model under <paramref name="parent"/>: no colliders, not static (props move).</summary>
        static GameObject PropModel(string path, Transform parent, Vector3 localPosition, Quaternion localRotation, Vector3 localScale)
        {
            ConfigurePrefixedImport(path);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!asset)
            {
                Debug.LogWarning($"[CarParty] Prop model missing: {path}");
                return null;
            }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = PropModelName;
            model.transform.SetParent(parent, false);
            model.transform.SetLocalPositionAndRotation(localPosition, localRotation);
            model.transform.localScale = localScale;
            var palette = PaletteMaterial();
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = palette;
            return model;
        }

        /// <summary>Drops the primitive's own look (keeping its collider) and any model dressed on it before.</summary>
        static void StripLook(GameObject go)
        {
            var old = go.transform.Find(PropModelName);
            if (old) Object.DestroyImmediate(old.gameObject);
            if (go.TryGetComponent(out MeshRenderer renderer)) Object.DestroyImmediate(renderer);
            if (go.TryGetComponent(out MeshFilter filter)) Object.DestroyImmediate(filter);
        }

        static Vector3 Inverse(Vector3 scale) => new(1f / scale.x, 1f / scale.y, 1f / scale.z);

        /// <summary>The ball: a 3 m sphere collider (a unit sphere scaled 3), the panelled model at true size inside.</summary>
        static void DressBall(GameObject ball)
        {
            StripLook(ball);
            ImpactSurfaceTag.Set(ball, ImpactSurface.Rubber);
            PropModel(FootballBallPath, ball.transform, Vector3.zero, Quaternion.identity, Inverse(ball.transform.localScale));
        }

        /// <summary>A loot bag: the old sphere-and-knot sack gives way to the money bag, standing on the ground.</summary>
        static void DressLootBag(GameObject bag)
        {
            foreach (var name in new[] { "Sack", PropModelName })
            {
                var old = bag.transform.Find(name);
                if (old) Object.DestroyImmediate(old.gameObject);
            }
            PropModel(PropsFolder + "/LootBag.fbx", bag.transform, new Vector3(0f, 0.15f, 0f), Quaternion.identity, Vector3.one);
        }

        /// <summary>A gate pillar: a cylinder (2 units tall, scaled to the gate), the model stands in it.</summary>
        static void DressGatePillar(GameObject pillar)
        {
            StripLook(pillar);
            var scale = pillar.transform.localScale;
            // The model is 5 m tall and 0.6 m across with its origin at the foot; the cylinder spans -1..1 locally.
            var size = new Vector3(scale.x / 0.6f, scale.y * 2f / 5f, scale.z / 0.6f);
            PropModel(PropsFolder + "/RaceGatePillar.fbx", pillar.transform, Vector3.down,
                Quaternion.identity, Vector3.Scale(Inverse(scale), size));
        }

        /// <summary>A crate: a unit cube scaled to size; the 1 m model fills it.</summary>
        static void DressCrate(GameObject crate)
        {
            StripLook(crate);
            ImpactSurfaceTag.Set(crate, ImpactSurface.Wood);
            PropModel(PropsFolder + "/Crate.fbx", crate.transform, Vector3.down * 0.5f, Quaternion.identity, Vector3.one);
        }

        /// <summary>A cone: the cylinder (radius 0.5, height 2 locally) keeps its collider; the 0.7 m model at its height.</summary>
        static void DressCone(GameObject cone)
        {
            StripLook(cone);
            ImpactSurfaceTag.Set(cone, ImpactSurface.Plastic);
            var scale = cone.transform.localScale;
            float height = scale.y * 2f;
            PropModel(PropsFolder + "/TrafficCone.fbx", cone.transform, Vector3.down,
                Quaternion.identity, Vector3.Scale(Inverse(scale), Vector3.one * (height / 0.7f)));
        }

        /// <summary>A tree: the trunk keeps its collider, the ball of leaves goes; a modelled tree (A or B) the same size.</summary>
        static void DressTree(GameObject tree, int index)
        {
            var trunk = tree.transform.Find("Trunk");
            var leaves = tree.transform.Find("Leaves");
            if (leaves) Object.DestroyImmediate(leaves.gameObject);
            var old = tree.transform.Find(PropModelName);
            if (old) Object.DestroyImmediate(old.gameObject);
            float size = 1f;
            if (trunk)
            {
                size = trunk.localScale.y / 1.5f; // built as 1.5 x the tree's scale
                if (trunk.TryGetComponent(out MeshRenderer renderer)) Object.DestroyImmediate(renderer);
                if (trunk.TryGetComponent(out MeshFilter filter)) Object.DestroyImmediate(filter);
            }
            // The old tree stood ~6.2 m at scale 1 (trunk 3 m + leaves); the model is ~6 m.
            var rotation = Quaternion.Euler(0f, index * 47f % 360f, 0f);
            PropModel(PropsFolder + (index % 2 == 0 ? "/Tree_A.fbx" : "/Tree_B.fbx"), tree.transform, Vector3.zero, rotation,
                Vector3.one * size);
        }
    }
}
