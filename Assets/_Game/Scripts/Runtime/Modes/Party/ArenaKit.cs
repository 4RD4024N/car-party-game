using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Building blocks for code-built party arenas: boxes with colliders, see-through materials, flat labels</summary>
    public static class ArenaKit
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly Dictionary<Color32, Material> lit = new();
        static Material fadeTemplate;
        static Font font;

#if UNITY_EDITOR
        public static PartyArt EditorArt { get; set; }
#endif

        static PartyArt Art
        {
            get
            {
#if UNITY_EDITOR
                if (!Application.isPlaying && EditorArt) return EditorArt;
#endif
                return PartyArt.Instance;
            }
        }

        /// <summary>The material the arena models are drawn with, or null</summary>
        public static Material Palette
        {
            get
            {
                var source = Art;
                return source ? source.Palette : null;
            }
        }

        /// <summary>Its colour sheet, or null</summary>
        public static Texture PaletteSheet
        {
            get
            {
                var m = Palette;
                if (!m) return null;
                return m.HasProperty(BaseMapId) ? m.GetTexture(BaseMapId) : m.mainTexture;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            lit.Clear();
            fadeTemplate = null;
        }

        /// <summary>Shared opaque lit material of this colour, with its surface texture where the colour has one</summary>
        public static Material Lit(Color color)
        {
            Color32 key = color;
            if (lit.TryGetValue(key, out var material) && material) return material;
            var library = Fx.SurfaceLibrary.Instance;
            material = library ? library.TryCreate(color, 0.25f) : null;
            if (material)
            {
                lit[key] = material;
                return material;
            }
            // flat colours get the map paint's detail map where the shader is in the build
            material = Fx.MapPaint.Create(color, 0.25f);
            if (material)
            {
                material.name = $"Arena_{key.r:X2}{key.g:X2}{key.b:X2}";
                lit[key] = material;
                return material;
            }
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader) { name = $"Arena_{key.r:X2}{key.g:X2}{key.b:X2}" };
            material.SetColor(BaseColorId, color);
            material.SetColor(ColorId, color);
            material.SetFloat("_Smoothness", 0.25f);
            lit[key] = material;
            return material;
        }

        /// <summary>New see-through unlit material per user (colour and alpha animated); same shader as the effects' smoke so the variant is in every build</summary>
        public static Material Fade(Color color)
        {
            if (!fadeTemplate)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                fadeTemplate = new Material(shader) { name = "ArenaFade" };
                fadeTemplate.SetTexture("_BaseMap", Texture2D.whiteTexture);
                fadeTemplate.SetFloat("_Surface", 1f);
                fadeTemplate.SetFloat("_Blend", 0f);
                fadeTemplate.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                fadeTemplate.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                fadeTemplate.SetFloat("_ZWrite", 0f);
                fadeTemplate.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                fadeTemplate.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            var material = new Material(fadeTemplate);
            SetColor(material, color);
            return material;
        }

        /// <summary>See-through glowing material: colour brightness times past full (HDR) so bloom picks it up</summary>
        public static Material Glow(Color color, float brightness)
        {
            var material = Fade(color);
            SetGlow(material, color, brightness);
            return material;
        }

        public static void SetGlow(Material material, Color color, float brightness) =>
            SetColor(material, new Color(color.r * brightness, color.g * brightness, color.b * brightness, color.a));

        public static void SetColor(Material material, Color color)
        {
            material.SetColor(BaseColorId, color);
            material.SetColor(ColorId, color);
        }

        public static Transform Root(string name)
        {
            var root = new GameObject(name).transform;
            return root;
        }

        /// <summary>Box of the size centred at the point; with an art key that has a model, the model is shown in its place</summary>
        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Color color,
            Quaternion? rotation = null, bool collider = true, string art = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (!collider) RemoveCollider(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, rotation ?? Quaternion.identity);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = Lit(color);
            if (art != null) Dress(go, art);
            return go;
        }

        /// <summary>Neighbouring floor colliders overlap by this much (m)</summary>
        public const float SeamLap = 0.02f;

        /// <summary>Widens a floor cell's collider over the seam round it: a wheel is one ray, and falls into the narrowest slot</summary>
        public static void CloseSeam(GameObject cell, float seam)
        {
            var box = cell.GetComponent<BoxCollider>();
            if (!box) return;
            Vector3 size = cell.transform.lossyScale;
            box.size = new Vector3(1f + (seam + SeamLap) / size.x, 1f, 1f + (seam + SeamLap) / size.z);
        }

        public static GameObject Cylinder(Transform parent, string name, Vector3 center, float diameter, float height, Color color,
            bool collider = false, string art = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            if (!collider) RemoveCollider(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
            go.GetComponent<Renderer>().sharedMaterial = Lit(color);
            if (art != null) Dress(go, art);
            return go;
        }

        /// <summary>The renderer that shows the shape: its model's or its own; modes recolour this one</summary>
        public static Renderer Look(GameObject shape)
        {
            var own = shape.GetComponent<Renderer>();
            if (own && own.enabled) return own;
            foreach (var r in shape.GetComponentsInChildren<Renderer>())
                if (r != own) return r;
            return own;
        }

        /// <summary>Fits the key's model inside the shape and hides the plain shape (collider stays); long pieces become a row of models</summary>
        public static bool Dress(GameObject shape, string key)
        {
            var source = Art;
            var art = source ? source.Get(key) : null;
            var own = shape.GetComponent<MeshFilter>();
            var renderer = shape.GetComponent<Renderer>();
            if (!art || !own || !own.sharedMesh || !renderer) return false;
            if (!ModelBounds(art, out Bounds bounds)) return false;

            Bounds box = own.sharedMesh.bounds;
            Vector3 scale = new(Ratio(box.size.x, bounds.size.x), Ratio(box.size.y, bounds.size.y), Ratio(box.size.z, bounds.size.z));
            int axis = -1, copies = 1;
            if (IsModular(key))
            {
                Vector3 world = Vector3.Scale(shape.transform.lossyScale, scale);
                world = new Vector3(Mathf.Abs(world.x), Mathf.Abs(world.y), Mathf.Abs(world.z));
                axis = world.x >= world.z ? 0 : 2;
                float across = Mathf.Sqrt(world.y * world[2 - axis]);
                float pieces = across > 1e-4f ? world[axis] / across : 1f;
                if (pieces >= 1.6f) copies = Mathf.Clamp(Mathf.RoundToInt(pieces), 2, MaxPieces);
            }
            for (int i = 0; i < copies; i++)
            {
                var model = Object.Instantiate(art, shape.transform, false);
                model.name = copies == 1 ? key : $"{key}_{i + 1}";
                Prepare(model, key);
                Vector3 s = scale, center = box.center;
                if (copies > 1)
                {
                    s[axis] = scale[axis] / copies;
                    center[axis] = box.min[axis] + box.size[axis] * (i + 0.5f) / copies;
                }
                // models come out of Blender facing -Z here (Blender +Y front to +Z)
                model.transform.localRotation = ModelTurn;
                model.transform.localScale = s;
                model.transform.localPosition = center - ModelTurn * Vector3.Scale(bounds.center, s);
            }
            renderer.enabled = false;
            return true;
        }

        // a long wall is laid as at most this many models (150 m run of 6 m pieces)
        const int MaxPieces = 32;

        static readonly string[] ModularWords = { "Wall", "Fence", "Rail", "Barrier", "Jersey", "Hedge", "Kerb", "Curb", "Girder", "Barricade" };
        // pieces whose model is one whole thing along its length (ramp slope, end wall with door, river bank): fitted, never repeated
        static readonly string[] WholeWords = { "Ramp", "Floor", "Gate", "Door", "EndWall", "BackWall", "Bank", "Portal", "Arch", "Sign" };

        public static bool IsModular(string key)
        {
            if (string.IsNullOrEmpty(key) || PartyArt.IsMazeKit(key)) return false;
            foreach (string w in WholeWords)
                if (key.IndexOf(w, System.StringComparison.Ordinal) >= 0) return false;
            foreach (string w in ModularWords)
                if (key.IndexOf(w, System.StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        /// <summary>Long box built along its own Z (the wall models' length axis); one longer in X is turned a quarter so the model is never stretched across its thickness</summary>
        public static GameObject LongBox(Transform parent, string name, Vector3 center, Vector3 size, Color color, string art)
        {
            if (size.x <= size.z) return Box(parent, name, center, size, color, art: art);
            return Box(parent, name, center, new Vector3(size.z, size.y, size.x), color, Quaternion.Euler(0f, 90f, 0f), art: art);
        }

        static readonly Quaternion ModelTurn = Quaternion.Euler(0f, 180f, 0f);

        static float Ratio(float want, float have) => have > 1e-4f ? want / have : 1f;

        static bool ModelBounds(GameObject model, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            var toRoot = model.transform.worldToLocalMatrix;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh) continue;
                var m = toRoot * filter.transform.localToWorldMatrix;
                var b = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(corner);
                    if (!any) bounds = new Bounds(p, Vector3.zero);
                    else bounds.Encapsulate(p);
                    any = true;
                }
            }
            return any;
        }

        /// <summary>A model exists for the key: the plain shape's own trim is left out</summary>
        public static bool HasModel(string key)
        {
            var source = Art;
            return source && source.Get(key);
        }

        public static GameObject Model(Transform parent, string key)
        {
            var source = Art;
            var art = source ? source.Get(key) : null;
            if (!art) return null;
            var model = Object.Instantiate(art, parent, false);
            model.name = key;
            model.transform.localRotation = ModelTurn;
            Prepare(model, key);
            return model;
        }

        /// <summary>The model for the key at its own size, its pivot at <paramref name="position"/> turned by <paramref name="rotation"/> (world); null without a model</summary>
        public static GameObject Place(Transform parent, string key, Vector3 position, Quaternion rotation)
        {
            var source = Art;
            var art = source ? source.Get(key) : null;
            if (!art) return null;
            var model = Object.Instantiate(art, parent, false);
            model.name = key;
            model.transform.SetPositionAndRotation(position, rotation * ModelTurn);
            model.transform.localScale = Vector3.one;
            Prepare(model, key);
            return model;
        }

        // a model is only looks: no colliders, palette on every part (a labyrinth kit piece keeps its own materials)
        static void Prepare(GameObject model, string key)
        {
            foreach (var c in model.GetComponentsInChildren<Collider>()) RemoveCollider(c);
            if (PartyArt.IsMazeKit(key)) return;
            var source = Art;
            var palette = source ? source.Palette : null;
            if (!palette) return;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = palette;
                r.sharedMaterials = materials;
            }
        }

        internal static void RemoveCollider(Collider collider)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                Object.DestroyImmediate(collider);
                return;
            }
#endif
            Object.Destroy(collider);
        }

        static Material worldText;

        /// <summary>World-text font material, hidden behind what stands in front (CarParty/Text3D); the font's own shader draws over everything</summary>
        static Material WorldText(Font f)
        {
            if (worldText) return worldText;
            var shader = Shader.Find("CarParty/Text3D");
            if (!shader) return f.material;
            worldText = new Material(shader) { name = "WorldText", mainTexture = f.material.mainTexture, hideFlags = HideFlags.DontSave };
            // a dynamic font grows its atlas as new letters are asked for: follow it
            Font.textureRebuilt += rebuilt =>
            {
                if (rebuilt == font && worldText) worldText.mainTexture = font.material.mainTexture;
            };
            return worldText;
        }

        /// <summary>A sign's text from the language tables, rewritten when the language changes</summary>
        public static TextMesh LabelKey(Transform parent, string name, Vector3 position, Quaternion rotation, string key, float size, Color color)
        {
            var mesh = Label(parent, name, position, rotation, Localization.Loc.T(key), size, color);
            mesh.gameObject.AddComponent<Localization.LocTextMesh>().Key = key;
            return mesh;
        }

        public static TextMesh Label(Transform parent, string name, Vector3 position, Quaternion rotation, string text, float size, Color color)
        {
            if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var mesh = go.AddComponent<TextMesh>();
            mesh.font = font;
            mesh.fontSize = 64;
            mesh.characterSize = size;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.fontStyle = FontStyle.Bold;
            mesh.color = color;
            mesh.text = text;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = WorldText(font);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return mesh;
        }

        /// <summary>Upright yaw only: a pose a car can be put down in.</summary>
        public static Quaternion Flat(Vector3 forward)
        {
            forward.y = 0f;
            return forward.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity;
        }
    }
}
