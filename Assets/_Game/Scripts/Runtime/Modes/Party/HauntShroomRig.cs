using System.Collections.Generic;
using CarParty.Core;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What moves and shines in the mushroom forest, on every machine alike from the shared clock and the cars'
    /// replicated positions: the mushrooms breathing light (each pool lit for most of its cycle, dim for the rest), a pool
    /// flaring when a car comes under it, the spore clouds' fog, the map's own night over the mode's.
    /// <para>
    /// The twist: a hider who stays in a lit pool is given away - on the host, <see cref="NetworkPlayer.Reveal"/> shows it
    /// to the hunters, as the bang does. A dim pool or a spore cloud hides it. Hunters only make the mushrooms flare.
    /// </para>
    /// The night's light is NightHuntMode's own (it saves and restores the scene's settings): this writes its colours
    /// on top only while that night is sure to be on, and a DriftAtmosphere is left out on purpose: two things saving and
    /// restoring the same settings could leave the scene dark for good, depending on who ran first.
    /// </summary>
    public class HauntShroomRig : MonoBehaviour
    {
        sealed class Shroom
        {
            public Vector3 Foot;
            public float Pool, Phase, Level, Flare, Lit;
            public bool Always, Big;
            public Color Color;
            public Light Light;
            public Material Glow, Ring;
            public Transform Sway, Orb;
            public Vector3 OrbAt;
        }

        const float Period = 16f;        // s, a mushroom's breath
        const float LitShare = 0.62f;    // of it lit
        const float Grace = 0.9f;        // s in a lit pool before the hunters see
        const float RevealHold = 1.4f;   // s each reveal lasts
        const float RevealEvery = 0.7f;
        const int LightsOn = 12;         // the nearest ones really shine (a machine draws only so many per object)

        static readonly Color HiderFog = new(0.085f, 0.07f, 0.15f);
        static readonly Color HunterFog = new(0.13f, 0.06f, 0.1f);
        static readonly Color HiderAmbient = new(0.065f, 0.06f, 0.11f);
        static readonly Color HunterAmbient = new(0.11f, 0.055f, 0.085f);
        static readonly Color SporeFog = new(0.15f, 0.26f, 0.23f);
        const float HiderDensity = 0.022f, HunterDensity = 0.017f, SporeThick = 3.2f, LookoutThin = 0.6f;

        readonly List<Shroom> shrooms = new();
        readonly List<(Vector3 middle, float radius)> clouds = new();
        readonly List<(Vector3 foot, Quaternion turn)> plateaus = new();
        readonly List<(Transform puff, Vector3 at, Vector3 size, float seed)> puffs = new();
        readonly List<(Material material, Color color)> sharedGlows = new();
        readonly List<Material> owned = new();
        readonly List<Mesh> ownedMeshes = new();
        readonly Dictionary<NetworkPlayer, float> exposure = new();
        readonly Dictionary<NetworkPlayer, float> nextReveal = new();
        Vector3 center;
        float half;
        Mesh ringMesh;
        Light moon;
        ParticleSystem motes;
        float sporeBlend, nextCull;

        public void Init(Vector3 center, float half)
        {
            this.center = center;
            this.half = half;
            ringMesh = RingMesh();
            var moonObject = new GameObject("ShroomMoon");
            moonObject.transform.SetParent(transform, false);
            moonObject.transform.rotation = Quaternion.Euler(58f, -35f, 0f);
            moon = moonObject.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.55f, 0.6f, 1f);
            moon.intensity = 0.2f;
            moon.shadows = LightShadows.None;
            moon.enabled = false;
        }

        public void Finish() => motes = Motes(transform, Vector3.zero, 26f, new Color(0.6f, 1f, 0.9f), 12f, 120, true);

        // ================= What the arena hands over =================

        public void AddShroom(Vector3 foot, float pool, Vector3 lightAt, float lightHeight, Color color, GameObject glow, bool always, int seed,
            bool big, Transform sway = null, bool orb = false)
        {
            var shroom = new Shroom
            {
                Foot = foot, Pool = pool, Always = always, Big = big, Color = color, Sway = sway,
                Phase = seed * 0.37f * Period,
                Glow = ArenaKit.Glow(color, 1.5f),
            };
            owned.Add(shroom.Glow);
            Paint(glow, shroom.Glow);
            if (orb && glow)
            {
                // A ball of light hanging over the cap: what shines down.
                shroom.Orb = ArenaKit.Box(transform, "ShroomOrb", lightAt, Vector3.one * 2.2f, color, collider: false, art: "HauntShroomSporePuff").transform;
                shroom.OrbAt = lightAt;
                if (ArenaKit.HasModel("HauntShroomSporePuff")) Paint(shroom.Orb.gameObject, shroom.Glow);
                else shroom.Orb.gameObject.SetActive(false);
            }
            var lightObject = new GameObject("ShroomLight");
            lightObject.transform.SetParent(transform, false);
            lightObject.transform.SetPositionAndRotation(lightAt, Quaternion.Euler(90f, 0f, 0f));
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = color;
            light.spotAngle = Mathf.Min(150f, 2f * Mathf.Atan2(pool, lightHeight) * Mathf.Rad2Deg);
            light.innerSpotAngle = light.spotAngle * 0.7f;
            light.range = lightHeight * 1.7f + 2f;
            light.shadows = LightShadows.None;
            light.enabled = false;
            shroom.Light = light;
            shroom.Level = lightHeight * lightHeight * 0.65f;

            // The edge of the pool on the ground (the glowing rung; each its own height, in case two touch).
            var ring = new GameObject("PoolEdge");
            ring.transform.SetParent(transform, false);
            ring.transform.position = foot + Vector3.up * (0.05f + shrooms.Count * 0.002f);
            ring.transform.localScale = new Vector3(pool, 1f, pool);
            ring.AddComponent<MeshFilter>().sharedMesh = ringMesh;
            var renderer = ring.AddComponent<MeshRenderer>();
            shroom.Ring = ArenaKit.Fade(new Color(color.r, color.g, color.b, 0.2f));
            owned.Add(shroom.Ring);
            renderer.sharedMaterial = shroom.Ring;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            shrooms.Add(shroom);
        }

        public void AddThicketGlow(GameObject glow, Color color)
        {
            if (!glow) return;
            var material = ArenaKit.Glow(color, 1.3f);
            owned.Add(material);
            sharedGlows.Add((material, color));
            Paint(glow, material);
        }

        public void AddRampGlow(GameObject glow, Color color)
        {
            if (!glow) return;
            var material = ArenaKit.Glow(color, 1.8f);
            owned.Add(material);
            sharedGlows.Add((material, color));
            Paint(glow, material);
        }

        /// <summary>A mesh made in code: goes when the arena goes.</summary>
        public void Own(Mesh mesh) => ownedMeshes.Add(mesh);

        public void AddPlateau(Vector3 foot, Quaternion turn) => plateaus.Add((foot, turn));

        public void AddCloud(Vector3 middle, float radius) => clouds.Add((middle, radius));

        public void AddPuffs(List<Transform> list, Color color)
        {
            var material = ArenaKit.Fade(color);
            material.SetFloat("_Cull", 0f); // seen from inside too
            owned.Add(material);
            for (int i = 0; i < list.Count; i++)
            {
                Paint(list[i].gameObject, material);
                puffs.Add((list[i], list[i].position, list[i].localScale, puffs.Count * 2.17f));
            }
        }

        public void AddMotes(Vector3 at, float radius, Color color) => Motes(transform, at, radius, color, 5f, 40, false);

        ParticleSystem Motes(Transform parent, Vector3 at, float radius, Color color, float rate, int max, bool world)
        {
            var go = new GameObject("SporeMotes");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true;
            main.startLifetime = 7f;
            main.startSpeed = 0.25f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.maxParticles = max;
            main.gravityModifier = -0.012f;
            main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            var emission = system.emission;
            emission.rateOverTime = rate;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;
            var material = ArenaKit.Glow(color, 1.8f);
            owned.Add(material);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            system.Play();
            return system;
        }

        // The look of a part in a glowing or see-through material of its own: no shadows from it.
        static void Paint(GameObject shape, Material material)
        {
            if (!shape) return;
            var own = shape.GetComponent<Renderer>();
            foreach (var r in shape.GetComponentsInChildren<Renderer>(true))
            {
                if (r == own) continue;
                var materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = material;
                r.sharedMaterials = materials;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        // A thin ring of radius 1 in the XZ plane, facing up.
        Mesh RingMesh()
        {
            const int sides = 48;
            const float inner = 0.965f;
            var vertices = new Vector3[sides * 2];
            var triangles = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                vertices[i * 2] = p;
                vertices[i * 2 + 1] = p * inner;
                int b = (i + 1) % sides;
                triangles[i * 6] = i * 2;
                triangles[i * 6 + 1] = i * 2 + 1;
                triangles[i * 6 + 2] = b * 2;
                triangles[i * 6 + 3] = b * 2;
                triangles[i * 6 + 4] = i * 2 + 1;
                triangles[i * 6 + 5] = b * 2 + 1;
            }
            var mesh = new Mesh { name = "ShroomPoolRing", vertices = vertices, triangles = triangles };
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            return mesh;
        }

        void OnDestroy()
        {
            foreach (var material in owned) if (material) Destroy(material);
            foreach (var mesh in ownedMeshes) if (mesh) Destroy(mesh);
            if (ringMesh) Destroy(ringMesh);
        }

        // ================= What the mode may ask =================

        /// <summary>Any machine: is this point in a spore cloud (hidden from the mushrooms' light)?</summary>
        public bool InSpore(Vector3 p)
        {
            foreach (var (middle, radius) in clouds)
            {
                float dx = p.x - middle.x, dz = p.z - middle.z;
                if (dx * dx + dz * dz < radius * radius && p.y - center.y < 8f) return true;
            }
            return false;
        }

        /// <summary>Any machine: this hider has stayed in a lit pool long enough to show (say so on its own screen).</summary>
        public bool Exposed(NetworkPlayer player) => player && exposure.TryGetValue(player, out float t) && t >= Grace;

        /// <summary>Any machine: this hider is in a lit pool now, shown or about to be.</summary>
        public bool InLight(NetworkPlayer player) => player && exposure.TryGetValue(player, out float t) && t > 0f;

        /// <summary>
        /// Host, for a bot pushed or driven up a lookout: where to steer to come back down. False on the ground. The ramps
        /// are outside the bots' map of the arena (too far above its floor), so this walks them.
        /// </summary>
        public bool RouteDown(Vector3 position, out Vector3 target)
        {
            target = position;
            foreach (var (foot, turn) in plateaus)
            {
                Vector3 local = Quaternion.Inverse(turn) * (position - foot);
                float radius = new Vector2(local.x, local.z).magnitude;
                if (radius > 15f || local.y < 1.2f) continue;
                float bearing = Mathf.Repeat(Mathf.Atan2(local.z, local.x) * Mathf.Rad2Deg, 360f);
                Vector2 next;
                float y;
                if (local.y > HauntShroomArena.RampRise - 0.6f && radius < 5.2f)
                {
                    // On the cap: out onto the landing.
                    next = HauntShroomArena.Polar(9.6f, 40f);
                    y = HauntShroomArena.RampRise;
                }
                else if (local.y > HauntShroomArena.RampRise - 0.6f && bearing < 110f)
                {
                    // On the landing: back to the top of the turn.
                    next = HauntShroomArena.Polar(9.6f, 345f);
                    y = HauntShroomArena.Rise(345f);
                }
                else
                {
                    // On the turn: find the bearing whose deck is at this height, and aim a little further down.
                    float best = 360f, bestGap = float.MaxValue;
                    for (float d = bearing; d <= 360f; d += 360f)
                    {
                        float gap = Mathf.Abs(HauntShroomArena.Rise(d) - local.y);
                        if (gap >= bestGap) continue;
                        bestGap = gap;
                        best = d;
                    }
                    float back = best - 28f;
                    next = back > 0f ? HauntShroomArena.Polar(9.6f, back) : new Vector2(9.7f, -16f);
                    y = back > 0f ? HauntShroomArena.Rise(back) : 0f;
                }
                target = foot + turn * new Vector3(next.x, y, next.y);
                return true;
            }
            return false;
        }

        // ================= Every frame =================

        static float Clock()
        {
            var network = NetworkManager.Singleton;
            return network && network.IsListening ? (float)network.ServerTime.Time : Time.time;
        }

        void Update()
        {
            float now = Clock(), dt = Time.deltaTime;
            Breathe(now, dt);
            Expose(dt);

            for (int i = 0; i < puffs.Count; i++)
            {
                var (puff, at, size, seed) = puffs[i];
                if (!puff) continue;
                float breath = 1f + 0.09f * Mathf.Sin(now * 0.45f + seed);
                puff.localScale = size * breath;
                puff.position = at + new Vector3(Mathf.Sin(now * 0.21f + seed) * 0.8f, Mathf.Sin(now * 0.33f + seed * 2f) * 0.35f, Mathf.Cos(now * 0.17f + seed) * 0.8f);
            }

            foreach (var (material, color) in sharedGlows)
                ArenaKit.SetGlow(material, color, 1.3f + 0.35f * Mathf.Sin(now * 0.8f));

            var camera = Camera.main;
            if (motes && camera) motes.transform.position = camera.transform.position;
            if (Time.time >= nextCull && camera)
            {
                nextCull = Time.time + 0.3f;
                CullLights(camera.transform.position);
            }
        }

        void Breathe(float now, float dt)
        {
            for (int i = 0; i < shrooms.Count; i++)
            {
                var s = shrooms[i];
                float phase = Mathf.Repeat(now + s.Phase, Period) / Period;
                // Lit from 0 to LitShare; a flicker in its last moment dim warns it is about to wake.
                bool lit = s.Always || phase < LitShare;
                float target = lit ? 1f : phase > 0.95f ? 0.5f * Mathf.Abs(Mathf.Sin(now * 22f)) : 0.1f;
                s.Lit = Mathf.MoveTowards(s.Lit, target, dt * 1.6f);
                bool carNear = false;
                foreach (var p in NetworkPlayer.All)
                    if (p && p.IsInWorld && Under(s, p.transform.position)) carNear = true;
                s.Flare = Mathf.MoveTowards(s.Flare, carNear && lit ? 1f : 0f, dt * 2.5f);

                float strength = s.Lit * (1f + s.Flare * 0.9f);
                if (s.Light && s.Light.enabled) s.Light.intensity = s.Level * strength;
                if (s.Glow) ArenaKit.SetGlow(s.Glow, s.Color, 0.35f + strength * 1.5f);
                if (s.Ring) ArenaKit.SetColor(s.Ring, new Color(s.Color.r * 1.4f, s.Color.g * 1.4f, s.Color.b * 1.4f, 0.06f + 0.34f * strength));
                if (s.Sway)
                    s.Sway.localRotation = Quaternion.Euler(Mathf.Sin(now * 0.7f + i) * 1.6f, s.Sway.localEulerAngles.y, Mathf.Cos(now * 0.55f + i * 2f) * 1.6f);
                if (s.Orb) s.Orb.position = s.OrbAt + Vector3.up * Mathf.Sin(now * 0.6f + i) * 0.5f;
            }
        }

        bool Under(Shroom s, Vector3 p)
        {
            float dx = p.x - s.Foot.x, dz = p.z - s.Foot.z;
            return dx * dx + dz * dz < s.Pool * s.Pool && !InSpore(p);
        }

        bool IsLit(Vector3 p)
        {
            foreach (var s in shrooms)
                if (s.Lit > 0.6f && Under(s, p)) return true;
            return false;
        }

        // A hider's time in the light: on the host, past the grace, the hunters are shown it.
        void Expose(float dt)
        {
            var gm = GameManager.Instance;
            bool playing = gm && gm.IsSpawned && gm.Mode is NightHuntMode && gm.State == GameState.Playing;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p) continue;
                bool inLight = playing && NightHuntMode.IsHider(p) && IsLit(p.transform.position);
                exposure.TryGetValue(p, out float t);
                t = inLight ? t + dt : Mathf.Max(0f, t - dt * 2f);
                exposure[p] = t;
                if (!inLight || t < Grace || !gm.IsServer) continue;
                if (nextReveal.TryGetValue(p, out float at) && Time.time < at) continue;
                nextReveal[p] = Time.time + RevealEvery;
                p.Reveal(RevealHold);
            }
        }

        readonly List<(float distance, Shroom shroom)> byDistance = new();

        void CullLights(Vector3 from)
        {
            byDistance.Clear();
            foreach (var s in shrooms) byDistance.Add(((s.Foot - from).sqrMagnitude, s));
            byDistance.Sort((a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < byDistance.Count; i++)
                if (byDistance[i].shroom.Light) byDistance[i].shroom.Light.enabled = i < LightsOn;
        }

        // The mode's Update has set up its night by now; this only colours it, and the mode puts everything back.
        void LateUpdate()
        {
            var gm = GameManager.Instance;
            var camera = Camera.main;
            bool round = gm && gm.IsSpawned && gm.Mode is NightHuntMode && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            Vector3 d = camera ? camera.transform.position - center : Vector3.zero;
            // Well inside the mode's own bounds for its night.
            bool here = camera && Mathf.Abs(d.x) < half + 30f && Mathf.Abs(d.z) < half + 30f && d.y > -50f && d.y < 110f;
            bool on = round && here;
            if (moon && moon.enabled != on) moon.enabled = on;
            if (!on) return;

            bool hunter = NightHuntMode.IsHunter(NetworkPlayer.Local);
            sporeBlend = Mathf.MoveTowards(sporeBlend, InSpore(camera.transform.position) ? 1f : 0f, Time.deltaTime * 1.4f);
            float density = (hunter ? HunterDensity : HiderDensity) * Mathf.Lerp(1f, SporeThick, sporeBlend);
            if (d.y > 9f) density *= LookoutThin;
            Color fog = Color.Lerp(hunter ? HunterFog : HiderFog, SporeFog, sporeBlend);
            RenderSettings.fogDensity = density;
            RenderSettings.fogColor = fog;
            RenderSettings.ambientLight = hunter ? HunterAmbient : HiderAmbient;
            camera.backgroundColor = fog;
        }
    }
}
