using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Surfaces;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Fx
{
    /// <summary>Soft ground gives under the tyres: grass, sand, snow and earth are pressed into ruts that stay a while. The cars' wheels are drawn into one
    /// map of the ground round the camera, which wraps round as it moves; GroundPress.hlsl draws it on whatever ground shader is there.
    /// How far a ground gives is its <see cref="DriveSurface.sink"/>.</summary>
    public sealed class GroundPress : MonoBehaviour
    {
        /// <summary>Ruts are two thirds gone after this long (s).</summary>
        const float Lasts = 75f;
        const float FadeEvery = 0.5f;
        const float Step = 0.14f;       // m a tyre goes between two pieces of its rut
        const float Jump = 3.5f;        // m: further than this it was put there
        const float Seen = 62f;
        const int MostPieces = 1024;

        static readonly int MapId = Shader.PropertyToID("_GroundPressMap"), AreaId = Shader.PropertyToID("_GroundPressArea"), LookId = Shader.PropertyToID("_GroundPressLook"),
            KeepAreaId = Shader.PropertyToID("_KeepArea"), KeepId = Shader.PropertyToID("_Keep"), LugsId = Shader.PropertyToID("_Lugs");

        sealed class Roll
        {
            public Vector3 last, side;
            public float along;
            public int seen;
        }

        static GroundPress instance;
        readonly Dictionary<object, Roll> rolls = new();
        readonly List<object> gone = new();
        readonly List<Vector3> at = new();
        readonly List<Vector2> uv = new();
        readonly List<Vector4> press = new();
        readonly List<int> triangles = new();
        RenderTexture map;
        Material draw;
        Mesh mesh;
        CommandBuffer commands;
        Vector2 middle;
        float side, fadedAt;
        int looked;
        string key;

        /// <summary>Ruts are drawn: the coloured tracks of rolling tyres are not needed on ground that gives.</summary>
        public static bool On => instance && instance.map;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (instance || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var go = new GameObject("GroundPress");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GroundPress>();
        }

        /// <summary>The map's side in texels and metres for the setting's steps (0 is off).</summary>
        public static (int texels, float metres) Size(int step) => step <= 0 ? (0, 0f) : step == 1 ? (1024, 56f) : (2048, 76f);

        void OnDisable() => Drop();

        void OnDestroy()
        {
            if (draw) Destroy(draw);
            if (mesh) Destroy(mesh);
            commands?.Release();
            if (instance == this) instance = null;
        }

        void Drop()
        {
            Shader.SetGlobalVector(LookId, Vector4.zero);
            rolls.Clear();
            if (!map) return;
            map.Release();
            Destroy(map);
            map = null;
        }

        void LateUpdate()
        {
            var (texels, metres) = Size((int)GraphicsOptions.GroundRuts.Value);
            var view = Camera.main;
            if (texels == 0 || !view)
            {
                if (map) Drop();
                return;
            }
            if (!map || map.width != texels)
            {
                Drop();
                if (!Make(texels)) return;
                side = metres;
                key = null;
            }

            // a little ahead of the camera: what is behind it is not seen
            var ahead = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up);
            var wanted = new Vector2(view.transform.position.x, view.transform.position.z) + new Vector2(ahead.x, ahead.z) * (side * 0.22f);
            bool other = PartyAtmosphere.MapKey != key;
            commands.Clear();
            commands.SetRenderTarget(map);
            if (other)
            {
                key = PartyAtmosphere.MapKey;
                middle = wanted;
                rolls.Clear();
                commands.ClearRenderTarget(false, true, Color.clear);
                fadedAt = Time.time;
            }
            bool moved = (wanted - middle).sqrMagnitude > 9f;
            if (moved || Time.time - fadedAt > FadeEvery)
            {
                var to = moved ? wanted : middle;
                commands.SetGlobalVector(KeepAreaId, new Vector4(to.x, to.y, middle.x, middle.y) / side);
                commands.SetGlobalFloat(KeepId, Mathf.Exp(-(Time.time - fadedAt) / Lasts));
                commands.DrawProcedural(Matrix4x4.identity, draw, 0, MeshTopology.Triangles, 3);
                fadedAt = Time.time;
                middle = to;
            }

            Gather();
            if (triangles.Count > 0)
            {
                mesh.Clear();
                mesh.SetVertices(at);
                mesh.SetUVs(0, uv);
                mesh.SetUVs(1, press);
                mesh.SetTriangles(triangles, 0, false);
                commands.SetGlobalFloat(LugsId, texels >= 2048 ? 1f : 0.35f);
                commands.DrawMesh(mesh, Matrix4x4.identity, draw, 0, 1);
            }
            if (other || moved || triangles.Count > 0 || fadedAt == Time.time) Graphics.ExecuteCommandBuffer(commands);

            Shader.SetGlobalTexture(MapId, map);
            Shader.SetGlobalVector(AreaId, new Vector4(middle.x, middle.y, side * 0.5f, 1f / side));
            Shader.SetGlobalVector(LookId, new Vector4(1.5f, side / texels, Seen, texels >= 2048 ? 7f : 4f));
        }

        bool Make(int texels)
        {
            if (!draw)
            {
                var shader = Resources.Load<Shader>("Shaders/GroundPressStamp");
                if (!shader || !shader.isSupported || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf))
                {
                    enabled = false;
                    return false;
                }
                draw = new Material(shader) { hideFlags = HideFlags.DontSave };
                mesh = new Mesh { name = "GroundPress", hideFlags = HideFlags.DontSave, bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f) };
                mesh.MarkDynamic();
                commands = new CommandBuffer { name = "GroundPress" };
            }
            map = new RenderTexture(texels, texels, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = "GroundPress", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, useMipMap = false, hideFlags = HideFlags.DontSave,
            };
            return map.Create();
        }

        void Gather()
        {
            at.Clear();
            uv.Clear();
            press.Clear();
            triangles.Clear();
            looked++;
            foreach (var car in CarController.All)
            {
                if (!car || !car.IsInWorld) continue;
                var from = car.transform.position;
                if (Mathf.Abs(from.x - middle.x) > side * 0.5f || Mathf.Abs(from.z - middle.y) > side * 0.5f) continue;
                foreach (var wheel in car.Wheels)
                {
                    if (!wheel.grounded || !wheel.surface || wheel.surface.sink <= 0f || !wheel.anchor) continue;
                    var foot = wheel.anchor.position - car.transform.up * (wheel.suspensionLength + car.WheelRadius);
                    float torn = Mathf.Clamp01(Mathf.InverseLerp(1f, 7f, wheel.slipSpeed) + (wheel.slide > 0.6f ? 0.3f : 0f));
                    float load = Mathf.Clamp(wheel.loadShare > 0.01f ? wheel.loadShare : 1f, 0.6f, 1.5f);
                    Press(wheel, foot, 0.13f, wheel.surface.sink * load * (1f + 0.5f * torn), torn, wheel.surface.sink > 0.03f ? 0.8f : 0.35f);
                }
            }
            foreach (var (who, ball) in others)
            {
                if (!ball.body) continue;
                var ground = ball.surface;
                if (ground && ground.sink > 0f) Press(who, ball.foot, ball.half, ground.sink * 0.7f, 0f, 0.5f);
            }
            gone.Clear();
            foreach (var pair in rolls)
                if (looked - pair.Value.seen > 2) gone.Add(pair.Key);
            foreach (var who in gone) rolls.Remove(who);
        }

        struct Other
        {
            public Transform body;
            public Vector3 foot;
            public float half;
            public DriveSurface surface;
        }

        static readonly Dictionary<object, Other> others = new();

        /// <summary>Something else that rolls on the ground (a ball), told every frame it touches it; <paramref name="surface"/> null: in the air.</summary>
        public static void Touch(Transform body, Vector3 foot, float half, DriveSurface surface)
        {
            if (!On) return;
            if (surface) others[body] = new Other { body = body, foot = foot, half = half, surface = surface };
            else others.Remove(body);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            instance = null;
            others.Clear();
        }

        // the piece of rut from where this tyre was to where it is
        void Press(object who, Vector3 foot, float half, float deep, float torn, float pushed)
        {
            if (!rolls.TryGetValue(who, out var roll))
            {
                rolls[who] = new Roll { last = foot, seen = looked };
                return;
            }
            bool broken = looked - roll.seen > 2;
            roll.seen = looked;
            var way = new Vector3(foot.x - roll.last.x, 0f, foot.z - roll.last.z);
            float far = way.magnitude;
            if (broken || far > Jump)
            {
                roll.last = foot;
                roll.side = Vector3.zero;
                return;
            }
            if (far < Step || at.Count + 16 > MostPieces * 4) return;
            way /= far;
            var across = new Vector3(way.z, 0f, -way.x);
            // the quad is as wide as the rut and what it pushes up at both sides
            float reach = half / 0.56f;
            if (roll.side == Vector3.zero || Vector3.Dot(roll.side, across) < 0.2f) roll.side = across;
            Vector2 a = Uv(roll.last - roll.side * reach), b = Uv(roll.last + roll.side * reach), c = Uv(foot + across * reach), d = Uv(foot - across * reach);
            float y0 = Mathf.Repeat(roll.last.y / 32f, 1f), y1 = Mathf.Repeat(foot.y / 32f, 1f);
            if (Mathf.Abs(y0 - y1) > 0.5f) y0 = y1;
            // the map wraps: a piece over its edge is drawn at both ends
            var low = Vector2.Min(Vector2.Min(a, b), Vector2.Min(c, d));
            var high = Vector2.Max(Vector2.Max(a, b), Vector2.Max(c, d));
            var home = new Vector2(Mathf.Floor(low.x), Mathf.Floor(low.y));
            int nx = high.x - home.x > 1f ? 2 : 1, ny = high.y - home.y > 1f ? 2 : 1;
            for (int y = 0; y < ny; y++)
                for (int x = 0; x < nx; x++)
                {
                    var by = home + new Vector2(x, y);
                    int first = at.Count;
                    at.Add(a - by);
                    at.Add(b - by);
                    at.Add(c - by);
                    at.Add(d - by);
                    uv.Add(new Vector2(-1f, roll.along));
                    uv.Add(new Vector2(1f, roll.along));
                    uv.Add(new Vector2(1f, roll.along + far));
                    uv.Add(new Vector2(-1f, roll.along + far));
                    press.Add(new Vector4(deep, y0, torn, pushed));
                    press.Add(new Vector4(deep, y0, torn, pushed));
                    press.Add(new Vector4(deep, y1, torn, pushed));
                    press.Add(new Vector4(deep, y1, torn, pushed));
                    triangles.Add(first);
                    triangles.Add(first + 1);
                    triangles.Add(first + 2);
                    triangles.Add(first);
                    triangles.Add(first + 2);
                    triangles.Add(first + 3);
                }
            roll.along = Mathf.Repeat(roll.along + far, 680f);
            roll.last = foot;
            roll.side = across;
        }

        Vector2 Uv(Vector3 p) => new(p.x / side, p.z / side);

#if UNITY_EDITOR
        /// <summary>Ruts for a still taken without playing: two wheels along <paramref name="path"/>, torn towards its end.</summary>
        public static void Preview(IList<Vector3> path, float deep, int step = 2)
        {
            if (!instance) instance = new GameObject("MapStill press").AddComponent<GroundPress>();
            var self = instance;
            self.Drop();
            var (texels, metres) = Size(step);
            if (!self.Make(texels)) return;
            self.side = metres;
            self.middle = new Vector2(path[path.Count / 2].x, path[path.Count / 2].z);
            self.at.Clear();
            self.uv.Clear();
            self.press.Clear();
            self.triangles.Clear();
            for (int i = 1; i < path.Count; i++)
            {
                var way = (path[Mathf.Min(i + 1, path.Count - 1)] - path[i - 1]).normalized;
                var across = new Vector3(way.z, 0f, -way.x);
                self.looked++;
                foreach (float off in new[] { -0.8f, 0.8f })
                    self.Press(off < 0f ? "left" : "right", path[i] + across * off, 0.13f, deep, Mathf.InverseLerp(0.5f, 1f, (float)i / path.Count), 0.8f);
            }
            self.mesh.Clear();
            self.mesh.SetVertices(self.at);
            self.mesh.SetUVs(0, self.uv);
            self.mesh.SetUVs(1, self.press);
            self.mesh.SetTriangles(self.triangles, 0, false);
            self.commands.Clear();
            self.commands.SetRenderTarget(self.map);
            self.commands.ClearRenderTarget(false, true, Color.clear);
            self.commands.SetGlobalFloat(LugsId, texels >= 2048 ? 1f : 0.35f);
            self.commands.DrawMesh(self.mesh, Matrix4x4.identity, self.draw, 0, 1);
            Graphics.ExecuteCommandBuffer(self.commands);
            Shader.SetGlobalTexture(MapId, self.map);
            Shader.SetGlobalVector(AreaId, new Vector4(self.middle.x, self.middle.y, metres * 0.5f, 1f / metres));
            Shader.SetGlobalVector(LookId, new Vector4(1.5f, metres / texels, Seen, texels >= 2048 ? 7f : 4f));
        }
#endif
    }
}
