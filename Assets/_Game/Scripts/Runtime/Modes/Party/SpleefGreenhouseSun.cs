using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>
    /// Cam Sera's looks on every machine: the sunbeam patch (a bright window-lattice cookie laid on the cells that are
    /// still there, clipped to each, with a shaft of light rising to the sun and a warm spot on the cars in it), a few
    /// fixed sun shafts through the dome, and the palms and baskets swaying. Purely visual: the crumbling rule is the
    /// host's (<see cref="SpleefMode.SunbeamCentre"/> is the same on every machine).
    /// </summary>
    public sealed class SpleefGreenhouseSun : MonoBehaviour
    {
        public static readonly Vector3 SunAngles = new(62f, -40f, 0f);

        // Above everything else on a cell: warning overlay +0.015, launcher ring +0.03, launcher hub +0.055. See-through
        // and writing no depth, so it can never fight with what is under it.
        const float CookieLift = 0.08f;
        const float CookieFade = 1.5f;     // past the patch's edge, where the cookie fades out (half bright at the edge itself)
        const float ShaftHeight = 34f;
        static readonly Color SunColor = new(1f, 0.93f, 0.66f, 0.62f);
        const float SunBrightness = 2.3f;
        static readonly Color32 CookieTint = new(255, 255, 255, 255);
        static readonly Color32 ShaftFoot = new(255, 250, 225, 70), ShaftTop = new(255, 250, 225, 0);
        static readonly Vector2 PaneUv = new(0.3f, 0.3f); // the middle of a pane: pure light, for the shafts

        readonly List<Object> owned = new();
        readonly List<Vector3> vertices = new();
        readonly List<Vector2> uvs = new();
        readonly List<Color32> colors = new();
        readonly List<int> triangles = new();
        readonly List<(Transform pivot, Quaternion rest, float degrees, float rate, float phase)> swaying = new();

        SpleefMode mode;
        Mesh patch;
        Light spot;
        Vector3 toSun;

        public void Keep(Object thing) => owned.Add(thing);

        public void Sway(Transform pivot, float degrees, float rate, float phase) =>
            swaying.Add((pivot, pivot.rotation, degrees, rate, phase));

        public void Begin(SpleefMode owner)
        {
            mode = owner;
            toSun = -(Quaternion.Euler(SunAngles) * Vector3.forward);

            var lattice = LatticeTexture();
            owned.Add(lattice);
            var material = ArenaKit.Glow(SunColor, SunBrightness);
            material.name = "Greenhouse sun";
            material.SetTexture("_BaseMap", lattice);
            material.SetFloat("_Cull", 0f);
            owned.Add(material);

            patch = NewMesh("SunbeamPatch", material);
            FixedShafts(material);

            spot = new GameObject("SunbeamLight").AddComponent<Light>();
            spot.transform.SetParent(transform, false);
            spot.type = LightType.Spot;
            spot.color = new Color(1f, 0.92f, 0.68f);
            spot.range = 70f;
            spot.spotAngle = 75f;
            spot.innerSpotAngle = 55f;
            spot.intensity = 900f;
            spot.shadows = LightShadows.None;
            spot.transform.rotation = Quaternion.LookRotation(-toSun);
        }

        Mesh NewMesh(string name, Material material)
        {
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            owned.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = go.AddComponent<MeshRenderer>();
            look.sharedMaterial = material;
            look.shadowCastingMode = ShadowCastingMode.Off;
            look.receiveShadows = false;
            return mesh;
        }

        // A bright square, its edges soft, the shadow of the glazing bars across it (five panes a side, as the patch is
        // five cells a side).
        static Texture2D LatticeTexture()
        {
            const int Size = 128;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { name = "Greenhouse sun lattice", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float u = (x + 0.5f) / Size, v = (y + 0.5f) / Size;
                    float edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) / 0.07f);
                    float bars = Mathf.Min(Bars(u), Bars(v));
                    pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(255f * edge * Mathf.Lerp(0.45f, 1f, bars)));
                }
            texture.SetPixels32(pixels);
            texture.Apply(true);
            return texture;
        }

        static float Bars(float u)
        {
            float pane = (u - 0.035f) / 0.93f * 5f;
            float distance = Mathf.Abs(pane - Mathf.Round(pane));
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.03f, 0.075f, distance));
        }

        void Update()
        {
            if (!mode) return;
            Vector3 middle = mode.Middle;
            Vector2 sun = mode.SunbeamCentre();
            RebuildPatch(middle, sun);
            spot.transform.position = middle + new Vector3(sun.x, 0f, sun.y) + toSun * 34f;
            if (swaying.Count == 0) return;
            float now = Time.time;
            foreach (var (pivot, rest, degrees, rate, phase) in swaying)
            {
                if (!pivot) continue;
                float tilt = Mathf.Sin(now * rate * Mathf.PI * 2f + phase) * degrees;
                float roll = Mathf.Sin(now * rate * 1.37f * Mathf.PI * 2f + phase * 1.7f) * degrees * 0.6f;
                pivot.rotation = Quaternion.Euler(tilt, 0f, roll) * rest;
            }
        }

        void RebuildPatch(Vector3 middle, Vector2 sun)
        {
            vertices.Clear();
            uvs.Clear();
            colors.Clear();
            triangles.Clear();
            float half = mode.SunbeamHalf, reach = half + CookieFade, cell = mode.CellSpan, floorHalf = mode.HalfSpan;
            int side = mode.SideCells;
            float y = middle.y + CookieLift;
            int x0 = Mathf.Max(0, Mathf.FloorToInt((sun.x - reach + floorHalf) / cell));
            int x1 = Mathf.Min(side - 1, Mathf.FloorToInt((sun.x + reach + floorHalf) / cell));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((sun.y - reach + floorHalf) / cell));
            int z1 = Mathf.Min(side - 1, Mathf.FloorToInt((sun.y + reach + floorHalf) / cell));
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    if (!mode.GreenhouseCellThere(z * side + x)) continue;
                    // This cell's piece of the patch; the world position, as the renderer sits at the world's origin.
                    float ax = Mathf.Max(x * cell - floorHalf + 0.04f, sun.x - reach), bx = Mathf.Min((x + 1) * cell - floorHalf - 0.04f, sun.x + reach);
                    float az = Mathf.Max(z * cell - floorHalf + 0.04f, sun.y - reach), bz = Mathf.Min((z + 1) * cell - floorHalf - 0.04f, sun.y + reach);
                    if (bx <= ax || bz <= az) continue;
                    int at = vertices.Count;
                    AddFlat(middle, y, ax, az, sun, reach);
                    AddFlat(middle, y, ax, bz, sun, reach);
                    AddFlat(middle, y, bx, bz, sun, reach);
                    AddFlat(middle, y, bx, az, sun, reach);
                    triangles.Add(at);
                    triangles.Add(at + 1);
                    triangles.Add(at + 2);
                    triangles.Add(at);
                    triangles.Add(at + 2);
                    triangles.Add(at + 3);
                }
            Vector3 foot = middle + new Vector3(sun.x, CookieLift, sun.y);
            Shaft(foot, half * 0.92f, half * 0.92f, ShaftFoot, ShaftTop);
            patch.Clear(true);
            patch.SetVertices(vertices);
            patch.SetUVs(0, uvs);
            patch.SetColors(colors);
            patch.SetTriangles(triangles, 0, false);
            patch.bounds = new Bounds(middle, Vector3.one * 2000f);
        }

        void AddFlat(Vector3 middle, float y, float x, float z, Vector2 sun, float reach)
        {
            vertices.Add(new Vector3(middle.x + x, y, middle.z + z));
            uvs.Add(new Vector2((x - sun.x + reach) / (2f * reach), (z - sun.y + reach) / (2f * reach)));
            colors.Add(CookieTint);
        }

        // Four sheets from a rectangle on the floor up towards the sun, fading out as they climb.
        void Shaft(Vector3 foot, float halfX, float halfZ, Color32 bottom, Color32 top)
        {
            Vector3 rise = toSun * ShaftHeight;
            Vector3[] corner =
            {
                foot + new Vector3(-halfX, 0f, -halfZ), foot + new Vector3(halfX, 0f, -halfZ),
                foot + new Vector3(halfX, 0f, halfZ), foot + new Vector3(-halfX, 0f, halfZ),
            };
            for (int k = 0; k < 4; k++)
            {
                Vector3 a = corner[k], b = corner[(k + 1) % 4];
                int at = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(b + rise);
                vertices.Add(a + rise);
                for (int n = 0; n < 4; n++) uvs.Add(PaneUv);
                colors.Add(bottom);
                colors.Add(bottom);
                colors.Add(top);
                colors.Add(top);
                triangles.Add(at);
                triangles.Add(at + 1);
                triangles.Add(at + 2);
                triangles.Add(at);
                triangles.Add(at + 2);
                triangles.Add(at + 3);
            }
        }

        // The mood: a handful of thin shafts falling through the dome where they please. They never move and mean nothing.
        void FixedShafts(Material material)
        {
            var mesh = NewMesh("SunShafts", material);
            vertices.Clear();
            uvs.Clear();
            colors.Clear();
            triangles.Clear();
            Vector3 middle = mode.Middle;
            float half = mode.HalfSpan;
            var bottom = new Color32(255, 250, 225, 34);
            var top = new Color32(255, 250, 225, 0);
            for (int k = 0; k < 7; k++)
            {
                float a = k * 0.9f + 0.4f, r = half * (0.3f + 0.1f * k);
                Shaft(middle + new Vector3(Mathf.Cos(a) * r, 0.2f, Mathf.Sin(a) * r), 2.2f + k % 3, 5f - k % 3, bottom, top);
            }
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(middle, Vector3.one * 2000f);
        }

        void OnDestroy()
        {
            foreach (var thing in owned)
                if (thing) Destroy(thing);
            owned.Clear();
        }
    }
}
