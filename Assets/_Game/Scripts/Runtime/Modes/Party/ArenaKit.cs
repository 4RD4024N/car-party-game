using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Building blocks for the arenas the party modes put together in code (on every machine alike, so nothing of it
    /// is networked): coloured boxes with colliders, a see-through material for fading cells, flat labels.
    /// The Blender models (see vehicle-spec / the art prompt) replace these shapes later; the colliders stay.
    /// </summary>
    public static class ArenaKit
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly Dictionary<Color32, Material> lit = new();
        static Material fadeTemplate;
        static Font font;

#if UNITY_EDITOR
        /// <summary>Art source for scene builders running before PartyArt.Awake.</summary>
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            lit.Clear();
            fadeTemplate = null;
        }

        /// <summary>
        /// An opaque lit material of this colour (shared): with its surface on it (asphalt, painted metal...) where the
        /// colour has one (<see cref="Fx.SurfaceLibrary"/>), else plain.
        /// </summary>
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
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader) { name = $"Arena_{key.r:X2}{key.g:X2}{key.b:X2}" };
            material.SetColor(BaseColorId, color);
            material.SetColor(ColorId, color);
            material.SetFloat("_Smoothness", 0.25f);
            lit[key] = material;
            return material;
        }

        /// <summary>
        /// A new see-through unlit material (one per user: its colour and alpha are animated). The same shader and
        /// keywords as the effects' smoke, so the variant is in every build.
        /// </summary>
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

        /// <summary>
        /// A see-through glowing material: its colour <paramref name="brightness"/> times past full (HDR), so the bloom
        /// picks it up (neon, sparks, lamps).
        /// </summary>
        public static Material Glow(Color color, float brightness)
        {
            var material = Fade(color);
            SetGlow(material, color, brightness);
            return material;
        }

        /// <summary>A glowing colour on a material (HDR: <paramref name="brightness"/> times past full), its alpha kept.</summary>
        public static void SetGlow(Material material, Color color, float brightness) =>
            SetColor(material, new Color(color.r * brightness, color.g * brightness, color.b * brightness, color.a));

        public static void SetColor(Material material, Color color)
        {
            material.SetColor(BaseColorId, color);
            material.SetColor(ColorId, color);
        }

        /// <summary>An empty root for an arena, at the world origin.</summary>
        public static Transform Root(string name)
        {
            var root = new GameObject(name).transform;
            return root;
        }

        /// <summary>
        /// A box of <paramref name="size"/> centred at the world point <paramref name="center"/>; with an
        /// <paramref name="art"/> key that has a model (<see cref="PartyArt"/>), the model is shown in its place.
        /// </summary>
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

        /// <summary>A cylinder (a pole, a disc) standing at <paramref name="center"/>, <paramref name="height"/> tall.</summary>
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

        /// <summary>
        /// The renderer that shows <paramref name="shape"/>: its model's (see <see cref="Dress"/>) or its own.
        /// Modes recolour this one (a crumbling cell, a fading one).
        /// </summary>
        public static Renderer Look(GameObject shape)
        {
            var own = shape.GetComponent<Renderer>();
            if (own && own.enabled) return own;
            foreach (var r in shape.GetComponentsInChildren<Renderer>())
                if (r != own) return r;
            return own;
        }

        /// <summary>
        /// Puts the model for <paramref name="key"/> inside <paramref name="shape"/>, fitted to the shape's own mesh box
        /// (a 1 m cube, a 1×2×1 cylinder), and hides the plain shape; its collider stays. Nothing happens when there is
        /// no model for the key. A long modular piece (a wall, a fence, a rail: <see cref="IsModular"/>) much longer than
        /// its model is laid as a row of whole models, each keeping its own proportions - its bricks, posts and panels
        /// their real size - instead of one model stretched along the whole run.
        /// </summary>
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
                // How much the model is stretched in the world along each axis (the shape's own scale times the fit).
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
                Prepare(model);
                Vector3 s = scale, center = box.center;
                if (copies > 1)
                {
                    s[axis] = scale[axis] / copies;
                    center[axis] = box.min[axis] + box.size[axis] * (i + 0.5f) / copies;
                }
                // Turned half round: the models come out of Blender facing -Z here (their front, Blender's +Y, to +Z).
                // Fitting the box is the same either way round.
                model.transform.localRotation = ModelTurn;
                model.transform.localScale = s;
                model.transform.localPosition = center - ModelTurn * Vector3.Scale(bounds.center, s);
            }
            renderer.enabled = false;
            return true;
        }

        // A long wall laid as at most this many models (a 150 m run of 6 m pieces).
        const int MaxPieces = 32;

        static readonly string[] ModularWords = { "Wall", "Fence", "Rail", "Barrier", "Jersey", "Hedge", "Kerb", "Curb", "Girder", "Barricade" };
        // Pieces whose model is one whole thing along its length (a ramp's slope, an end wall with its door, a bank of a
        // river), however long: fitted, never repeated.
        static readonly string[] WholeWords = { "Ramp", "Floor", "Gate", "Door", "EndWall", "BackWall", "Bank", "Portal", "Arch", "Sign" };

        /// <summary>A piece made to repeat along its length (a wall, a fence, a rail, a barrier).</summary>
        public static bool IsModular(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            foreach (string w in WholeWords)
                if (key.IndexOf(w, System.StringComparison.Ordinal) >= 0) return false;
            foreach (string w in ModularWords)
                if (key.IndexOf(w, System.StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        /// <summary>
        /// A long box (a wall) built along its own Z, the length axis of the wall models: a box longer in X than in Z is
        /// turned a quarter about the vertical, so the model is never stretched across its thickness.
        /// </summary>
        public static GameObject LongBox(Transform parent, string name, Vector3 center, Vector3 size, Color color, string art)
        {
            if (size.x <= size.z) return Box(parent, name, center, size, color, art: art);
            return Box(parent, name, center, new Vector3(size.z, size.y, size.x), color, Quaternion.Euler(0f, 90f, 0f), art: art);
        }

        static readonly Quaternion ModelTurn = Quaternion.Euler(0f, 180f, 0f);

        static float Ratio(float want, float have) => have > 1e-4f ? want / have : 1f;

        /// <summary>The model's mesh bounds in its own space (all its meshes together).</summary>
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

        /// <summary>
        /// A model has come for <paramref name="key"/>: the plain shape's own trim (stripes, ribs, bands made of extra
        /// boxes) is left out, the model has its own.
        /// </summary>
        public static bool HasModel(string key)
        {
            var source = Art;
            return source && source.Get(key);
        }

        /// <summary>A whole modelled piece (a flag) at its own size under <paramref name="parent"/>, or null without a model.</summary>
        public static GameObject Model(Transform parent, string key)
        {
            var source = Art;
            var art = source ? source.Get(key) : null;
            if (!art) return null;
            var model = Object.Instantiate(art, parent, false);
            model.name = key;
            model.transform.localRotation = ModelTurn;
            Prepare(model);
            return model;
        }

        // A model is only looks: no colliders of its own, the palette on every part.
        static void Prepare(GameObject model)
        {
            foreach (var c in model.GetComponentsInChildren<Collider>()) RemoveCollider(c);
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

        static void RemoveCollider(Collider collider)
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

        /// <summary>
        /// The font's material for text standing in the world: hidden behind what is in front of it (CarParty/Text3D).
        /// The font's own (GUI/Text Shader) draws over everything - a sign seen through every wall.
        /// </summary>
        static Material WorldText(Font f)
        {
            if (worldText) return worldText;
            var shader = Shader.Find("CarParty/Text3D");
            if (!shader) return f.material;
            worldText = new Material(shader) { name = "WorldText", mainTexture = f.material.mainTexture, hideFlags = HideFlags.DontSave };
            // A dynamic font grows its atlas as new letters are asked for: follow it.
            Font.textureRebuilt += rebuilt =>
            {
                if (rebuilt == font && worldText) worldText.mainTexture = font.material.mainTexture;
            };
            return worldText;
        }

        /// <summary>
        /// A sign's text from the language tables: <paramref name="key"/> in the language picked in the settings, written
        /// again when it changes (<see cref="Localization.LocTextMesh"/>).
        /// </summary>
        public static TextMesh LabelKey(Transform parent, string name, Vector3 position, Quaternion rotation, string key, float size, Color color)
        {
            var mesh = Label(parent, name, position, rotation, Localization.Loc.T(key), size, color);
            mesh.gameObject.AddComponent<Localization.LocTextMesh>().Key = key;
            return mesh;
        }

        /// <summary>Big text in the world (a number on a cell, a sign), behind what stands in front of it.</summary>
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
