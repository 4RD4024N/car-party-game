using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CarParty.Impact
{
    /// <summary>URP decal projectors stamped along a scrape, parented to what they hit; strokes from Resources/Impact/T_ScuffStrokes (Tools/fx/scuff_strokes.py), tinted per car paint</summary>
    public static class ScuffDecals
    {
        public const int Max = 200;
        public const float Lifetime = 12f, FadeTime = 3f;
        public const float Depth = 0.2f;
        public const float StripMeters = 4f;

        const string StripPath = "Impact/T_ScuffStrokes";
        const int Rows = 4;

        public struct Chain
        {
            public int row;
            public bool flip;
            public float u;
            public float strength;
        }

        public static Chain NewChain() => new()
        {
            row = Random.Range(0, Rows),
            flip = Random.value < 0.5f,
            u = Random.value * StripMeters,
            strength = Random.Range(0.7f, 1f),
        };

        class Mark
        {
            public DecalProjector projector;
            public float born, strength;
        }

        static readonly List<Mark> live = new();
        static readonly Stack<DecalProjector> spare = new();
        static readonly Dictionary<int, Material> materials = new();
        static Color32[] strip, tinted;
        static int stripWidth, stripHeight;
        static bool stripLooked;
        static Shader shader;
        static Transform root;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            live.Clear();
            spare.Clear();
            materials.Clear();
            strip = null;
            stripLooked = false;
            root = null;
            SceneManager.sceneUnloaded -= OnUnloaded;
            SceneManager.sceneUnloaded += OnUnloaded;
        }

        static void OnUnloaded(Scene scene)
        {
            live.RemoveAll(m => !m.projector);
            while (spare.Count > 0 && !spare.Peek()) spare.Pop();
        }

        public static int Count => live.Count;

        /// <summary>Lays the next piece of <paramref name="chain"/>'s stroke from <paramref name="from"/> to <paramref name="to"/>; attach null sticks it to the world.</summary>
        public static void Stamp(ref Chain chain, Vector3 from, Vector3 to, Vector3 normal, float width, Color paint, Transform attach)
        {
            if (!Application.isPlaying) return;
            var material = MaterialFor(paint);
            if (!material || normal.sqrMagnitude < 1e-4f) return;
            normal.Normalize();
            Vector3 along = Vector3.ProjectOnPlane(to - from, normal);
            float length = along.magnitude;
            if (length < 0.02f) return;
            along /= length;

            var projector = Take();
            if (!projector) return;
            projector.transform.SetParent(attach ? attach : Root(), false);
            Place(projector, from, to, normal, along, length, width, chain);
            projector.material = material;
            projector.fadeFactor = chain.strength;
            projector.enabled = true;
            live.Add(new Mark { projector = projector, born = Time.time, strength = chain.strength });
            chain.u = Mathf.Repeat(chain.u + length, StripMeters);
        }

        /// <summary>Sets a projector up as one piece of the stroke (public for the editor preview).</summary>
        public static void Place(DecalProjector projector, Vector3 from, Vector3 to, Vector3 normal, Vector3 along, float length,
            float width, Chain chain)
        {
            Vector3 forward = -normal;
            projector.transform.SetPositionAndRotation((from + to) * 0.5f, Quaternion.LookRotation(forward, Vector3.Cross(forward, along)));
            float span = length;
            projector.size = new Vector3(span, width, Depth);
            projector.pivot = Vector3.zero;
            projector.uvScale = new Vector2(span / StripMeters, (chain.flip ? -1f : 1f) / Rows);
            projector.uvBias = new Vector2(chain.u / StripMeters, (chain.row + (chain.flip ? 1f : 0f)) / Rows);
        }

        static Transform Root()
        {
            if (root) return root;
            var go = new GameObject("[Fx] Scuffs");
            go.AddComponent<Fader>();
            root = go.transform;
            return root;
        }

        static DecalProjector Take()
        {
            while (spare.Count > 0)
            {
                var reused = spare.Pop();
                if (reused) return reused;
            }
            if (live.Count >= Max)
            {
                var oldest = live[0];
                live.RemoveAt(0);
                if (oldest.projector) return oldest.projector;
            }
            var go = new GameObject("Scuff");
            var projector = go.AddComponent<DecalProjector>();
            projector.drawDistance = 120f;
            projector.fadeScale = 0.85f;
            projector.scaleMode = DecalScaleMode.ScaleInvariant;
            return projector;
        }

        // fades each piece over its last seconds, then returns it to the spares
        sealed class Fader : MonoBehaviour
        {
            void Update()
            {
                float now = Time.time;
                for (int i = live.Count - 1; i >= 0; i--)
                {
                    var mark = live[i];
                    if (!mark.projector)
                    {
                        live.RemoveAt(i);
                        continue;
                    }
                    float age = now - mark.born;
                    if (age < Lifetime - FadeTime) continue;
                    if (age >= Lifetime)
                    {
                        mark.projector.enabled = false;
                        mark.projector.transform.SetParent(transform, false);
                        spare.Push(mark.projector);
                        live.RemoveAt(i);
                        continue;
                    }
                    mark.projector.fadeFactor = mark.strength * (Lifetime - age) / FadeTime;
                }
            }

            void OnDestroy()
            {
                if (root == transform) root = null;
            }
        }

        /// <summary>Makes a paint's material ahead of its first scrape; false when it was there already (or cannot be made).</summary>
        public static bool Warm(Color paint)
        {
            int before = materials.Count;
            MaterialFor(paint);
            return materials.Count != before;
        }

        /// <summary>The decal material for <paramref name="paint"/>, shared by similar colours; null without the stroke texture.</summary>
        public static Material MaterialFor(Color paint)
        {
            Color32 c = paint;
            int key = (c.r >> 3) << 10 | (c.g >> 3) << 5 | (c.b >> 3);
            if (materials.TryGetValue(key, out var material) && material) return material;
            if (!shader) shader = Shader.Find("Shader Graphs/Decal");
            var texture = shader ? Tinted(paint) : null;
            if (!texture) return null;
            material = new Material(shader) { name = "Scuff_" + key, enableInstancing = true, hideFlags = HideFlags.DontSave };
            material.SetTexture("Base_Map", texture);
            if (material.HasProperty("Normal_Blend")) material.SetFloat("Normal_Blend", 0f);
            materials[key] = material;
            return material;
        }

        // rubbed-on paint is the paint a touch darker; scratches and grit are dark and dirty
        static Texture2D Tinted(Color paint)
        {
            if (!LoadStrip()) return null;
            var smear = Color.Lerp(paint, Color.black, 0.15f);
            var scratch = Color.Lerp(paint, new Color(0.1f, 0.09f, 0.08f), 0.7f);
            // a megabyte: one for all paints
            if (tinted == null || tinted.Length != strip.Length) tinted = new Color32[strip.Length];
            var pixels = tinted;
            for (int i = 0; i < strip.Length; i++)
            {
                var p = strip[i];
                int sum = p.r + p.g;
                float paintShare = sum > 0 ? p.r / (float)sum : 1f;
                Color c = Color.Lerp(scratch, smear, paintShare);
                c.a = p.a / 255f;
                pixels[i] = c;
            }
            var texture = new Texture2D(stripWidth, stripHeight, TextureFormat.RGBA32, true)
            {
                name = "ScuffStrokes", filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave,
                wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        static bool LoadStrip()
        {
            if (strip != null) return true;
            if (stripLooked) return false;
            stripLooked = true;
            var source = Resources.Load<Texture2D>(StripPath);
            if (!source || !source.isReadable)
            {
                Debug.LogWarning($"[CarParty] Scuffs: Resources/{StripPath} missing or not readable (Car Party/Surfaces/Create Drive Surface Assets sets it up).");
                return false;
            }
            strip = source.GetPixels32();
            stripWidth = source.width;
            stripHeight = source.height;
            return true;
        }
    }
}
