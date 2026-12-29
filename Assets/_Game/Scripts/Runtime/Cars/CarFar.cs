using System.Collections.Generic;
using CarParty.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Cars
{
    /// <summary>A player's car seen from far: the light mesh of its model's street car (CarLodTable) in this car's own paint instead of some
    /// fifty parts. What the light mesh does not have (lamps, plates, hat, aerial, fitted parts) goes on being drawn as it is. A car that
    /// has lost a piece, is badly dented, or wears a part that leaves the stock shape behind keeps its real body at any distance.
    /// The mesh stands beside the car, not under it: much of the game goes through the car's own renderers.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(500)]
    public sealed class CarFar : MonoBehaviour
    {
        /// <summary>m from the camera at high detail (60 degree view); ultra half as far again.</summary>
        const float From = 70f, FromMedium = 45f, FromLow = 35f;
        // CarDamage.Amount up to which the dents do not show at that distance
        const float Dented = 0.2f;
        const float CheckEvery = 0.25f;

        static readonly List<Material> Worn = new();
        static MaterialPropertyBlock block;

        CarController car;
        CarVisuals visuals;
        CarDamage damage;
        Transform root;
        LODGroup group;
        MeshRenderer far, shade;
        Renderer guide; // the paint's biggest part: far is shown, hidden and tinted as it is
        int guideSlot;
        int bodySeen = -1, rimSeen;
        float checkAt, size;
        bool real;

        /// <summary>The far body stands ready and is not held back by damage.</summary>
        public bool Ready => root && !real;
        /// <summary>How many of the car's renderers the far body stands in for.</summary>
        public int Covers { get; private set; }

        void Awake()
        {
            car = GetComponent<CarController>();
            visuals = GetComponent<CarVisuals>();
            // the first looks of a room's cars fall on different frames
            checkAt = Time.time + CheckEvery * (1 + (GetHashCode() & 7) / 8f);
        }

        void OnEnable() => GraphicsOptions.Changed += Measure;

        void OnDisable()
        {
            GraphicsOptions.Changed -= Measure;
            Drop();
        }

        void Drop()
        {
            if (root)
            {
                if (Application.isPlaying) Destroy(root.gameObject);
                else DestroyImmediate(root.gameObject);
            }
            root = null;
            guide = null;
            Covers = 0;
        }

        void LateUpdate()
        {
            if (root && (bodySeen != visuals.BodyVersion || rimSeen != visuals.RimColor))
            {
                Drop();
                bodySeen = -1;
            }
            if (Time.time >= checkAt)
            {
                checkAt = Time.time + CheckEvery;
                Check();
            }
            if (root) Follow();
        }

        void Check()
        {
            if (root)
            {
                Judge();
                return;
            }
            if (bodySeen == visuals.BodyVersion || !car.BodyVisual) return;
            // nobody looks from far in the garage or the lobby: the model's light mesh is read only when somebody does
            var camera = Camera.main;
            if (!camera || (camera.transform.position - transform.position).sqrMagnitude < FromLow * FromLow * 0.5f) return;
            var library = visuals.Library;
            if (!library || library.Count == 0 || !CarLodTable.Ready(library[visuals.Model].model)) return;
            Fit();
        }

        // far is only right while the car wears its paint and has all its pieces
        void Judge()
        {
            bool keep = !guide;
            if (!keep)
            {
                guide.GetSharedMaterials(Worn);
                keep = guideSlot >= Worn.Count || Worn[guideSlot] != visuals.PaintMaterial;
                Worn.Clear();
            }
            if (!damage) TryGetComponent(out damage);
            keep |= damage && (damage.Amount > Dented || damage.AnyPieceOff);
            if (keep == real) return;
            real = keep;
            group.ForceLOD(real ? 0 : -1);
        }

        /// <summary>Stands the far body beside the car as it is now built; false when this one cannot have one.</summary>
        public bool Fit()
        {
            Drop();
            if (!car) Awake();
            bodySeen = visuals.BodyVersion;
            rimSeen = visuals.RimColor;
            real = false;
            var entry = visuals.Library[visuals.Model];
            var street = CarLodTable.Of(entry.model);
            var body = car.BodyVisual;
            var paint = visuals.PaintMaterial;
            // the night hunt's creature is all bones and rust: it stays as it is
            if (entry.model.name == "creature") return false;
            if (street == null || !street.player || !body || !paint) return false;

            // what the light mesh was made from: the model's own parts, by name
            var stock = new Dictionary<string, Mesh>();
            var modelLamps = entry.model.transform.Find(CarVisuals.LampRigName);
            foreach (var filter in entry.model.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh && !(modelLamps && filter.transform.IsChildOf(modelLamps))) stock[filter.name] = filter.sharedMesh;
            var wheels = new List<Transform>();
            foreach (var t in body.GetComponentsInChildren<Transform>(true))
                if (System.Array.IndexOf(entry.wheelNodes, t.name) >= 0) wheels.Add(t);

            // rims or tyres of its own choosing stay as they are at any distance: a wheel changing colour is seen from far
            var kit = visuals.Kit;
            bool ownWheels = visuals.RimColor >= 0 || kit.RimStyle >= 0 || kit.Tyre >= 0;
            var near = new List<Renderer>();
            float biggest = 0f;
            foreach (var filter in body.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh || !filter.TryGetComponent(out MeshRenderer renderer)) continue;
                bool wheel = false;
                foreach (var w in wheels) wheel |= filter.transform.IsChildOf(w);
                bool known = stock.TryGetValue(filter.name, out var mesh);
                if (known) stock.Remove(filter.name);
                if (!wheel && !(known && (filter.sharedMesh == mesh || filter.sharedMesh.name.StartsWith(mesh.name)))) continue;
                if (wheel && ownWheels) continue;
                near.Add(renderer);
                if (wheel || filter.name.StartsWith(CarDamage.PanelPrefix, System.StringComparison.OrdinalIgnoreCase)) continue;
                float span = renderer.localBounds.size.sqrMagnitude;
                if (span <= biggest) continue;
                renderer.GetSharedMaterials(Worn);
                int slot = Worn.IndexOf(paint);
                Worn.Clear();
                if (slot < 0) continue;
                (guide, guideSlot, biggest) = (renderer, slot, span);
            }
            // a stock part taken off and nothing in its place (a boot without its spoiler): far would show it again
            foreach (string left in stock.Keys)
                if (!IsUnderWheel(entry, left)) return false;
            if (!guide) return false;

            root = new GameObject(name + " (far)").transform;
            root.gameObject.layer = guide.gameObject.layer;
            far = Part("Far", street.player, ShadowCastingMode.Off);
            // a submesh without a material is not drawn
            var coat = street.far.materials[^1];
            far.sharedMaterials = ownWheels ? new[] { paint, coat } : new[] { paint, coat, coat };
            shade = Part("Shadow", street.shadow, ShadowCastingMode.ShadowsOnly);
            shade.sharedMaterial = street.far.materials[^1];
            group = root.gameObject.AddComponent<LODGroup>();
            size = Mathf.Max(street.bounds.size.x, street.bounds.size.y, street.bounds.size.z);
            group.SetLODs(new[] { new LOD(0.1f, near.ToArray()), new LOD(0f, new Renderer[] { far, shade }) });
            group.localReferencePoint = street.bounds.center;
            group.size = size;
            Covers = near.Count;
            Measure();
            Judge();
            Follow();
            return true;
        }

        static bool IsUnderWheel(CarModelLibrary.Entry entry, string node)
        {
            foreach (var filter in entry.model.GetComponentsInChildren<MeshFilter>(true))
                if (filter.name == node)
                    for (var t = filter.transform; t; t = t.parent)
                        if (System.Array.IndexOf(entry.wheelNodes, t.name) >= 0) return true;
            return false;
        }

        MeshRenderer Part(string part, Mesh mesh, ShadowCastingMode shadows)
        {
            var go = new GameObject(part) { layer = root.gameObject.layer };
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = shadows;
            return renderer;
        }

        // the switch's share of the screen; Detail's bias is in the group's own sum, so medium and low are set by what they should come to
        void Measure()
        {
            if (!root) return;
            float bias = QualitySettings.lodBias;
            float from = bias >= 2f ? From * bias / 2f : bias >= 1f ? FromMedium : FromLow;
            var lods = group.GetLODs();
            lods[0].screenRelativeTransitionHeight = Mathf.Clamp(size * bias / (1.155f * from), 0.001f, 0.95f);
            group.SetLODs(lods);
        }

        /// <summary>Puts it where the car's leaning body is, shown as that is.</summary>
        public void Follow()
        {
            if (!guide) return;
            var at = car.UnleanedBodyFrame().inverse;
            root.SetPositionAndRotation(at.GetPosition(), at.rotation);
            root.localScale = at.lossyScale;
            bool on = guide.enabled && guide.gameObject.activeInHierarchy;
            if (far.enabled != on) far.enabled = shade.enabled = on;
            if (far.forceRenderingOff != guide.forceRenderingOff) far.forceRenderingOff = shade.forceRenderingOff = guide.forceRenderingOff;
            if (!guide.HasPropertyBlock() && !far.HasPropertyBlock()) return;
            block ??= new MaterialPropertyBlock();
            guide.GetPropertyBlock(block);
            far.SetPropertyBlock(guide.HasPropertyBlock() ? block : null);
        }
    }
}
