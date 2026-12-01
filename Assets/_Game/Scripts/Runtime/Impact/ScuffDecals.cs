using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CarParty.Impact
{
    /// <summary>
    /// The marks a scraping car leaves on what it scrapes (<see cref="CarScrape"/>), as URP decals projected onto the
    /// surface itself: they wrap a curved wall or a corner, never hang in the air, ride along on a moving gate or
    /// pushed crate (each is parented to what it was stamped on), and an invisible wall gets none (there is nothing
    /// drawn there to project onto). The surface's shader must take decals (URP Lit, CarParty/Surface Triplanar...).
    /// <para>
    /// A scrape is one stroke (<see cref="Chain"/>) laid in short segments (<see cref="Stamp"/>), each picking up the
    /// stroke texture (Resources/Impact/T_ScuffStrokes, drawn by Tools/fx/scuff_strokes.py) where the last left off: a
    /// mark that wanders, swells and thins, breaks off and takes again, patchy, never a ruled line. The texture is data
    /// (r paint rubbed on, g scratches and grit, a coverage), tinted per car paint: the stock decal shader takes no
    /// colour, so each paint gets its own small copy.
    /// </para>
    /// At most <see cref="Max"/> segments live at once (the oldest is reused); each fades out over its last seconds.
    /// </summary>
    public static class ScuffDecals
    {
        /// <summary>Segments alive at once, across all cars.</summary>
        public const int Max = 200;
        /// <summary>Seconds a mark stays, the last <see cref="FadeTime"/> of them fading.</summary>
        public const float Lifetime = 12f, FadeTime = 3f;
        /// <summary>How deep (m) the projection reaches either side of the surface.</summary>
        public const float Depth = 0.2f;
        /// <summary>Metres of scrape one length of the stroke texture covers (it tiles on).</summary>
        public const float StripMeters = 4f;

        const string StripPath = "Impact/T_ScuffStrokes";
        const int Rows = 4;

        /// <summary>One scrape's stroke: which of the texture's strokes, mirrored or not, how far along it, how strong.</summary>
        public struct Chain
        {
            public int row;
            public bool flip;
            public float u;
            public float strength;
        }

        /// <summary>A new stroke: a random one of the four, from a random point along it, at its own strength.</summary>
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
        static Color32[] strip;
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
            // The marks on that scene's walls went with it; forget the dead ones.
            live.RemoveAll(m => !m.projector);
            while (spare.Count > 0 && !spare.Peek()) spare.Pop();
        }

        /// <summary>Segments alive now (for tests).</summary>
        public static int Count => live.Count;

        /// <summary>
        /// The next piece of <paramref name="chain"/>'s stroke, from <paramref name="from"/> to <paramref name="to"/> on
        /// the surface facing <paramref name="normal"/> (out of it), <paramref name="width"/> m across, in
        /// <paramref name="paint"/>; stuck to <paramref name="attach"/> (null: the still world). The chain moves on by
        /// the piece's length.
        /// </summary>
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

        /// <summary>
        /// Sets a projector up as a piece of <paramref name="chain"/>'s stroke (public for the editor's preview): projecting
        /// into the surface (its z), along the scrape (its x, the texture's u, picking up where the last piece left
        /// off), across it (its y, the stroke's row).
        /// </summary>
        public static void Place(DecalProjector projector, Vector3 from, Vector3 to, Vector3 normal, Vector3 along, float length,
            float width, Chain chain)
        {
            Vector3 forward = -normal;
            projector.transform.SetPositionAndRotation((from + to) * 0.5f, Quaternion.LookRotation(forward, Vector3.Cross(forward, along)));
            // Exactly end to end: the stroke runs on across the joins (an overlap would draw a darker seam).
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
                // The oldest piece goes to the new one.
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

        // Once a frame (on the marks' root): each piece fades over its last seconds, then goes back to the spares.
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
                        live.RemoveAt(i); // what it was stuck to is gone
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

        // ================= The look =================

        /// <summary>The decal material in <paramref name="paint"/> (shared by every car of about that colour); null
        /// without the stroke texture.</summary>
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

        // The stroke in a paint: where paint is rubbed on, the paint itself (a touch darker); scratches and grit, the
        // paint gone dark and dirty.
        static Texture2D Tinted(Color paint)
        {
            if (!LoadStrip()) return null;
            var smear = Color.Lerp(paint, Color.black, 0.15f);
            var scratch = Color.Lerp(paint, new Color(0.1f, 0.09f, 0.08f), 0.7f);
            var pixels = new Color32[strip.Length];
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
                // Along the scrape it tiles on; across, each stroke keeps to its own row.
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
