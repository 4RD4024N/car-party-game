using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Cars;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    // a car's modelled parts: every Art/RealCars/<car>/parts/<slot>-<variant>.fbx goes into that car's entry of the library.
    // Dropping a file there (or taking one away) is all it takes: the car upkeep rebuilds the library by itself
    public static partial class PrototypeBuilder
    {
        const string CarPartsFolder = "parts";

        static string[] CarPartFiles(string car)
        {
            string folder = $"{RealCarsPath}/{car}/{CarPartsFolder}";
            if (!AssetDatabase.IsValidFolder(folder)) return System.Array.Empty<string>();
            return Directory.GetFiles(folder, "*.fbx").Select(f => f.Replace('\\', '/')).OrderBy(f => f, System.StringComparer.Ordinal).ToArray();
        }

        static CarPart[] FindCarParts(GameObject car, string file)
        {
            var found = new List<CarPart>();
            // a car whose pipes are a node of their own (so they can be changed) marks their mouths too
            if (car.GetComponentsInChildren<Transform>(true).Any(t => t.name == "body_exhaust")) CheckExhaust(car, file);
            foreach (string path in CarPartFiles(file))
            {
                string id = Path.GetFileNameWithoutExtension(path);
                if (!CarPartSlots.TryParse(id, out var slot))
                {
                    Debug.LogError($"[CarParty] {path}: not a part's name. <slot>-<variant>, small letters and digits; slots: " +
                                   string.Join(", ", Enumerable.Range(0, CarPartSlots.Count).Select(i => CarPartSlots.NameOf((CarPartSlot)i))));
                    continue;
                }
                ConfigureModelImporter(path, true);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!model || !CheckCarPart(car, model, path)) continue;
                found.Add(new CarPart { id = id, slot = slot, model = model, without = WithoutSlots(model, path) });
            }
            return found.OrderBy(p => p.slot).ThenBy(p => p.id, System.StringComparer.Ordinal).ToArray();
        }

        static CarPartSlot[] WithoutSlots(GameObject model, string path)
        {
            var slots = new List<CarPartSlot>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith(CarPart.WithoutName)) continue;
                if (CarPartSlots.TryNamed(t.name.Substring(CarPart.WithoutName.Length), out var slot)) slots.Add(slot);
                else Debug.LogError($"[CarParty] {path}: '{t.name}' names no slot");
            }
            return slots.ToArray();
        }

        // the file's shape: holders (body, LampRig) with the nodes in them; says what each will do on the car
        static bool CheckCarPart(GameObject car, GameObject part, string path)
        {
            var stock = car.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToHashSet();
            var materials = car.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m).Select(m => m.name).ToHashSet();
            var says = new List<string>();
            int triangles = 0;
            foreach (Transform holder in part.transform)
            {
                if (holder.name != "body" && holder.name != "LampRig")
                {
                    Debug.LogError($"[CarParty] {path}: '{holder.name}' stands outside body and LampRig, so it has no place on the car");
                    return false;
                }
                foreach (Transform node in holder) says.Add(node.name.StartsWith(CarPart.WithoutName) ? "no " + node.name.Substring(CarPart.WithoutName.Length) + " with it"
                    : (stock.Contains(node.name) ? "replaces " : "adds ") + node.name);
            }
            if (says.Count == 0)
            {
                Debug.LogError($"[CarParty] {path}: nothing under body or LampRig");
                return false;
            }
            if (Path.GetFileName(path).StartsWith(CarPartSlots.NameOf(CarPartSlot.Exhaust) + "-") && !CheckExhaust(part, path)) return false;
            foreach (var filter in part.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh) triangles += filter.sharedMesh.triangles.Length / 3;
            var own = part.GetComponentsInChildren<Renderer>(true).Where(r => r.transform.parent && r.transform.parent.name != "LampRig")
                .SelectMany(r => r.sharedMaterials).Where(m => m && !materials.Contains(m.name) && !CarTrimPalette.Is(m)).Select(m => m.name).Distinct().ToArray();
            if (own.Length > 0)
                Debug.LogWarning($"[CarParty] {path}: materials the car does not have ({string.Join(", ", own)}): they are drawn as they are, with their own texture");
            Debug.Log($"[CarParty] Part {path.Substring(RealCarsPath.Length + 1)}: {triangles} triangles, {string.Join(", ", says)}");
            return true;
        }

        /// <summary>The exhaust mouths a model or an exhaust part marks: there, aimed, as wide as a pipe, and at its pipes' ends. The
        /// flame, the smoke and the bangs come from these marks, so one without them would burn at the stock pipe.</summary>
        static bool CheckExhaust(GameObject model, string path)
        {
            const float Reach = .06f;
            var mouths = CarVisuals.ExhaustMouths(model.transform);
            var pipe = model.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name == "body_exhaust");
            string wrong = mouths.Count == 0 ? "no ExhaustMouth1 (carparts.exhaust_mouth): the game does not know where its pipes end" : null;
            foreach (var mouth in mouths)
            {
                if (mouth.radius < .012f || mouth.radius > .15f) wrong = $"a mouth at {mouth.at} with radius {mouth.radius:0.000}: its _aim is missing or wrong";
                else if (pipe)
                {
                    var bounds = pipe.localBounds;
                    bounds.Expand(Reach * 2f);
                    if (!bounds.Contains(pipe.transform.InverseTransformPoint(model.transform.TransformPoint(mouth.at)))) wrong = $"a mouth at {mouth.at} away from body_exhaust (its node's {pipe.localBounds.min} to {pipe.localBounds.max})";
                }
            }
            if (wrong == null) return true;
            Debug.LogError($"[CarParty] {path}: {wrong}");
            return false;
        }

        static bool CarPartsOutOfDate(CarModelLibrary library)
        {
            for (int i = 0; i < library.Count; i++)
            {
                var entry = library[i];
                if (!entry.model) continue;
                var files = CarPartFiles(entry.model.name).Select(Path.GetFileNameWithoutExtension).Where(id => CarPartSlots.TryParse(id, out _)).ToHashSet();
                var held = entry.parts ?? System.Array.Empty<CarPart>();
                if (held.Any(p => !p.model) || !files.SetEquals(held.Select(p => p.id))) return true;
            }
            return false;
        }
    }
}
