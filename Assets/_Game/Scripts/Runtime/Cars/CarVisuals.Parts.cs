using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    // modelled parts (CarPart): put on while the body is being built, before anything binds to it, so paint, dirt, dents, panels
    // coming off and lamps treat them as the car's own. A part's nodes replace the stock nodes of the same name; the rest are
    // added. The parts change looks only: the hull and the physics always come from the stock model.
    public partial class CarVisuals
    {
        [SerializeField] string parts = "";

        const string PartBodyNode = "body", OwnPalette = "Trim_Palette";
        /// <summary>The back half of a car whose body comes in two (a van with a pickup's bed to choose).</summary>
        const string RearBodyNode = "body_rear";

        /// <summary>A node of the car's main shell: "body", and "body_rear" on a car that has its back half apart.</summary>
        public static bool IsShell(string node) => node is PartBodyNode or RearBodyNode;
        /// <summary>Name start of the empties at a model's or a part's exhaust mouths, ExhaustMouth1, 2...: flame, smoke and bangs go
        /// there. ExhaustMouth1_aim stands the pipe's radius further out the way its gas leaves.</summary>
        public const string ExhaustMouthName = "ExhaustMouth";
        public const string ExhaustAimSuffix = "_aim";

        /// <summary>One exhaust mouth in the space it was asked for in: its middle, the way the gas leaves, its radius (both zero without
        /// an _aim).</summary>
        public struct ExhaustMouth
        {
            public Vector3 at, way;
            public float radius;
        }

        /// <summary>The exhaust mouths marked under root (a fitted body, a model, a part), in root's space; none on an unmarked car.</summary>
        public static List<ExhaustMouth> ExhaustMouths(Transform root)
        {
            var mouths = new List<ExhaustMouth>();
            var marks = root.GetComponentsInChildren<Transform>(true);
            foreach (var mark in marks)
            {
                if (!mark.name.StartsWith(ExhaustMouthName) || mark.name.EndsWith(ExhaustAimSuffix)) continue;
                var mouth = new ExhaustMouth { at = root.InverseTransformPoint(mark.position) };
                foreach (var aim in marks)
                {
                    if (aim.name != mark.name + ExhaustAimSuffix) continue;
                    Vector3 reach = root.InverseTransformPoint(aim.position) - mouth.at;
                    if (reach.sqrMagnitude < 1e-6f) continue;
                    mouth.radius = reach.magnitude;
                    mouth.way = reach / mouth.radius;
                }
                mouths.Add(mouth);
            }
            return mouths;
        }

        public CarParts Parts => new(parts);

        public void SetParts(CarParts value)
        {
            if (value.Text == Parts.Text) return;
            parts = value.Text;
            if (!library || library.Count == 0) return;
            Build();
            Paint();
            PaintRims();
            Dress();
            SeatDriver();
            DressKit();
        }

        /// <summary>The engine part this car wears, null for the stock engine.</summary>
        CarPart EnginePart(CarModelLibrary.Entry entry) =>
            entry == null || string.IsNullOrEmpty(parts) ? null : entry.PartAt(CarPartSlot.Engine, entry.PartIndex(CarPartSlot.Engine, Parts[CarPartSlot.Engine]));

        public Induction Induction => !library || library.Count == 0 ? Induction.Stock : EnginePart(library[model])?.id switch
        {
            "engine-turbo" => Induction.Turbo,
            "engine-supercharger" => Induction.Supercharger,
            _ => Induction.Stock,
        };

        /// <summary>Where the car's engine is, car space, whatever it wears; false for a car without engine parts.</summary>
        public bool EngineSpot(out Vector3 at)
        {
            at = default;
            return library && library.Count > 0 && library[model].EngineSpot(out at);
        }

        // the hood view looks over an engine part that stands in its way
        void LiftHoodCamera(Transform hood, CarModelLibrary.Entry entry)
        {
            const float Beside = 0.15f, Ahead = 0.1f, Over = 0.08f;
            var part = EnginePart(entry);
            if (part == null || !entry.PartBox(part, out var box)) return;
            Vector3 at = transform.InverseTransformPoint(hood.position);
            if (at.z > box.max.z + Ahead || at.z < box.min.z - 1.5f || Mathf.Abs(at.x - box.center.x) > box.extents.x + Beside) return;
            // well above it already, or an engine behind the seats
            if (box.center.z < entry.hullCenter.z || at.y >= box.max.y + Over) return;
            at.y = box.max.y + Over;
            hood.position = transform.TransformPoint(at);
        }

        void FitParts(CarModelLibrary.Entry entry)
        {
            if (string.IsNullOrEmpty(parts) || entry.parts == null || entry.parts.Length == 0) return;
            var chosen = Parts;
            Dictionary<string, Material> own = null;
            foreach (var part in entry.parts)
            {
                if (!part.model || chosen[part.slot] != part.id || entry.PartBlocked(part.slot, chosen)) continue;
                own ??= MaterialsByName(body);
                FitPart(part, own);
            }
        }

        static Dictionary<string, Material> MaterialsByName(Transform root)
        {
            var found = new Dictionary<string, Material>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m) found.TryAdd(NameOf(m), m);
            return found;
        }

        void FitPart(CarPart part, Dictionary<string, Material> own)
        {
            // a part is modelled in its car's space: laid on the body it is in place
            var made = Instantiate(part.model, body).transform;
            made.localPosition = Vector3.zero;
            made.localRotation = Quaternion.identity;
            made.localScale = Vector3.one;
            // the car's materials for those of the same name: one paint to tint, one texture, no extra materials
            foreach (var r in made.GetComponentsInChildren<Renderer>(true))
            {
                var materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    // a palette is its own file's: the columns of the car's stand for other colours
                    if (materials[i] && !NameOf(materials[i]).StartsWith(OwnPalette) && own.TryGetValue(NameOf(materials[i]), out var car)) materials[i] = car;
                r.sharedMaterials = materials;
            }
            // its pipes end where it says: every mouth of the pipes it takes the place of goes, however many there were
            if (ExhaustMouths(made).Count > 0)
                foreach (var t in body.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith(ExhaustMouthName) && !t.IsChildOf(made)) Discard(t);
            var holders = new List<Transform>();
            foreach (Transform holder in made) holders.Add(holder);
            foreach (var holder in holders)
            {
                // body/..., LampRig/...
                var target = holder.name == LampRigName ? body.Find(LampRigName) : FindDeepOutside(body, PartBodyNode, made);
                if (!target) target = body;
                var nodes = new List<Transform>();
                foreach (Transform node in holder) nodes.Add(node);
                foreach (var node in nodes)
                {
                    if (node.name.StartsWith(CarPart.WithoutName)) continue; // a word to the garage, not a node
                    var stock = FindDeepOutside(body, node.name, made);
                    if (stock) Discard(stock);
                    // an empty takes the stock node away and leaves nothing (a boot without its spoiler)
                    bool empty = node.childCount == 0 && !node.name.StartsWith(ExhaustMouthName)
                                 && (!node.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh || filter.sharedMesh.bounds.size.sqrMagnitude < 1e-8f);
                    if (!empty) node.SetParent(target, true);
                }
            }
            Discard(made);
        }

        static Transform FindDeepOutside(Transform root, string name, Transform outside)
        {
            if (root == outside) return null;
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = FindDeepOutside(child, name, outside);
                if (found) return found;
            }
            return null;
        }

        // out of the body at once: Destroy waits for the frame's end, and what is built next must not find it
        static void Discard(Transform t)
        {
            t.gameObject.SetActive(false);
            t.SetParent(null, false);
            DestroySafe(t.gameObject);
        }

        // ------------------------------------------------ the stock model's points, whatever parts this car wears

        static Matrix4x4 StockToCar(CarModelLibrary.Entry entry) =>
            Matrix4x4.TRS(entry.localPosition, entry.localRotation, Vector3.one * entry.scale) * entry.model.transform.worldToLocalMatrix;

        static List<Transform> StockWheels(CarModelLibrary.Entry entry)
        {
            var wheels = new List<Transform>();
            foreach (string node in entry.wheelNodes)
            {
                var wheel = FindDeep(entry.model.transform, node);
                if (wheel) wheels.Add(wheel);
            }
            return wheels;
        }

        // car space; no wheels, no lamp shells. From the model itself: every car of it gets the same hull on every machine
        // with another body (a part of the Body slot): the same with that part's nodes for those it replaces. For looks only
        static List<Vector3> StockPoints(CarModelLibrary.Entry entry, List<Transform> wheels, GameObject otherBody = null)
        {
            HashSet<string> replaced = null;
            if (otherBody)
            {
                replaced = new HashSet<string>();
                foreach (Transform holder in otherBody.transform)
                    foreach (Transform node in holder) replaced.Add(node.name);
            }
            var model = entry.model.transform;
            var toCar = StockToCar(entry);
            var lamps = model.Find(LampRigName);
            var points = new List<Vector3>();
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                if (lamps && filter.transform.IsChildOf(lamps)) continue;
                if (wheels.Exists(w => filter.transform.IsChildOf(w))) continue;
                if (replaced != null && replaced.Contains(filter.name)) continue;
                var m = toCar * filter.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices) points.Add(m.MultiplyPoint3x4(v));
            }
            if (!otherBody) return points;
            var partToCar = Matrix4x4.TRS(entry.localPosition, entry.localRotation, Vector3.one * entry.scale) * otherBody.transform.worldToLocalMatrix;
            var partLamps = otherBody.transform.Find(LampRigName);
            foreach (var filter in otherBody.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable || mesh.vertexCount < 4) continue;
                if (partLamps && filter.transform.IsChildOf(partLamps)) continue;
                var m = partToCar * filter.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices) points.Add(m.MultiplyPoint3x4(v));
            }
            return points;
        }
    }
}
