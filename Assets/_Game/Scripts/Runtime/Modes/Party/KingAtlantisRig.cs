using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What moves in the king's Batık Atlantis, each machine on its own clock (none of it touches a car, so none of it is
    /// networked): the kelp swaying about its feet, fish schools circling, the caustics crawling over the floors and the
    /// water's surface overhead, the sun's shafts breathing, the temples' team beacons turning. It owns the meshes,
    /// materials and textures it makes for these, and lets them go with the arena.
    /// </summary>
    public sealed class KingAtlantisRig : MonoBehaviour
    {
        struct Kelp
        {
            public Transform pivot;
            public float phase, amount;
        }

        struct Swimmer
        {
            public Transform body;
            public Vector3 rest;
            public float phase;
        }

        struct School
        {
            public Transform transform;
            public Vector3 middle;
            public float reachX, reachZ, bob, speed, phase;
            public int first, count;
        }

        const string TextureSlot = "_BaseMap";
        const float SurfaceY = 34f;

        readonly List<Kelp> kelp = new();
        readonly List<Swimmer> swimmers = new();
        readonly List<School> schools = new();
        readonly List<Transform> beacons = new();
        readonly List<Object> owned = new();
        Material causticsA, causticsB, surface, shaftsA, shaftsB;
        Color shaftColour;

        // ================= Parts =================

        public void AddKelp(Transform pivot, float phase, float amount) =>
            kelp.Add(new Kelp { pivot = pivot, phase = phase, amount = amount });

        public void AddBeacon(Transform beacon) => beacons.Add(beacon);

        /// <summary>A material this rig lets go with the arena.</summary>
        public T Own<T>(T thing) where T : Object
        {
            owned.Add(thing);
            return thing;
        }

        /// <summary>A school of <paramref name="count"/> circling an ellipse about <paramref name="middle"/> (no colliders).</summary>
        public void AddSchool(Transform root, Vector3 middle, float reachX, float reachZ, float speed, string art, Vector3 size, int count, System.Random random)
        {
            if (!ArenaKit.HasModel(art)) return;
            var school = new GameObject("FishSchool").transform;
            school.SetParent(root, false);
            int first = swimmers.Count;
            for (int i = 0; i < count; i++)
            {
                float scale = 1f + (float)random.NextDouble() * 0.45f;
                var fish = ArenaKit.Box(school, "Fish", middle, size * scale, Color.white, collider: false, art: art);
                foreach (var r in fish.GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                // A loose school: rows behind the leader, wider toward the back.
                float row = i / 3 * 1.9f, side = (i % 3 - 1) * (1.5f + row * 0.18f);
                var rest = new Vector3(side + (float)random.NextDouble() * 0.5f, (float)random.NextDouble() * 1.8f - 0.9f, -row);
                fish.transform.localPosition = rest;
                swimmers.Add(new Swimmer { body = fish.transform, rest = rest, phase = (float)random.NextDouble() * 6.28f });
            }
            schools.Add(new School
            {
                transform = school,
                middle = middle,
                reachX = reachX,
                reachZ = reachZ,
                bob = 0.8f + (float)random.NextDouble(),
                speed = speed,
                phase = (float)random.NextDouble() * 6.28f,
                first = first,
                count = count,
            });
        }

        // ================= Water and light =================

        /// <summary>
        /// The caustics on the given floors (x0, x1, z0, z1, y) and on sloping quads (world corners), two layers crawling
        /// across each other, each a few cm over the floor. Flat, see-through, no colliders, no shadows.
        /// </summary>
        public void Caustics(IEnumerable<(float x0, float x1, float z0, float z1, float y)> floors, IEnumerable<(Vector3 a, Vector3 b, Vector3 c, Vector3 d)> slopes)
        {
            var pattern = Own(MakeCausticTexture());
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            foreach (var (x0, x1, z0, z1, y) in floors)
                AddQuad(v, uv, t, new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0));
            foreach (var (a, b, c, d) in slopes)
                AddQuad(v, uv, t, a, b, c, d);
            var mesh = Own(MakeMesh("KingAtlantisCaustics", v, uv, t));
            causticsA = Layer("CausticsA", mesh, pattern, 0.06f, new Color(0.62f, 1f, 0.92f, 0.5f), new Vector2(1f / 15f, 1f / 15f));
            causticsB = Layer("CausticsB", mesh, pattern, 0.09f, new Color(0.45f, 0.9f, 1f, 0.34f), new Vector2(1f / 23f, 1f / 23f));

            // The sea's surface overhead, seen from below: the same pattern, wider, on a sheet facing down.
            v.Clear();
            uv.Clear();
            t.Clear();
            const float reach = 420f;
            AddQuad(v, uv, t, new Vector3(-reach, 0f, -reach), new Vector3(reach, 0f, -reach), new Vector3(reach, 0f, reach), new Vector3(-reach, 0f, reach));
            var sheet = Own(MakeMesh("KingAtlantisSurface", v, uv, t));
            surface = Layer("WaterSurface", sheet, pattern, 0f, new Color(0.72f, 1f, 0.98f, 0.62f), new Vector2(1f / 30f, 1f / 30f));
            surface.SetFloat("_Cull", 0f);
            surface.SetFloat("_DstBlendAlpha", 1f);
            surfaceBody.position = surfaceAt;
        }

        Transform surfaceBody;
        Vector3 surfaceAt;

        /// <summary>Where the surface sheet hangs (the arena's middle, <see cref="SurfaceY"/> up).</summary>
        public void SetMiddle(Vector3 middle) => surfaceAt = middle + Vector3.up * SurfaceY;

        // One additive layer of the pattern over a mesh in world space.
        Material Layer(string name, Mesh mesh, Texture2D pattern, float lift, Color colour, Vector2 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = Vector3.up * lift;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var material = Own(Additive(colour));
            material.SetTexture(TextureSlot, pattern);
            material.SetTextureScale(TextureSlot, scale);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (name == "WaterSurface") surfaceBody = go.transform;
            return material;
        }

        static Material Additive(Color colour)
        {
            var material = ArenaKit.Fade(colour);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            return material;
        }

        /// <summary>The sun's shafts: soft crossed sheets leaning along the light, fading out above the floor.</summary>
        public void Shafts(Vector3 middle, Vector3 sunAngles, float halfX, float halfZ, int count, System.Random random)
        {
            shaftColour = new Color(0.72f, 1f, 0.95f, 1f);
            var soft = Own(MakeShaftTexture());
            shaftsA = Own(Additive(new Color(shaftColour.r, shaftColour.g, shaftColour.b, 0.1f)));
            shaftsB = Own(Additive(new Color(shaftColour.r, shaftColour.g, shaftColour.b, 0.1f)));
            foreach (var m in new[] { shaftsA, shaftsB })
            {
                m.SetTexture(TextureSlot, soft);
                m.SetFloat("_Cull", 0f);
            }
            var mesh = Own(MakeShaftMesh());
            Vector3 down = Quaternion.Euler(sunAngles) * Vector3.forward;
            Quaternion lean = Quaternion.FromToRotation(Vector3.up, -down);
            float length = (SurfaceY + 2f) / Mathf.Max(0.2f, -down.y);
            for (int i = 0; i < count; i++)
            {
                float x = Mathf.Lerp(-halfX, halfX, (float)random.NextDouble());
                float z = Mathf.Lerp(-halfZ, halfZ, (float)random.NextDouble());
                float width = Mathf.Lerp(5f, 11f, (float)random.NextDouble());
                var go = new GameObject("SunShaft");
                go.transform.SetParent(transform, false);
                Vector3 foot = middle + new Vector3(x, -2f, z);
                go.transform.SetPositionAndRotation(foot - down * (length * 0.5f), lean * Quaternion.Euler(0f, (float)random.NextDouble() * 90f, 0f));
                go.transform.localScale = new Vector3(width, length, width);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = i % 2 == 0 ? shaftsA : shaftsB;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        // ================= Animation =================

        void Update()
        {
            float now = Time.time;
            foreach (var k in kelp)
                if (k.pivot)
                    k.pivot.localRotation = Quaternion.Euler(Mathf.Sin(now * 0.8f + k.phase) * k.amount, 0f,
                        Mathf.Sin(now * 0.53f + k.phase * 1.7f) * k.amount * 0.8f);

            foreach (var school in schools)
            {
                if (!school.transform) continue;
                float angle = school.phase + now * school.speed;
                Vector3 at = school.middle + new Vector3(Mathf.Cos(angle) * school.reachX, Mathf.Sin(angle * 2.3f) * school.bob, Mathf.Sin(angle) * school.reachZ);
                Vector3 along = new Vector3(-Mathf.Sin(angle) * school.reachX, 0f, Mathf.Cos(angle) * school.reachZ) * Mathf.Sign(school.speed);
                school.transform.SetPositionAndRotation(at, Quaternion.LookRotation(along.sqrMagnitude > 1e-4f ? along : Vector3.forward));
                for (int i = school.first; i < school.first + school.count; i++)
                {
                    var fish = swimmers[i];
                    if (!fish.body) continue;
                    fish.body.localPosition = fish.rest + new Vector3(Mathf.Sin(now * 0.9f + fish.phase) * 0.3f, Mathf.Sin(now * 1.3f + fish.phase) * 0.2f, 0f);
                    fish.body.localRotation = Quaternion.Euler(0f, Mathf.Sin(now * 7f + fish.phase) * 11f, 0f);
                }
            }

            foreach (var beacon in beacons)
                if (beacon) beacon.rotation = Quaternion.Euler(35f, now * 45f, 35f);

            if (causticsA) causticsA.SetTextureOffset(TextureSlot, new Vector2(now * 0.022f, now * 0.016f));
            if (causticsB) causticsB.SetTextureOffset(TextureSlot, new Vector2(-now * 0.017f, now * 0.024f));
            if (surface) surface.SetTextureOffset(TextureSlot, new Vector2(now * 0.012f, -now * 0.01f));
            if (shaftsA) ArenaKit.SetColor(shaftsA, ShaftColour(now, 0f));
            if (shaftsB) ArenaKit.SetColor(shaftsB, ShaftColour(now, 2.2f));
        }

        Color ShaftColour(float now, float phase) =>
            new(shaftColour.r, shaftColour.g, shaftColour.b, 0.1f + 0.05f * Mathf.Sin(now * 0.55f + phase) + 0.02f * Mathf.Sin(now * 1.7f + phase * 2f));

        void OnDestroy()
        {
            foreach (var thing in owned)
                if (thing) Destroy(thing);
            owned.Clear();
        }

        // ================= Meshes and textures =================

        // World-space tiling: the pattern runs on across neighbouring floors. Faces up from the order a, b, c, d.
        static void AddQuad(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int n = v.Count;
            foreach (var p in new[] { a, b, c, d })
            {
                v.Add(p);
                uv.Add(new Vector2(p.x, p.z));
            }
            t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
        }

        static Mesh MakeMesh(string name, List<Vector3> v, List<Vector2> uv, List<int> t)
        {
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            var white = new Color32[v.Count];
            for (int i = 0; i < white.Length; i++) white[i] = new Color32(255, 255, 255, 255);
            mesh.colors32 = white;
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            return mesh;
        }

        // Two crossed sheets, 1 x 1 x 1 about the middle, v = 1 at the top.
        static Mesh MakeShaftMesh()
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            foreach (var across in new[] { Vector3.right, Vector3.forward })
            {
                int n = v.Count;
                v.Add(-across * 0.5f + Vector3.down * 0.5f);
                v.Add(across * 0.5f + Vector3.down * 0.5f);
                v.Add(across * 0.5f + Vector3.up * 0.5f);
                v.Add(-across * 0.5f + Vector3.up * 0.5f);
                uv.Add(new Vector2(0f, 0f));
                uv.Add(new Vector2(1f, 0f));
                uv.Add(new Vector2(1f, 1f));
                uv.Add(new Vector2(0f, 1f));
                t.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
            }
            return MakeMesh("KingAtlantisShaft", v, uv, t);
        }

        // Soft across, strongest high up, gone before the foot (it never shows a cut against the floor).
        static Texture2D MakeShaftTexture()
        {
            const int size = 64;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, w = (y + 0.5f) / size;
                float across = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 2f);
                float along = Mathf.SmoothStep(0.08f, 0.55f, w) * Mathf.Lerp(0.6f, 1f, w);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * across * along));
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "KingAtlantisShaftSoft", wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        // A tiling web of bright lines: the white of the texture, its alpha the light.
        static Texture2D MakeCausticTexture()
        {
            const int size = 192;
            const float tau = Mathf.PI * 2f, inten = 0.005f, time = 1.7f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float px = (float)x / size * tau - 250f, py = (float)y / size * tau - 250f;
                float ix = px, iy = py, c = 1f;
                for (int n = 0; n < 5; n++)
                {
                    float t = time * (1f - 3.5f / (n + 1));
                    float nx = px + Mathf.Cos(t - ix) + Mathf.Sin(t + iy);
                    float ny = py + Mathf.Sin(t - iy) + Mathf.Cos(t + ix);
                    ix = nx;
                    iy = ny;
                    float sx = Mathf.Sin(ix + t), sy = Mathf.Cos(iy + t);
                    float a = px * (Mathf.Abs(sx) > 1e-5f ? inten / sx : 0f), b = py * (Mathf.Abs(sy) > 1e-5f ? inten / sy : 0f);
                    float length = Mathf.Sqrt(a * a + b * b);
                    if (length > 1e-5f) c += 1f / length;
                }
                c /= 5f;
                c = 1.17f - Mathf.Pow(Mathf.Max(c, 0f), 1.4f);
                float light = Mathf.Clamp01(Mathf.Pow(Mathf.Abs(c), 8f));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * light));
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "KingAtlantisCaustic",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
