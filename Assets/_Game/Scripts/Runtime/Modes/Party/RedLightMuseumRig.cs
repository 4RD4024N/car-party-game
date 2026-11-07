using System.Collections.Generic;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Gece Müzesi's moving things, on every machine from the host's light: the night guards (their back to the cars and
    /// the flashlight down on green, turning on amber, the beam sweeping the room on red) and the planets turning on their
    /// wires. Only looks: being caught is judged by the mode as on every map. The materials and meshes made for the
    /// museum go with it.
    /// </summary>
    public sealed class RedLightMuseumRig : MonoBehaviour
    {
        const float SweepDegrees = 42f, SweepSpeed = 1.5f, BeamPitch = 13f, DownPitch = 58f, AwayYaw = 165f, TurnSpeed = 240f;
        const float LampIntensity = 900f;

        sealed class Guard
        {
            public Transform Head, Arm;
            public Light Lamp;
            public Renderer Cone;
            public float Offset;
        }

        readonly List<Guard> guards = new();
        readonly List<(Transform part, float speed)> spinners = new();
        readonly List<(Light light, float level)> flickers = new();
        readonly List<Object> owned = new();
        Material beam;
        float level;

        /// <summary>A material or mesh the museum made: destroyed with it.</summary>
        public T Own<T>(T thing) where T : Object
        {
            owned.Add(thing);
            return thing;
        }

        /// <summary>The material of every guard's beam.</summary>
        public void UseBeam(Material material) => beam = material;

        public void AddGuard(Transform head, Transform arm, Light lamp, Renderer cone) =>
            guards.Add(new Guard { Head = head, Arm = arm, Lamp = lamp, Cone = cone, Offset = guards.Count * 1.7f });

        public void AddSpinner(Transform part, float degreesPerSecond) => spinners.Add((part, degreesPerSecond));

        public void AddFlicker(Light light) => flickers.Add((light, light.intensity));

        void Update()
        {
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool playing = net && gm && gm.IsSpawned && gm.Mode is RedLightMode && gm.State == GameState.Playing;
            int phase = playing ? net.Phase : RedLightMode.Idle;
            bool red = phase == RedLightMode.Red, amber = phase == RedLightMode.Amber;

            float time = Time.time;
            float wanted = red ? 1f : amber ? (Mathf.PerlinNoise(time * 11f, 0.4f) > 0.45f ? 0.55f : 0.12f) : 0f;
            level = Mathf.MoveTowards(level, wanted, Time.deltaTime * (amber ? 9f : 4f));
            if (beam) ArenaKit.SetColor(beam, new Color(1f, 0.93f, 0.68f, level));

            foreach (var guard in guards)
            {
                float sweep = red ? Mathf.Sin(time * SweepSpeed + guard.Offset) * SweepDegrees : 0f;
                var arm = Quaternion.Euler(red || amber ? BeamPitch : DownPitch, sweep, 0f);
                var head = Quaternion.Euler(0f, red ? sweep * 0.7f : amber ? 0f : AwayYaw, 0f);
                float step = TurnSpeed * Time.deltaTime;
                guard.Arm.localRotation = Quaternion.RotateTowards(guard.Arm.localRotation, arm, step);
                guard.Head.localRotation = Quaternion.RotateTowards(guard.Head.localRotation, head, step);
                guard.Cone.enabled = level > 0.01f;
                guard.Lamp.enabled = level > 0.01f;
                guard.Lamp.intensity = level * LampIntensity;
            }

            foreach (var (part, speed) in spinners)
                part.Rotate(0f, speed * Time.deltaTime, 0f, Space.World);

            // The old lamps are not quite steady.
            for (int i = 0; i < flickers.Count; i++)
            {
                var (light, full) = flickers[i];
                light.intensity = full * Mathf.Lerp(0.82f, 1f, Mathf.PerlinNoise(time * 2.3f, i * 3.1f));
            }
        }

        void OnDestroy()
        {
            foreach (var thing in owned)
                if (thing) Destroy(thing);
        }
    }
}
