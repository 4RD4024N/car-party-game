using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.UI
{
    /// <summary>
    /// A player's own car as the loading screen draws it: its body seen from the side (nose to the right, a little from
    /// above), every face lit flat by a fixed light (Resources/Shaders/LoadingFacet), so it comes out low-poly whatever
    /// the model, the scene's lights or its fog. One picture per model and paint, made once and kept; at most one is
    /// made a frame, so a full room does not stall the screen's first frame.
    /// </summary>
    public static class LoadingCarPortraits
    {
        const int Width = 256, Height = 128;
        const int Layer = 31;        // nothing else uses it: the portrait camera sees only the body
        const int MaxKept = 24;
        static readonly Vector3 StageAt = new(0f, -5000f, 0f);
        // From the car's right, a touch from above and in front.
        static readonly Vector3 ViewFrom = new Vector3(1f, 0.3f, 0.2f).normalized;
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        static readonly Dictionary<(int model, Color32 paint), RenderTexture> kept = new();
        static Camera camera;
        static Shader shader;
        static int madeOnFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            kept.Clear();
            camera = null;
            madeOnFrame = -1;
        }

        /// <summary>The picture of <paramref name="model"/> in <paramref name="paint"/>; null until it is made (next frames).</summary>
        public static Texture Get(CarModelLibrary library, int model, Color paint)
        {
            if (!library || library.Count == 0) return null;
            model = Mathf.Clamp(model, 0, library.Count - 1);
            var key = (model, (Color32)paint);
            if (kept.TryGetValue(key, out var picture) && picture && picture.IsCreated()) return picture;
            if (madeOnFrame == Time.frameCount) return null;
            madeOnFrame = Time.frameCount;
            if (kept.Count >= MaxKept) Forget();
            picture = Make(library, model, paint);
            if (picture) kept[key] = picture;
            return picture;
        }

        static void Forget()
        {
            foreach (var picture in kept.Values)
                if (picture) picture.Release();
            kept.Clear();
        }

        static RenderTexture Make(CarModelLibrary library, int model, Color paint)
        {
            if (!shader) shader = Resources.Load<Shader>("Shaders/LoadingFacet");
            if (!shader || !EnsureCamera()) return null;

            var stage = new GameObject("LoadingPortraitStage") { hideFlags = HideFlags.HideAndDontSave };
            stage.transform.position = StageAt;
            var made = new List<Material>();
            Material paintMaterial = null;
            try
            {
                CarVisuals.SpawnShowBody(library, model, paint, stage.transform, out _, out paintMaterial);
                Bounds bounds = default;
                bool any = false;
                foreach (var renderer in stage.GetComponentsInChildren<Renderer>())
                {
                    if (!renderer.enabled || renderer is ParticleSystemRenderer) continue;
                    renderer.gameObject.layer = Layer;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    if (renderer is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++) materials[i] = Facet(materials[i], made);
                    renderer.sharedMaterials = materials;
                    if (!any) bounds = renderer.bounds;
                    else bounds.Encapsulate(renderer.bounds);
                    any = true;
                }
                if (!any) return null;

                var picture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32)
                {
                    name = $"LoadingCar_{model}", antiAliasing = 4, hideFlags = HideFlags.HideAndDontSave,
                };
                picture.Create();
                Frame(bounds);
                camera.targetTexture = picture;
                camera.Render();
                camera.targetTexture = null;
                return picture;
            }
            finally
            {
                Object.DestroyImmediate(stage); // gone before any other camera of this frame could see it
                foreach (var material in made) Object.Destroy(material);
                if (paintMaterial) Object.Destroy(paintMaterial);
            }
        }

        // The whole body in the picture, a little room round it.
        static void Frame(Bounds bounds)
        {
            var t = camera.transform;
            t.position = bounds.center + ViewFrom * (bounds.extents.magnitude + 20f);
            t.rotation = Quaternion.LookRotation(-ViewFrom, Vector3.up);
            float halfWidth = 0f, halfHeight = 0f;
            for (int i = 0; i < 8; i++)
            {
                var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                Vector3 local = t.InverseTransformPoint(corner);
                halfWidth = Mathf.Max(halfWidth, Mathf.Abs(local.x - t.InverseTransformPoint(bounds.center).x));
                halfHeight = Mathf.Max(halfHeight, Mathf.Abs(local.y - t.InverseTransformPoint(bounds.center).y));
            }
            camera.orthographicSize = Mathf.Max(halfHeight, halfWidth * Height / Width) * 1.06f;
            camera.farClipPlane = bounds.extents.magnitude * 2f + 40f;
        }

        static bool EnsureCamera()
        {
            if (camera) return true;
            var go = new GameObject("LoadingPortraitCamera") { hideFlags = HideFlags.HideAndDontSave };
            camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            camera.cullingMask = 1 << Layer;
            camera.nearClipPlane = 0.1f;
            camera.allowHDR = false;
            camera.allowMSAA = true;
            camera.useOcclusionCulling = false;
            return true;
        }

        // The look of a part (its picture and colour), on the flat-lit shader.
        static Material Facet(Material source, List<Material> made)
        {
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            if (source)
            {
                int map = source.HasProperty(BaseMapId) ? BaseMapId : source.HasProperty(MainTexId) ? MainTexId : -1;
                var texture = map >= 0 ? source.GetTexture(map) : null;
                if (texture)
                {
                    material.SetTexture(BaseMapId, texture);
                    material.SetTextureScale(BaseMapId, source.GetTextureScale(map));
                    material.SetTextureOffset(BaseMapId, source.GetTextureOffset(map));
                }
                Color colour = source.HasProperty(BaseColorId) ? source.GetColor(BaseColorId)
                    : source.HasProperty(ColorId) ? source.GetColor(ColorId) : Color.white;
                colour.a = 1f;
                material.SetColor(BaseColorId, colour);
            }
            made.Add(material);
            return material;
        }
    }
}
