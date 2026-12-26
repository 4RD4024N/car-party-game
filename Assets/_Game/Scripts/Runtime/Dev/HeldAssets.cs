#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;
using Object = UnityEngine.Object;

namespace CarParty.Dev
{
    /// <summary>
    /// What keeps a left map in memory: every asset our static fields still reach once the unused ones were freed, by the field that holds
    /// it. A destroyed component a list or an event still names keeps all its own fields alive, with a whole kit of houses behind them.
    /// </summary>
    public static class HeldAssets
    {
        const int MostVisited = 3_000_000;

        sealed class ByReference : IEqualityComparer<object>
        {
            bool IEqualityComparer<object>.Equals(object a, object b) => ReferenceEquals(a, b);
            int IEqualityComparer<object>.GetHashCode(object o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
        }

        public sealed class Held
        {
            public string field;
            public long bytes;
            public int meshes, textures, destroyed;
            public string sample;
        }

        static readonly Dictionary<Type, FieldInfo[]> Fields = new();

        static bool Ours(Assembly a) => a.GetName().Name is var n && (n.StartsWith("CarParty") || n.StartsWith("Assembly-CSharp"));

        /// <summary>The static fields that reach the most, each asset counted for the first field that reaches it.</summary>
        public static List<Held> Find()
        {
            var seen = new HashSet<object>(new ByReference());
            var found = new List<Held>();
            foreach (var type in AppDomain.CurrentDomain.GetAssemblies().Where(Ours).SelectMany(TypesOf))
            {
                if (type.ContainsGenericParameters) continue;
                foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (field.IsLiteral || !Reaches(field.FieldType)) continue;
                    object value;
                    try { value = field.GetValue(null); }
                    catch { continue; }
                    if (value == null) continue;
                    var held = new Held { field = type.FullName + "." + field.Name };
                    Walk(value, held, seen);
                    if (held.bytes > 0 || held.destroyed > 0) found.Add(held);
                }
            }
            return found.OrderByDescending(h => h.bytes).ToList();
        }

        static Type[] TypesOf(Assembly a)
        {
            try { return a.GetTypes(); }
            catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t != null).ToArray(); }
        }

        static bool Reaches(Type t) => !t.IsPrimitive && !t.IsEnum && t != typeof(string) && !t.IsPointer;

        static FieldInfo[] FieldsOf(Type type)
        {
            if (Fields.TryGetValue(type, out var known)) return known;
            var all = new List<FieldInfo>();
            for (var t = type; t != null && t != typeof(object) && t != typeof(Object); t = t.BaseType)
                all.AddRange(t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Where(f => Reaches(f.FieldType)));
            return Fields[type] = all.ToArray();
        }

        static void Walk(object root, Held held, HashSet<object> seen)
        {
            var open = new Stack<object>();
            open.Push(root);
            while (open.Count > 0 && seen.Count < MostVisited)
            {
                object o = open.Pop();
                if (o == null) continue;
                var type = o.GetType();
                if (!Reaches(type) || o is MemberInfo or Assembly or Module or System.Threading.Thread) continue;
                if (!type.IsValueType && !seen.Add(o)) continue;
                if (o is Object thing)
                {
                    if (thing) Take(thing, held, seen, open);
                    // its engine side is gone, its fields are not
                    else if (thing is MonoBehaviour or ScriptableObject)
                    {
                        held.destroyed++;
                        held.sample ??= "destroyed " + type.Name;
                    }
                    if (thing is not (MonoBehaviour or ScriptableObject)) continue;
                }
                if (o is Array array)
                {
                    if (Reaches(type.GetElementType()))
                        foreach (object item in array) open.Push(item);
                    continue;
                }
                foreach (var field in FieldsOf(type))
                {
                    try { open.Push(field.GetValue(o)); }
                    catch { /* a field that cannot be read keeps nothing we can name */ }
                }
            }
        }

        static void Take(Object thing, Held held, HashSet<object> seen, Stack<object> open)
        {
            switch (thing)
            {
                case Mesh mesh:
                    held.meshes++;
                    Count(mesh, held);
                    break;
                case Texture texture:
                    held.textures++;
                    Count(texture, held);
                    break;
                case Material material:
                    foreach (int id in material.GetTexturePropertyNameIDs()) open.Push(material.GetTexture(id));
                    break;
                case GameObject go:
                    foreach (var c in go.GetComponentsInChildren<Component>(true)) open.Push(c);
                    break;
                case MeshFilter filter:
                    open.Push(filter.sharedMesh);
                    break;
                case MeshCollider collider:
                    open.Push(collider.sharedMesh);
                    break;
                case Renderer renderer:
                    foreach (var m in renderer.sharedMaterials) open.Push(m);
                    if (renderer is SkinnedMeshRenderer skinned) open.Push(skinned.sharedMesh);
                    break;
                case Terrain terrain:
                    open.Push(terrain.materialTemplate);
                    break;
            }
        }

        static void Count(Object asset, Held held)
        {
            held.bytes += Profiler.GetRuntimeMemorySizeLong(asset);
            held.sample ??= asset.name;
        }

        /// <summary>The biggest meshes and textures in memory, and what of ours holds assets.</summary>
        public static string Report(int lines = 25)
        {
            var text = new StringBuilder(Biggest(lines));
            text.AppendLine("held by static fields:");
            foreach (var h in Find().Take(lines))
                text.AppendLine($"  {Mb(h.bytes),7} MB  meshes {h.meshes,5}  textures {h.textures,4}  destroyed {h.destroyed,4}  {h.field}  ({h.sample})");
            return text.ToString();
        }

        /// <summary>The meshes in memory by the start of their name and the textures one by one, biggest first.</summary>
        public static string Biggest(int lines)
        {
            var text = new StringBuilder();
            var meshes = Resources.FindObjectsOfTypeAll<Mesh>();
            text.AppendLine($"meshes {meshes.Length}, {Mb(meshes.Sum(m => Profiler.GetRuntimeMemorySizeLong(m)))} MB");
            foreach (var g in meshes.GroupBy(m => Stem(m.name)).Select(g => (g.Key, n: g.Count(), size: g.Sum(m => Profiler.GetRuntimeMemorySizeLong(m)), readable: g.Count(m => m.isReadable)))
                         .OrderByDescending(g => g.size).Take(lines))
                text.AppendLine($"  {Mb(g.size),7} MB  {g.n,5} x  readable {g.readable,5}  {g.Key}");
            var textures = Resources.FindObjectsOfTypeAll<Texture>().Select(t => (t, size: Profiler.GetRuntimeMemorySizeLong(t))).ToArray();
            text.AppendLine($"textures {textures.Length}, {Mb(textures.Sum(t => t.size))} MB");
            foreach (var (t, size) in textures.OrderByDescending(t => t.size).Take(lines))
                text.AppendLine($"  {Mb(size),7} MB  {t.GetType().Name} {t.width}x{t.height} {t.graphicsFormat}  {t.name}");
            return text.ToString();
        }

        static string Mb(long bytes) => (bytes / 1048576f).ToString("0.0");

        static string Stem(string name)
        {
            int end = name.IndexOfAny(new[] { '_', ' ', '(', '-', '.' });
            string stem = end > 1 ? name[..end] : name;
            return stem.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
        }
    }
}
#endif
