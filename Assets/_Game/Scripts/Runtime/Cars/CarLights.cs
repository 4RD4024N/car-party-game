using CarParty.Audio;
using CarParty.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Cars
{
    /// <summary>Drives the model-authored lamp meshes; the painted lenses remain visible when unlit.</summary>
    [RequireComponent(typeof(CarController), typeof(CarVisuals))]
    public sealed class CarLights : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly Color White = new(0.88f, 0.94f, 1f);
        static readonly Color Red = new(1f, 0.055f, 0.025f);
        static readonly Color Amber = new(1f, 0.48f, 0.025f);

        CarController car;
        CarFx fx;
        AudioSource hornSource;
        MaterialPropertyBlock block;
        Transform rig;
        Renderer[] headlights, brakeLights, leftSignals, rightSignals;
        Light[] beams;
        CarInputState state;

        void Awake()
        {
            car = GetComponent<CarController>();
            fx = GetComponent<CarFx>();
            block = new MaterialPropertyBlock();
            hornSource = gameObject.AddComponent<AudioSource>();
            SoundBank.Configure3D(hornSource);
            hornSource.dopplerLevel = 0f;
        }

        void OnEnable()
        {
            if (!car) car = GetComponent<CarController>();
            if (!fx) fx = GetComponent<CarFx>();
            block ??= new MaterialPropertyBlock();
        }

        public void ApplyState(CarInputState value)
        {
            if (value.Horn && !state.Horn && hornSource && car && car.IsInWorld && car.InputEnabled)
                hornSource.PlayOneShot(SoundBank.Horn, 0.6f);
            state = value;
        }

        void LateUpdate()
        {
            var currentRig = transform.Find("LampRig");
            if (rig != currentRig || (rig && headlights == null)) Bind(currentRig);
            if (!rig) return;

            bool visible = car.IsInWorld;
            rig.gameObject.SetActive(visible);
            if (!visible) return;

            bool braking = state.Handbrake ||
                (state.Throttle < -0.05f && car.ForwardSpeed > 0.5f) ||
                (state.Throttle > 0.05f && car.ForwardSpeed < -0.5f);
            bool flash = Mathf.Repeat(Time.time * 1.7f, 1f) < 0.5f;
            bool left = flash && (state.Signal == CarTurnSignal.Left || state.Signal == CarTurnSignal.Hazards);
            bool right = flash && (state.Signal == CarTurnSignal.Right || state.Signal == CarTurnSignal.Hazards);
            Set(headlights, White, state.Headlights, 2.5f);
            Set(brakeLights, Red, braking || state.Headlights, braking ? 3f : 0.7f);
            Set(leftSignals, Amber, left, 2.6f);
            Set(rightSignals, Amber, right, 2.6f);
            if (beams != null)
                foreach (var beam in beams)
                    if (beam) beam.enabled = state.Headlights;
        }

        void Bind(Transform currentRig)
        {
            rig = currentRig;
            if (!rig) return;
            Renderer Find(string name)
            {
                foreach (var renderer in rig.GetComponentsInChildren<Renderer>(true))
                    if (renderer.name == name) return renderer;
                Debug.LogError($"[CarParty] Missing {name} on {rig.name}", rig);
                return null;
            }
            headlights = new[] { Find("Headlight_L"), Find("Headlight_R") };
            brakeLights = new[] { Find("Brake_L"), Find("Brake_R") };
            leftSignals = new[] { Find("TurnFront_L"), Find("TurnRear_L") };
            rightSignals = new[] { Find("TurnFront_R"), Find("TurnRear_R") };

            Material glow = fx ? fx.GlowMaterial : null;
            foreach (var renderer in rig.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterial = glow;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = false;
            }
            foreach (Transform child in rig)
                if (child.name == "HeadlightBeam") Destroy(child.gameObject);
            beams = new Light[2];
            for (int i = 0; i < beams.Length; i++)
            {
                if (!headlights[i]) continue;
                var holder = new GameObject("HeadlightBeam");
                holder.transform.SetParent(rig);
                var mesh = headlights[i].GetComponent<MeshFilter>().sharedMesh;
                holder.transform.position = headlights[i].transform.TransformPoint(mesh.bounds.center)
                    + transform.forward * 0.04f;
                holder.transform.rotation = transform.rotation;
                var beam = holder.AddComponent<Light>();
                beam.type = LightType.Spot;
                beam.color = White;
                beam.intensity = 2.2f;
                beam.range = 24f;
                beam.spotAngle = 48f;
                beam.shadows = LightShadows.None;
                beam.enabled = false;
                beams[i] = beam;
            }
        }

        void Set(Renderer[] renderers, Color color, bool enabled, float intensity)
        {
            if (renderers == null) return;
            block ??= new MaterialPropertyBlock();
            // FxGlow normally samples a radial particle sprite. Lamp meshes have no UVs, so
            // that sprite samples its transparent corner unless a solid map is supplied.
            block.SetTexture(BaseMapId, Texture2D.whiteTexture);
            block.SetColor(BaseColorId, color * intensity);
            foreach (var renderer in renderers)
            {
                if (!renderer) continue;
                renderer.enabled = enabled;
                if (enabled) renderer.SetPropertyBlock(block);
            }
        }

        void OnDisable()
        {
            if (hornSource) hornSource.Stop();
        }
    }
}
