using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>The glow on lit headlamps' glass when they face the camera, at dusk and night (Hidden/CarParty/Lamp Flare). Walls and
    /// cars in front hide it by depth; it fades as the lamp turns away, up close and in daylight</summary>
    sealed class LampFlares
    {
        const float NearFade = 3f;      // m: closer than this it fades (it would fill the screen)
        const float Base = 0.55f, Far = 1.6f, FarAt = 70f;   // glow size (m) near and at FarAt, so it still shows far off

        static readonly int StrengthId = Shader.PropertyToID("_Strength"), SizeId = Shader.PropertyToID("_Size");
        static Material material;
        static Mesh quad;
        static bool missing;

        readonly Transform car;
        readonly MeshRenderer[] glows;
        readonly float[] shown;
        readonly MaterialPropertyBlock block = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            material = null;
            quad = null;
            missing = false;
        }

        public static LampFlares Make(Transform car, Transform parent, Renderer[] lamps)
        {
            if (!Prepare() || lamps == null) return null;
            return new LampFlares(car, parent, lamps);
        }

        LampFlares(Transform car, Transform parent, Renderer[] lamps)
        {
            this.car = car;
            glows = new MeshRenderer[lamps.Length];
            shown = new float[lamps.Length];
            for (int i = 0; i < lamps.Length; i++)
            {
                if (!lamps[i]) continue;
                var go = new GameObject("LampFlare");
                go.transform.SetParent(parent, false);
                var filter = lamps[i].GetComponent<MeshFilter>();
                go.transform.position = filter && filter.sharedMesh
                    ? lamps[i].transform.TransformPoint(filter.sharedMesh.bounds.center)
                    : lamps[i].transform.position;
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = false;
                glows[i] = renderer;
            }
        }

        /// <summary>Per frame: lamp i lit or not, at <paramref name="level"/> of its full glow.</summary>
        public void Drive(int i, bool lit, float level)
        {
            if (i < 0 || i >= glows.Length || !glows[i]) return;
            var cam = Camera.main;
            float want = 0f;
            float distance = 0f;
            if (lit && cam)
            {
                Vector3 toCamera = cam.transform.position - glows[i].transform.position;
                distance = toCamera.magnitude;
                float facing = distance > 1e-3f ? Vector3.Dot(car.forward, toCamera / distance) : 0f;
                float near = Mathf.Clamp01((distance - 1f) / NearFade);
                want = Smooth(0.25f, 0.9f, facing) * near * Darkness() * level;
            }
            shown[i] = Mathf.MoveTowards(shown[i], want, Time.deltaTime * 6f);
            bool on = shown[i] > 0.01f;
            if (glows[i].enabled != on) glows[i].enabled = on;
            if (!on) return;
            block.SetFloat(StrengthId, shown[i] * 1.4f);
            block.SetFloat(SizeId, Mathf.Lerp(Base, Far, Mathf.Clamp01(distance / FarAt)));
            glows[i].SetPropertyBlock(block);
        }

        public void Destroy()
        {
            foreach (var glow in glows)
                if (glow) Object.Destroy(glow.gameObject);
        }

        // a glow is a night thing: none in daylight
        static float Darkness() => Fx.MapLook.Style switch
        {
            Fx.SkyStyle.Night => 1f,
            Fx.SkyStyle.Dusk => 0.6f,
            Fx.SkyStyle.Indoor or Fx.SkyStyle.Underwater => 0.5f,
            Fx.SkyStyle.GoldenHour => 0.25f,
            _ => 0f,
        };

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        static bool Prepare()
        {
            if (material) return true;
            if (missing) return false;
            var shader = Shader.Find("Hidden/CarParty/Lamp Flare");
            if (!shader)
            {
                missing = true;
                return false;
            }
            material = new Material(shader) { name = "LampFlare", hideFlags = HideFlags.DontSave };
            quad = new Mesh { name = "LampFlare", hideFlags = HideFlags.DontSave };
            quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
            quad.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            // the shader spreads it round its centre whatever way the car points: never culled for its own small box
            quad.bounds = new Bounds(Vector3.zero, Vector3.one * 8f);
            return true;
        }
    }
}
