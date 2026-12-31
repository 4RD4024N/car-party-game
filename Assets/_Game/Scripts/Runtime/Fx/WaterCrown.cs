using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Fx
{
    /// <summary>The wall of water round something falling in (CarParty/Fx Water Crown), a few kept and used in turn; <see cref="FxBursts.Water"/> puts the drops to it</summary>
    public sealed class WaterCrown : MonoBehaviour
    {
        const int Kept = 10, Round = 128, Rows = 14;
        // share of the thrower's speed it goes on with, and the seconds that speed takes to die
        const float Carried = 0.65f, Slowing = 0.45f;
        static readonly int AgeId = Shader.PropertyToID("_Age"), SeedId = Shader.PropertyToID("_Seed"), SizeId = Shader.PropertyToID("_Size"), LeanId = Shader.PropertyToID("_Lean");

        sealed class One
        {
            public MeshRenderer shown;
            public Material look;
            public float from, life;
            public Vector3 home, way, reach;
        }

        static WaterCrown instance;
        One[] all;
        int next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => instance = null;

        /// <summary>A crown at a point of the surface: radius and height in metres, carried along by a part of the way it came</summary>
        public static bool Throw(Vector3 point, float radius, float height, Vector3 velocity)
        {
            if (!Application.isPlaying) return false;
            if (!instance)
            {
                var shader = Shader.Find("CarParty/Fx Water Crown");
                if (!shader || !shader.isSupported) return false;
                var go = new GameObject("[Fx] WaterCrowns");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<WaterCrown>();
                instance.Make(shader);
            }
            instance.Raise(point, radius, height, velocity);
            return true;
        }

        void Make(Shader shader)
        {
            var mesh = Ring();
            all = new One[Kept];
            for (int i = 0; i < Kept; i++)
            {
                var go = new GameObject("Crown");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var shown = go.AddComponent<MeshRenderer>();
                var look = new Material(shader) { name = "WaterCrown", hideFlags = HideFlags.DontSave };
                shown.sharedMaterial = look;
                shown.shadowCastingMode = ShadowCastingMode.Off;
                shown.receiveShadows = false;
                shown.enabled = false;
                all[i] = new One { shown = shown, look = look };
            }
        }

        // not "Start": Unity takes that name for its own and logs an error over the parameters
        void Raise(Vector3 point, float radius, float height, Vector3 velocity)
        {
            var one = all[next];
            next = (next + 1) % Kept;
            one.from = Time.time;
            // as long as water thrown this high takes to come down
            one.life = Mathf.Clamp(2f * Mathf.Sqrt(2f * height / 9.81f) * 0.8f, 0.55f, 1.7f);
            one.shown.transform.position = one.home = point;
            one.way = new Vector3(velocity.x, 0f, velocity.z) * Carried;
            one.reach = new Vector3(0f, height, 0f);
            one.look.SetFloat(SeedId, Random.Range(0f, 40f));
            one.look.SetFloat(AgeId, 0f);
            one.look.SetVector(SizeId, new Vector4(radius, height));
            one.look.SetVector(LeanId, Vector3.ClampMagnitude(new Vector3(velocity.x, 0f, velocity.z) * 0.12f, radius));
            // the shader moves it: its box is what it can reach
            float reach = radius * 2.6f;
            one.shown.bounds = new Bounds(point + Vector3.up * height, new Vector3(reach * 2f, height * 3.4f, reach * 2f));
            one.shown.enabled = true;
        }

        void Update()
        {
            foreach (var one in all)
            {
                if (!one.shown.enabled) continue;
                float age = (Time.time - one.from) / one.life;
                if (age >= 1f) one.shown.enabled = false;
                else
                {
                    one.look.SetFloat(AgeId, age);
                    if (one.way == Vector3.zero) continue;
                    // goes on with the car that threw it, slowing as the water takes it
                    var at = one.home + one.way * (Slowing * (1f - Mathf.Exp((one.from - Time.time) / Slowing)));
                    one.shown.transform.position = at;
                    one.shown.bounds = new Bounds(at + one.reach, one.shown.bounds.size);
                }
            }
        }

        static Mesh Ring()
        {
            var at = new Vector3[(Round + 1) * Rows];
            var uv = new Vector2[at.Length];
            var faces = new int[Round * (Rows - 1) * 6];
            int n = 0;
            for (int r = 0; r < Rows; r++)
                for (int k = 0; k <= Round; k++)
                {
                    int i = r * (Round + 1) + k;
                    uv[i] = new Vector2(k / (float)Round, r / (Rows - 1f));
                    at[i] = new Vector3(Mathf.Cos(uv[i].x * Mathf.PI * 2f), uv[i].y, Mathf.Sin(uv[i].x * Mathf.PI * 2f));
                    if (r == Rows - 1 || k == Round) continue;
                    foreach (int v in new[] { i, i + Round + 1, i + 1, i + 1, i + Round + 1, i + Round + 2 }) faces[n++] = v;
                }
            var mesh = new Mesh { name = "WaterCrown", hideFlags = HideFlags.DontSave, vertices = at, uv = uv };
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        void OnDestroy()
        {
            if (all == null) return;
            foreach (var one in all) if (one.look) Destroy(one.look);
        }
    }
}
