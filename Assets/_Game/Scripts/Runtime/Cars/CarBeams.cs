using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CarParty.Cars
{
    /// <summary>
    /// The light a car's lamps throw: dipped headlights on the road (<see cref="HeadlightCookie"/>),
    /// their shafts in the night air, the red wash behind it and the glow on its tail lamps. Looks only.
    /// </summary>
    public sealed class CarBeams
    {
        /// <summary>What the lamps do this frame; the lamp points are in the car's space: front left, front right, rear left, rear right.</summary>
        public struct Frame
        {
            public Vector3[] lamps;
            public bool frontLeft, frontRight, rearLeft, rearRight;
            public float head, tail, brake;     // 0..1
            public float darkness;
            public CarLightGrant grant;
            public CarLights.BeamStyle style;
            public float flicker;
        }

        static readonly Color Red = new(1f, 0.045f, 0.02f);
        // the light starts this far over the lamps: from the lamp's own height a flat road would take next to none of it
        const float Lift = 0.55f, Lowest = 1f;
        // brightest a wall right ahead gets, so it is not burnt out
        const float WallLight = 5f;
        const float TailLight = 1.8f, BrakeLight = 8.5f, RearRange = 8f;
        const float Ease = 5f;
        static readonly int StrengthId = Shader.PropertyToID("_Strength");
        static Material shaftMaterial;
        static Mesh shaftMesh;
        static bool missing;

        readonly Transform car, root;
        readonly Light[] heads = new Light[2];
        /// <summary>Headlamps lighting the road now.</summary>
        public int HeadsLit => (heads[0].enabled ? 1 : 0) + (heads[1].enabled ? 1 : 0);
        readonly MeshRenderer[] shafts = new MeshRenderer[2];
        readonly Light rear;
        readonly LampFlares glare, tails;
        readonly MaterialPropertyBlock block = new();
        float lit, wall = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            shaftMaterial = null;
            shaftMesh = null;
            missing = false;
        }

        public CarBeams(Transform car)
        {
            this.car = car;
            root = new GameObject("LampLight").transform;
            root.SetParent(car, false);
            for (int i = 0; i < 2; i++)
            {
                heads[i] = Spot("Headlight", UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium);
                heads[i].color = CarLights.White;
                shafts[i] = Shaft();
            }
            rear = Spot("TailLight", UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow);
            rear.color = Red;
            rear.range = RearRange;
            rear.spotAngle = 165f;
            rear.innerSpotAngle = 20f;
            glare = LampFlares.Make(car, root, 2, new Color(1f, 0.95f, 0.86f), 1f);
            tails = LampFlares.Make(car, root, 2, new Color(1f, 0.07f, 0.03f), -1f);
        }

        Light Spot(string name, int tier)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(root, false);
            var light = holder.AddComponent<Light>();
            light.type = LightType.Spot;
            light.shadows = LightShadows.None;
            light.shadowNearPlane = 0.3f;
            light.enabled = false;
            var data = holder.AddComponent<UniversalAdditionalLightData>();
            if (Application.isPlaying) data.additionalLightsShadowResolutionTier = tier; // URP takes it only then
            return light;
        }

        public void Destroy()
        {
            if (!root) return;
            if (Application.isPlaying) Object.Destroy(root.gameObject);
            else Object.DestroyImmediate(root.gameObject);
        }

        public void Hide()
        {
            lit = 0f;
            if (!root) return;
            foreach (var light in heads) light.enabled = false;
            foreach (var shaft in shafts) if (shaft) shaft.enabled = false;
            rear.enabled = false;
            glare?.Off();
            tails?.Off();
        }

        public void Drive(in Frame f, float dt)
        {
            lit = Mathf.MoveTowards(lit, f.grant.lit ? 1f : 0f, dt * Ease);
            Head(f, dt);
            Rear(f);
        }

        void Head(in Frame f, float dt)
        {
            bool any = f.frontLeft || f.frontRight;
            float level = any ? f.head * f.flicker * lit : 0f;
            if (level <= 0.005f) foreach (var light in heads) light.enabled = false;
            else
            {
                var style = f.style;
                bool dipped = !style.torch;
                bool pair = f.grant.pair && f.frontLeft && f.frontRight;
                var middle = !f.frontLeft ? f.lamps[1] : !f.frontRight ? f.lamps[0] : (f.lamps[0] + f.lamps[1]) * 0.5f;
                float each = pair ? 1f : f.frontLeft && f.frontRight ? 1.9f : 1f;
                float want = 1f;
                if (dipped && !Open(car.TransformPoint(middle), out float distance))
                    want = Mathf.Min(1f, WallLight * distance * distance / Mathf.Max(1f, style.intensity));
                wall = Mathf.Lerp(wall, want, 1f - Mathf.Exp(-10f * dt));
                for (int i = 0; i < 2; i++)
                {
                    var light = heads[i];
                    light.enabled = pair || i == 0;
                    if (!light.enabled) continue;
                    var at = pair ? f.lamps[i] : middle;
                    if (dipped) at.y = Mathf.Max(at.y + Lift, Lowest); // a low nose would burn the road right before it
                    light.transform.localPosition = at + Vector3.forward * 0.05f;
                    light.transform.localRotation = Quaternion.Euler(style.pitch, 0f, 0f);
                    light.range = style.range;
                    light.spotAngle = dipped ? HeadlightCookie.Spread : style.spread;
                    light.innerSpotAngle = dipped ? HeadlightCookie.Full : Mathf.Min(style.innerSpread, style.spread);
                    light.cookie = dipped ? HeadlightCookie.Dipped : CarLights.TorchCookie;
                    light.intensity = style.intensity * each * 0.5f * level * (dipped ? wall * CarLightBudget.Throw(f.darkness) : 2f);
                    // by day the sun drowns them: no shadow is worth drawing
                    bool cast = style.shadows && f.grant.shadows && f.darkness > 0.3f && (i == 0 || f.grant.bothCast);
                    var shadows = cast ? LightShadows.Soft : LightShadows.None;
                    if (light.shadows != shadows) light.shadows = shadows;
                }
            }

            float shine = f.head * f.flicker;
            glare?.Drive(0, f.lamps[0], f.frontLeft && shine > 0.005f, shine);
            glare?.Drive(1, f.lamps[1], f.frontRight && shine > 0.005f, shine);

            float air = f.style.torch ? 0f : f.head * f.flicker * Mathf.InverseLerp(0.4f, 1f, f.darkness);
            for (int i = 0; i < 2; i++)
            {
                if (!shafts[i]) continue;
                bool on = air > 0.01f && (i == 0 ? f.frontLeft : f.frontRight);
                shafts[i].enabled = on;
                if (!on) continue;
                shafts[i].transform.localPosition = f.lamps[i] + Vector3.forward * 0.05f;
                shafts[i].GetPropertyBlock(block);
                block.SetFloat(StrengthId, air);
                shafts[i].SetPropertyBlock(block);
            }
        }

        // straight ahead of the bumper, past the car's own body
        bool Open(Vector3 from, out float distance)
        {
            distance = 0f;
            if (!Application.isPlaying) return true;
            if (!Physics.Raycast(from + car.forward * 0.4f, car.forward, out var hit, 18f, ~0, QueryTriggerInteraction.Ignore)) return true;
            // the road itself, climbing ahead, is no wall
            if (hit.normal.y > 0.6f || hit.collider.transform.IsChildOf(car)) return true;
            distance = hit.distance + 0.4f;
            return false;
        }

        void Rear(in Frame f)
        {
            bool any = f.rearLeft || f.rearRight;
            float level = any ? Mathf.Lerp(TailLight * f.tail, BrakeLight, f.brake) * lit * Mathf.Max(0.06f, CarLightBudget.Throw(f.darkness)) : 0f;
            rear.enabled = level > 0.01f;
            if (rear.enabled)
            {
                var middle = !f.rearLeft ? f.lamps[3] : !f.rearRight ? f.lamps[2] : (f.lamps[2] + f.lamps[3]) * 0.5f;
                rear.transform.localPosition = middle + new Vector3(0f, 0.3f, -0.4f);
                rear.transform.localRotation = Quaternion.Euler(22f, 180f, 0f);
                rear.intensity = level * (f.rearLeft && f.rearRight ? 1f : 0.55f);
            }
            float glow = Mathf.Lerp(f.tail * 0.3f, 1f, f.brake);
            tails?.Drive(0, f.lamps[2], f.rearLeft && glow > 0.01f, glow);
            tails?.Drive(1, f.lamps[3], f.rearRight && glow > 0.01f, glow);
        }

        MeshRenderer Shaft()
        {
            if (!shaftMaterial && !missing)
            {
                var shader = Shader.Find("Hidden/CarParty/Beam Shaft");
                missing = !shader;
                if (shader) shaftMaterial = new Material(shader) { name = "BeamShaft", hideFlags = HideFlags.DontSave };
            }
            if (!shaftMaterial) return null;
            if (!shaftMesh) shaftMesh = ShaftMesh();
            var go = new GameObject("Shaft");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = shaftMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = shaftMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.enabled = false;
            return renderer;
        }

        // a flat fan of a cone, level on top as the cut-off is; uv.y: share of the way out
        static Mesh ShaftMesh()
        {
            const int sides = 20, rings = 6;
            const float length = 11f;
            var vertices = new Vector3[(sides + 1) * (rings + 1)];
            var uv = new Vector2[vertices.Length];
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s <= sides; s++)
                {
                    float t = r / (float)rings, a = s / (float)sides * Mathf.PI * 2f;
                    float wide = Mathf.Lerp(0.1f, 2.1f, t), tall = Mathf.Lerp(0.07f, 0.42f, t);
                    int i = r * (sides + 1) + s;
                    vertices[i] = new Vector3(Mathf.Cos(a) * wide, Mathf.Sin(a) * tall - tall + 0.07f, t * length);
                    uv[i] = new Vector2(s / (float)sides, t);
                }
            var triangles = new int[sides * rings * 6];
            for (int r = 0, k = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = r * (sides + 1) + s, b = a + sides + 1;
                    triangles[k++] = a; triangles[k++] = a + 1; triangles[k++] = b;
                    triangles[k++] = a + 1; triangles[k++] = b + 1; triangles[k++] = b;
                }
            var mesh = new Mesh { name = "BeamShaft", hideFlags = HideFlags.DontSave, vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
