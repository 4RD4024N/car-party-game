using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// The car's extras picked in the garage: the rims' paint and a hat on the roof.
    /// <para>
    /// Rims: on a model with its own materials, the face of each wheel's rim (its "Rim..." or "Steel" material; failing
    /// that the lightest one that is not the tyre's rubber) gets a per-car copy in the chosen colour, with less metal so
    /// the colour reads under the import's toned-down reflections. -1 puts the model's own rims back.
    /// </para>
    /// <para>
    /// Hats: Resources/Hats/&lt;id&gt;.fbx (ArtSource/Hats/gen_hats.py), base at the origin, front +Z. Set on the roof's
    /// highest middle point, measured once per model from its own meshes, and scaled to the roof's width. Inside the
    /// body, so it leans with it. A "HatPaint" material on the hat takes the car's colour; a child named "propeller"
    /// spins with the car's speed.
    /// </para>
    /// </summary>
    public partial class CarVisuals
    {
        /// <summary>The rim paints (named rim.0 ... in the tables): silver, black, gunmetal, white, gold, bronze, red, blue, yellow, green, orange, pink.</summary>
        public static readonly Color[] RimColors =
        {
            new(0.80f, 0.81f, 0.83f),
            new(0.06f, 0.06f, 0.07f),
            new(0.27f, 0.28f, 0.30f),
            new(0.94f, 0.94f, 0.92f),
            new(0.88f, 0.67f, 0.20f),
            new(0.56f, 0.33f, 0.17f),
            new(0.84f, 0.10f, 0.10f),
            new(0.12f, 0.38f, 0.86f),
            new(0.98f, 0.82f, 0.10f),
            new(0.18f, 0.70f, 0.25f),
            new(0.98f, 0.48f, 0.08f),
            new(0.95f, 0.40f, 0.70f),
        };

        /// <summary>The hats, in garage order: their file names in Resources/Hats (named hat.0 ... in the tables).</summary>
        public static readonly string[] HatIds = { "tophat", "cowboy", "cap", "party", "crown", "viking", "chef", "wizard", "beanie", "propeller" };

        const string HatName = "Hat", HatPaintName = "HatPaint", PropellerName = "propeller";
        // A painted rim's metal at most: the import turns the rims' reflections off, and metal without them is dark.
        const float PaintedRimMetallic = 0.2f;
        // The roof width a hat is modelled for (m); a wider or narrower roof scales it, within limits.
        const float HatRoofWidth = 1.1f, HatMinScale = 0.75f, HatMaxScale = 1.3f;

        readonly List<(Renderer renderer, Material[] stock)> rimStock = new();
        readonly Dictionary<Material, Material> rimCopies = new();
        Material hatPaint;
        // The hat knocked off: when it comes back (-1: on the roof), and how long after that it stays put whatever hits.
        float hatBackAt = -1f, hatSafeUntil;
        bool hatHooked;

        /// <summary>A hit at least this hard (equivalent m/s) knocks the hat off; it is back on the roof this long after.</summary>
        const float HatKnockFrom = Impact.ImpactEvent.SmashFrom, HatAway = 3.6f, HatGrace = 1.2f;

        static readonly Dictionary<string, GameObject> HatPrefabs = new();
        static readonly Dictionary<Object, (Vector3 top, float width)> Roofs = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCosmetics()
        {
            HatPrefabs.Clear();
            Roofs.Clear();
        }

        static string NameOf(Material m) => m ? m.name.Replace(" (Instance)", "") : "";

        static bool IsTyre(string name)
        {
            name = name.ToLowerInvariant();
            return name.Contains("tyre") || name.Contains("tire") || name.Contains("rubber");
        }

        /// <summary>
        /// The slot of a wheel's materials that is its rim's face: the one named "Rim..." (not the barrel's RimShade or
        /// RimDark) or "Steel"; otherwise the lightest that is not the tyre or a caliper. -1 when there is none.
        /// </summary>
        public static int RimSlot(Material[] materials)
        {
            if (materials == null) return -1;
            for (int i = 0; i < materials.Length; i++)
            {
                string n = NameOf(materials[i]);
                if ((n.StartsWith("Rim") && !n.StartsWith("RimShade") && !n.StartsWith("RimDark")) || n.StartsWith("Steel")) return i;
            }
            int best = -1;
            float bestLuma = 0.04f;
            for (int i = 0; i < materials.Length; i++)
            {
                var m = materials[i];
                if (!m || !m.HasProperty(BaseColorId)) continue;
                string n = NameOf(m);
                if (IsTyre(n) || n.StartsWith("Caliper")) continue;
                Color c = m.GetColor(BaseColorId);
                float luma = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                if (luma > bestLuma)
                {
                    bestLuma = luma;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>
        /// How light a material looks rather than its base colour: metal shows little of its colour as diffuse light,
        /// and with its reflections turned off (the import does that to the rims) little else either.
        /// </summary>
        public static Color ApparentColor(Material m)
        {
            Color c = m && m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : new Color(0.62f, 0.63f, 0.65f);
            float metal = m && m.HasProperty(MetallicId) ? m.GetFloat(MetallicId) : 0f;
            bool reflects = !(m && m.IsKeywordEnabled("_ENVIRONMENTREFLECTIONS_OFF"));
            float k = 1f - metal * (reflects ? 0.5f : 0.85f);
            return new Color(c.r * k, c.g * k, c.b * k, 1f);
        }

        // ---------------- Rims ----------------

        void PaintRims()
        {
            if (!Application.isPlaying) return;
            foreach (var (r, stock) in rimStock)
                if (r) r.sharedMaterials = stock;
            rimStock.Clear();
            RimVersion++;
            if (rimColor < 0 || !library || library.Count == 0 || !body) return;
            var entry = library[model];
            // The kit's cars share one colormap material over the whole car: their rims cannot be painted alone.
            if (!entry.ownMaterials) return;
            Color paint = RimColors[rimColor];
            foreach (string node in entry.wheelNodes)
            {
                var wheel = FindDeep(body, node);
                if (!wheel) continue;
                foreach (var r in wheel.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.StartsWith("caliper") || r.name == "WheelBlur") continue;
                    var materials = r.sharedMaterials;
                    int slot = RimSlot(materials);
                    if (slot < 0) continue;
                    rimStock.Add((r, (Material[])materials.Clone()));
                    materials[slot] = RimCopy(materials[slot], paint);
                    r.sharedMaterials = materials;
                }
            }
        }

        Material RimCopy(Material source, Color paint)
        {
            if (!rimCopies.TryGetValue(source, out var copy) || !copy)
            {
                copy = new Material(source) { name = NameOf(source) + " (paint)" };
                rimCopies[source] = copy;
            }
            copy.SetColor(BaseColorId, paint);
            if (copy.HasProperty(MetallicId)) copy.SetFloat(MetallicId, Mathf.Min(source.GetFloat(MetallicId), PaintedRimMetallic));
            return copy;
        }

        void ClearRimCopies()
        {
            foreach (var copy in rimCopies.Values)
                if (copy) Destroy(copy);
            rimCopies.Clear();
        }

        // ---------------- Hat ----------------

        void Dress()
        {
            if (!Application.isPlaying) return;
            if (body)
            {
                var old = body.Find(HatName);
                if (old)
                {
                    old.name = HatName + " (old)";
                    Destroy(old.gameObject);
                }
            }
            if (hatPaint)
            {
                Destroy(hatPaint);
                hatPaint = null;
            }
            if (hat < 0 || !body || !library || library.Count == 0) return;
            // A model only a mode hands out (the night hunt's creature) wears none.
            if (library.Selectable(model) != model) return;
            var worn = PutHat(body, library[model], hat);
            if (!worn) return;
            TintHat();
            HookHat();
        }

        // Every machine hears every hit (CarDamage.HitTaken), so the hat flies off everywhere at once.
        void HookHat()
        {
            if (hatHooked || !TryGetComponent(out CarDamage damage)) return;
            damage.HitTaken += OnHitTaken;
            hatHooked = true;
        }

        void OnHitTaken(in Impact.ImpactEvent e)
        {
            if (e.equivalent >= HatKnockFrom) KnockHat(e.point, e.equivalent);
        }

        void Update()
        {
            if (!Application.isPlaying || hat < 0) return;
            if (hatBackAt >= 0f)
            {
                if (Time.time < hatBackAt) return;
                hatBackAt = -1f;
                Dress();
                hatSafeUntil = Time.time + HatGrace;
                if (body && body.Find(HatName) is { } back && back.TryGetComponent(out HatJiggle jiggle)) jiggle.Pop();
                return;
            }
            // Upside down, it falls off.
            if (transform.up.y < -0.3f) KnockHat(transform.position + transform.up * 0.6f, 5f);
        }

        /// <summary>The hat off the roof, flying from a hit at <paramref name="from"/> of <paramref name="strength"/> (equivalent m/s); back on in a few seconds.</summary>
        void KnockHat(Vector3 from, float strength)
        {
            if (hatBackAt >= 0f || Time.time < hatSafeUntil || !body) return;
            var car = GetComponent<CarController>();
            if (car && !car.IsInWorld) return;
            var worn = body.Find(HatName);
            if (!worn) return;
            worn.name = HatName + " (flying)";
            worn.SetParent(null, true);
            Vector3 away = Vector3.ProjectOnPlane(worn.position - from, Vector3.up);
            away = away.sqrMagnitude > 1e-4f ? away.normalized : -transform.forward;
            Vector3 velocity = (car ? car.Velocity * 0.85f : Vector3.zero) + away * (2f + strength * 0.25f)
                               + Vector3.up * (3f + strength * 0.2f);
            worn.gameObject.AddComponent<HatFlight>().Launch(velocity, hatPaint, GetComponentsInChildren<Collider>());
            hatPaint = null; // the flying hat owns its paint now
            hatBackAt = Time.time + HatAway;
        }

        void TintHat()
        {
            if (!Application.isPlaying || !body) return;
            var worn = body.Find(HatName);
            if (!worn) return;
            foreach (var r in worn.GetComponentsInChildren<Renderer>(true))
            {
                var materials = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (!materials[i] || materials[i] == hatPaint || !NameOf(materials[i]).StartsWith(HatPaintName)) continue;
                    if (!hatPaint) hatPaint = new Material(materials[i]) { name = "HatPaint (car)" };
                    materials[i] = hatPaint;
                    changed = true;
                }
                if (changed) r.sharedMaterials = materials;
            }
            if (hatPaint) hatPaint.SetColor(BaseColorId, color);
        }

        static GameObject HatPrefab(int index)
        {
            if (index < 0 || index >= HatIds.Length) return null;
            string id = HatIds[index];
            if (HatPrefabs.TryGetValue(id, out var prefab) && prefab) return prefab;
            prefab = Resources.Load<GameObject>("Hats/" + id);
            if (prefab) HatPrefabs[id] = prefab;
            return prefab;
        }

        /// <summary>Hat <paramref name="index"/> on the roof of <paramref name="body"/> (a model of <paramref name="entry"/>), or null.</summary>
        static GameObject PutHat(Transform body, CarModelLibrary.Entry entry, int index)
        {
            var prefab = HatPrefab(index);
            if (!prefab || !RoofOf(body, entry, out Vector3 top, out float width)) return null;
            var go = Instantiate(prefab, body, false);
            go.name = HatName;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            float bodyScale = Mathf.Max(1e-4f, entry.scale);
            float scale = Mathf.Clamp(width * bodyScale / HatRoofWidth, HatMinScale, HatMaxScale);
            go.transform.localPosition = top;
            // Facing the car's front: the body may be turned inside the car (a model authored facing back).
            go.transform.localRotation = Quaternion.Inverse(entry.localRotation) * prefab.transform.localRotation;
            go.transform.localScale = prefab.transform.localScale * (scale / bodyScale);
            go.AddComponent<HatJiggle>().Setup(HatIds[index]);
            // Below the root only: the propeller hat's own file (and so its root) is named "propeller" too.
            foreach (Transform child in go.GetComponentsInChildren<Transform>(true))
                if (child != go.transform && child.name.StartsWith(PropellerName) && child.GetComponent<Renderer>())
                {
                    child.gameObject.AddComponent<HatPropeller>();
                    break;
                }
            return go;
        }

        /// <summary>
        /// The roof in the body's own space: the highest point of a strip down the car's middle (an aerial or the odd
        /// stray vertex left out), at the middle of the roof lengthwise; and the roof's width there. Once per model.
        /// </summary>
        static bool RoofOf(Transform body, CarModelLibrary.Entry entry, out Vector3 top, out float width)
        {
            top = Vector3.zero;
            width = HatRoofWidth;
            if (!entry.model) return false;
            if (Roofs.TryGetValue(entry.model, out var cached))
            {
                (top, width) = cached;
                return true;
            }

            var wheelRoots = new List<Transform>();
            foreach (string node in entry.wheelNodes)
            {
                var wheel = FindDeep(body, node);
                if (wheel) wheelRoots.Add(wheel);
            }
            var lampRig = body.Find(LampRigName);
            var points = new List<Vector3>();
            foreach (var filter in body.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                if (lampRig && filter.transform.IsChildOf(lampRig)) continue;
                if (filter.name.StartsWith(HatName) || filter.transform.parent && filter.transform.parent.name.StartsWith(HatName)) continue;
                if (wheelRoots.Exists(w => filter.transform.IsChildOf(w))) continue;
                Matrix4x4 toBody = body.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices) points.Add(toBody.MultiplyPoint3x4(v));
            }

            if (points.Count < 16)
            {
                // A skinned model: its renderers' bounds.
                bool any = false;
                Bounds b = default;
                foreach (var r in body.GetComponentsInChildren<Renderer>(true))
                {
                    if (lampRig && r.transform.IsChildOf(lampRig)) continue;
                    var local = new Bounds(body.InverseTransformPoint(r.bounds.center), Vector3.zero);
                    local.Encapsulate(body.InverseTransformPoint(r.bounds.min));
                    local.Encapsulate(body.InverseTransformPoint(r.bounds.max));
                    if (!any) b = local;
                    else b.Encapsulate(local);
                    any = true;
                }
                if (!any) return false;
                top = new Vector3(b.center.x, b.max.y, b.center.z);
                width = b.size.x * 0.6f;
                Roofs[entry.model] = (top, width);
                return true;
            }

            float minX = float.MaxValue, maxX = float.MinValue;
            foreach (var p in points)
            {
                minX = Mathf.Min(minX, p.x);
                maxX = Mathf.Max(maxX, p.x);
            }
            float midX = (minX + maxX) * 0.5f, half = (maxX - minX) * 0.5f;
            var strip = points.FindAll(p => Mathf.Abs(p.x - midX) < half * 0.25f);
            if (strip.Count < 8) strip = points;
            strip.Sort((a, b) => a.y.CompareTo(b.y));
            float topY = strip[Mathf.Clamp(Mathf.RoundToInt((strip.Count - 1) * 0.995f), 0, strip.Count - 1)].y;
            float sumZ = 0f;
            int n = 0;
            foreach (var p in strip)
            {
                if (p.y < topY - 0.04f || p.y > topY + 0.01f) continue;
                sumZ += p.z;
                n++;
            }
            float midZ = n > 0 ? sumZ / n : 0f;
            var across = new List<float>();
            foreach (var p in points)
                if (p.y > topY - 0.08f && Mathf.Abs(p.z - midZ) < 0.4f) across.Add(p.x);
            if (across.Count >= 4)
            {
                across.Sort();
                width = across[Mathf.RoundToInt((across.Count - 1) * 0.98f)] - across[Mathf.RoundToInt((across.Count - 1) * 0.02f)];
            }
            else width = half;
            top = new Vector3(midX, topY, midZ);
            Roofs[entry.model] = (top, width);
            return true;
        }
    }

    /// <summary>A hat knocked off a car: tumbles away on its own (every machine its own copy), then shrinks away.</summary>
    public class HatFlight : MonoBehaviour
    {
        const float Life = 3.3f, Shrink = 0.35f;

        float born;
        Vector3 startScale;
        Material owned;

        public void Launch(Vector3 velocity, Material ownedPaint, Collider[] ignore)
        {
            owned = ownedPaint;
            if (TryGetComponent(out HatJiggle jiggle)) jiggle.enabled = false;
            var filter = GetComponent<MeshFilter>();
            Bounds b = filter && filter.sharedMesh ? filter.sharedMesh.bounds : new Bounds(Vector3.up * 0.2f, Vector3.one * 0.4f);
            var box = gameObject.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = Vector3.Max(b.size, Vector3.one * 0.05f);
            if (ignore != null)
                foreach (var c in ignore)
                    if (c) Physics.IgnoreCollision(box, c);
            var rb = gameObject.AddComponent<Rigidbody>();
            rb.mass = 1.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.linearVelocity = velocity;
            rb.angularVelocity = Random.onUnitSphere * Random.Range(5f, 11f);
            born = Time.time;
            startScale = transform.localScale;
        }

        void Update()
        {
            float age = Time.time - born;
            if (age > Life - Shrink) transform.localScale = startScale * Mathf.Clamp01((Life - age) / Shrink);
            if (age >= Life) Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (owned) Destroy(owned);
        }
    }

    /// <summary>The propeller hat's propeller: spins about its hat's up axis, faster as the car goes faster.</summary>
    public class HatPropeller : MonoBehaviour
    {
        const float IdleSpin = 240f, SpinPerMetre = 160f, MaxSpin = 2400f; // degrees a second; per m/s of speed

        CarController car;

        void Awake() => car = GetComponentInParent<CarController>();

        void Update()
        {
            float speed = car ? car.Velocity.magnitude : 0f;
            float spin = Mathf.Min(MaxSpin, IdleSpin + speed * SpinPerMetre);
            Vector3 axis = transform.parent ? transform.parent.up : Vector3.up;
            transform.Rotate(axis, spin * Time.deltaTime, Space.World);
        }
    }
}
