using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// Kapadokya's life (Map_Cops_Capp), looks only and nothing networked (timed on the server clock, so every machine sees
    /// much the same): hot-air balloons drifting and bobbing in the sunrise, turning slowly, their burners firing in bursts;
    /// the tethered balloon on the launch field swaying on its ropes; pigeons wheeling; the police post's beacon turning;
    /// the church's candles flickering; smoke from the cave houses' vents.
    /// </summary>
    public class CopsCappAmbience : MonoBehaviour
    {
        [SerializeField] Transform[] balloons = System.Array.Empty<Transform>();
        [SerializeField] Transform[] flames = System.Array.Empty<Transform>();
        [SerializeField] Transform tether, tetherFlame, beacon;
        [SerializeField] Light beaconLight;
        [SerializeField] Transform[] pigeons = System.Array.Empty<Transform>();
        [SerializeField] Light[] candles = System.Array.Empty<Light>();
        [SerializeField] Transform[] vents = System.Array.Empty<Transform>();

        Vector3[] balloonBase, flameScale;
        Quaternion[] balloonTurn;
        Vector3 tetherFlameScale;
        Quaternion[] pigeonBase;
        Vector3[] pigeonPlace;
        Quaternion tetherBase, beaconBase;
        float[] candleBase;
        float beaconBright;

        public void Configure(Transform[] balloons, Transform[] flames, Transform tether, Transform tetherFlame, Transform beacon, Light beaconLight,
            Transform[] pigeons, Light[] candles, Transform[] vents)
        {
            this.balloons = balloons;
            this.flames = flames;
            this.tether = tether;
            this.tetherFlame = tetherFlame;
            this.beacon = beacon;
            this.beaconLight = beaconLight;
            this.pigeons = pigeons;
            this.candles = candles;
            this.vents = vents;
        }

        void Awake()
        {
            balloonBase = new Vector3[balloons.Length];
            balloonTurn = new Quaternion[balloons.Length];
            for (int i = 0; i < balloons.Length; i++)
            {
                if (!balloons[i]) continue;
                balloonBase[i] = balloons[i].position;
                balloonTurn[i] = balloons[i].rotation;
            }
            flameScale = new Vector3[flames.Length];
            for (int i = 0; i < flames.Length; i++)
                if (flames[i]) flameScale[i] = flames[i].localScale;
            if (tetherFlame) tetherFlameScale = tetherFlame.localScale;
            pigeonBase = new Quaternion[pigeons.Length];
            pigeonPlace = new Vector3[pigeons.Length];
            for (int i = 0; i < pigeons.Length; i++)
            {
                if (!pigeons[i]) continue;
                pigeonBase[i] = pigeons[i].rotation;
                pigeonPlace[i] = pigeons[i].position;
            }
            if (tether) tetherBase = tether.rotation;
            if (beacon) beaconBase = beacon.rotation;
            if (beaconLight) beaconBright = beaconLight.intensity;
            candleBase = new float[candles.Length];
            for (int i = 0; i < candles.Length; i++)
                if (candles[i]) candleBase[i] = candles[i].intensity;
        }

        void Start()
        {
            foreach (var vent in vents)
                if (vent) Smoke(vent);
        }

        void Update()
        {
            float t = PortClock.Now;
            for (int i = 0; i < balloons.Length; i++)
            {
                var b = balloons[i];
                if (!b) continue;
                // Each its own slow circle on the morning air, a gentle rise and fall, a slow turn.
                float speed = 0.012f + 0.003f * (i % 5);
                float a = t * speed + i * 2.4f;
                float reach = 16f + 3f * (i % 4);
                Vector3 drift = new(Mathf.Sin(a) * reach, Mathf.Sin(t * 0.07f + i * 1.7f) * 3.5f, Mathf.Cos(a * 0.8f + i) * reach);
                b.SetPositionAndRotation(balloonBase[i] + drift, Quaternion.AngleAxis(t * (1.5f + i % 3) + i * 40f, Vector3.up) * balloonTurn[i]);
                if (i < flames.Length) Burner(flames[i], flameScale[i], t, i);
            }
            if (tether)
            {
                // Pulling at its ropes from the basket's foot.
                tether.rotation = Quaternion.Euler(Mathf.Sin(t * 0.43f) * 1.1f, 0f, Mathf.Sin(t * 0.31f + 1f) * 1.3f) * tetherBase;
                Burner(tetherFlame, tetherFlameScale, t, 37);
            }
            for (int i = 0; i < pigeons.Length; i++)
            {
                if (!pigeons[i]) continue;
                pigeons[i].SetPositionAndRotation(pigeonPlace[i] + Vector3.up * (Mathf.Sin(t * 0.35f + i) * 2f),
                    Quaternion.AngleAxis(t * (i % 2 == 0 ? 26f : -22f), Vector3.up) * pigeonBase[i]);
            }
            if (beacon) beacon.rotation = Quaternion.AngleAxis(t * 200f % 360f, Vector3.up) * beaconBase;
            if (beaconLight) beaconLight.intensity = beaconBright * (Mathf.PingPong(t * 2.2f, 1f) > 0.5f ? 1f : 0.15f);
            for (int i = 0; i < candles.Length; i++)
            {
                if (!candles[i]) continue;
                candles[i].intensity = candleBase[i] * (0.86f + 0.14f * Mathf.PerlinNoise(t * 3f, i * 7.3f));
            }
        }

        // A short roar now and then: the flame leaps, then a pilot flame between.
        static void Burner(Transform flame, Vector3 full, float t, int i)
        {
            if (!flame) return;
            float period = 9f + (i % 5) * 1.7f;
            float phase = Mathf.Repeat(t + i * 3.1f, period);
            bool on = phase < 2.2f;
            float size = on ? 1f + 0.25f * Mathf.PerlinNoise(t * 9f, i) : 0.22f;
            flame.localScale = Vector3.Scale(full, new Vector3(on ? 1f : 0.5f, size, on ? 1f : 0.5f));
        }

        // A thin wood-smoke thread from a cave house's vent.
        static void Smoke(Transform at)
        {
            if (!FxLibrary.Instance) return;
            var go = new GameObject("Smoke");
            go.transform.SetParent(at, false);
            go.transform.localPosition = Vector3.zero;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (!FxLibrary.Dress(ps, FxKind.Smoke, 1f))
            {
                Destroy(go);
                return;
            }
            var main = ps.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.8f, 0.76f, 0.4f), new Color(0.95f, 0.88f, 0.82f, 0.3f));
            main.gravityModifier = -0.01f;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.25f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var emission = ps.emission;
            emission.rateOverTime = 4f;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
            velocity.y = new ParticleSystem.MinMaxCurve(0f, 0.2f);
            velocity.z = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 3f));
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            ps.Play();
        }
    }
}
