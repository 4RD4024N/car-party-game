using CarParty.Cars;
using UnityEngine;

namespace CarParty.Cameras
{
    /// <summary>
    /// The slipstream, seen: while the followed car is in another's tow (<see cref="CarController.Draft"/>), faint
    /// streaks of air come out of the road ahead and rush past the camera - starting near the middle of the view and
    /// sweeping out to its edges as they come close, the deeper in the tow the more of them. Particles on the camera
    /// in its own space, stretched along their flight; nothing on the screen otherwise. Added by the
    /// <see cref="ChaseCamera"/>.
    /// </summary>
    [RequireComponent(typeof(ChaseCamera))]
    public class SlipstreamStreaks : MonoBehaviour
    {
        const float StartDistance = 30f;           // m ahead of the camera they come from
        const float InnerRadius = 3.5f, OuterRadius = 13f; // m off the view's middle there: a ring, the middle kept clear
        const float MinSpeed = 38f, MaxSpeed = 55f; // m/s toward the camera
        const float MaxRate = 70f;                  // streaks a second, deep in the tow
        const float MaxAlpha = 0.22f;

        ChaseCamera chase;
        Transform followed;
        CarController car;
        ParticleSystem streaks;
        float owed;

        void Awake()
        {
            chase = GetComponent<ChaseCamera>();
            streaks = Build(transform);
        }

        void LateUpdate()
        {
            if (chase.Target != followed)
            {
                followed = chase.Target;
                car = followed ? followed.GetComponent<CarController>() : null;
            }
            float draft = car && car.IsInWorld ? car.Draft : 0f;
            // Fade in from a light tow, full well inside it.
            float strength = Mathf.InverseLerp(0.15f, 0.8f, draft);
            if (strength <= 0f)
            {
                owed = 0f;
                return;
            }
            owed += MaxRate * strength * Time.deltaTime;
            var emit = new ParticleSystem.EmitParams();
            while (owed >= 1f)
            {
                owed -= 1f;
                float angle = Random.value * Mathf.PI * 2f;
                // Even over the ring's area, not bunched at its inside.
                float radius = Mathf.Sqrt(Mathf.Lerp(InnerRadius * InnerRadius, OuterRadius * OuterRadius, Random.value));
                // A little lower than the middle: the road's air, not the sky's.
                emit.position = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * 0.7f - 1f, StartDistance);
                float speed = Random.Range(MinSpeed, MaxSpeed);
                emit.velocity = new Vector3(0f, 0f, -speed);
                emit.startLifetime = StartDistance / speed;
                emit.startSize = Random.Range(0.05f, 0.11f);
                emit.startColor = new Color(1f, 1f, 1f, MaxAlpha * Random.Range(0.5f, 1f) * (0.4f + 0.6f * strength));
                streaks.Emit(emit, 1);
            }
        }

        static ParticleSystem Build(Transform camera)
        {
            var go = new GameObject("SlipstreamStreaks");
            go.transform.SetParent(camera, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local; // they fly with the camera, toward it
            main.playOnAwake = false;
            main.maxParticles = 300;
            main.startSpeed = 0f;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            // Faint as they appear, clearest halfway, gone before they reach the lens.
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.09f; // long lines at their speed
            renderer.lengthScale = 2f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = StreakMaterial();
            system.Play();
            return system;
        }

        // A soft white dot on the particles' see-through shader (the one the smoke uses): stretched along its flight
        // it is a line with soft sides and soft ends, whichever way the stretch takes the texture.
        internal static Material StreakMaterial()
        {
            var material = Modes.ArenaKit.Fade(Color.white);
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Streak" };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float edge = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, edge * edge));
            }
            texture.Apply();
            material.SetTexture("_BaseMap", texture);
            return material;
        }
    }
}
