using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Shared party effects, local to each machine (sent by PartyModeNet.Boom/Splash): explosion fireball, bang, camera shake; zap, paint burst</summary>
    public static class PartyFx
    {
        public static void Explosion(Vector3 point, float size)
        {
            // no library yet: heard and felt, nothing drawn
            if (!CarParty.Fx.FxBursts.Explosion(point, size)) WarnNoLibrary();
            SoundBank.PlayAt(SoundBank.Explosion, point, Mathf.Clamp01(0.45f + size * 0.08f));
            ShakeNear(point, size);
        }

        static bool warnedNoLibrary;

        static void WarnNoLibrary()
        {
            if (warnedNoLibrary) return;
            warnedNoLibrary = true;
            Debug.LogWarning("[CarParty] PartyFx: no Fx library (Resources/FxLibrary) - party effects are not drawn.");
        }

        // blast near the local car: shove and knock, falling off with distance
        static void ShakeNear(Vector3 point, float size)
        {
            var local = NetworkPlayer.Local;
            if (!local) return;
            float reach = Mathf.Lerp(18f, 36f, Mathf.InverseLerp(2f, 10f, size));
            Vector3 away = local.transform.position - point;
            float d = away.magnitude;
            if (d >= reach) return;
            float k = 1f - d / reach;
            CameraShake.Push(away, 0.8f * k);
            CameraShake.Hit(0.5f * k * k);
        }

        /// <summary>A buried mine: brief hot flash, then a sand column and low ring</summary>
        public static void MineExplosion(Vector3 point, float size)
        {
            CarParty.Fx.CarFx source = null;
            foreach (var player in NetworkPlayer.All)
            {
                if (!player || !player.Car) continue;
                var candidate = player.Car.GetComponent<CarParty.Fx.CarFx>();
                if (candidate && candidate.SmokeMaterial) { source = candidate; break; }
            }
            if (!source) { Explosion(point, size); return; }
            float scale = Mathf.Clamp(size / 5f, 0.4f, 3f);
            var root = new GameObject("MineSandExplosion");
            root.transform.position = point;
            var dust = MineParticles(root.transform, "SandDust", source.SmokeMaterial, 180, 0.35f);
            var hot = MineParticles(root.transform, "MineFlash", source.GlowMaterial ? source.GlowMaterial : source.SmokeMaterial, 96, 0f);
            // the library's lit smoke and its fire in place of the plain puff and glow dot (kept when there is no library)
            CarParty.Fx.FxLibrary.Dress(dust, CarParty.Fx.FxKind.Smoke, 0.2f);
            CarParty.Fx.FxLibrary.Dress(hot, CarParty.Fx.FxKind.Fire, 0.25f);
            CarParty.Fx.FxBursts.Earth(point, size, new Color(0.62f, 0.46f, 0.28f));
            // low fast ring reads even when the car hides the plume
            for (int i = 0; i < 36; i++)
            {
                float angle = (i + Random.value) * Mathf.PI * 2f / 36f;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var puff = new ParticleSystem.EmitParams
                {
                    position = point + radial * Random.Range(0.05f, 0.5f) * scale + Vector3.up * 0.12f,
                    velocity = radial * Random.Range(3f, 6.5f) * scale + Vector3.up * Random.Range(0.8f, 2.2f) * scale,
                    startSize = Random.Range(0.65f, 1.2f) * scale,
                    startLifetime = Random.Range(0.85f, 1.4f),
                    startColor = new Color(0.68f, 0.51f, 0.32f, Random.Range(0.48f, 0.7f)),
                    rotation = Random.Range(0f, 360f),
                };
                dust.Emit(puff, 1);
            }
            for (int i = 0; i < 55; i++)
            {
                Vector2 direction = Random.insideUnitCircle;
                var grain = new ParticleSystem.EmitParams
                {
                    position = point + Vector3.up * 0.12f,
                    velocity = new Vector3(direction.x * 6f, Random.Range(4f, 9f), direction.y * 6f) * scale,
                    startSize = Random.Range(0.10f, 0.29f) * scale,
                    startLifetime = Random.Range(0.55f, 1.2f),
                    startColor = new Color(0.72f, 0.54f, 0.32f, Random.Range(0.65f, 0.9f)),
                    rotation = Random.Range(0f, 360f),
                };
                dust.Emit(grain, 1);
            }
            for (int i = 0; i < 20; i++)
            {
                Vector2 direction = Random.insideUnitCircle;
                var flash = new ParticleSystem.EmitParams
                {
                    position = point + Vector3.up * 0.25f,
                    velocity = new Vector3(direction.x * 3f, Random.Range(1.5f, 5f), direction.y * 3f) * scale,
                    startSize = Random.Range(0.4f, 0.9f) * scale,
                    startLifetime = Random.Range(0.12f, 0.28f),
                    startColor = new Color(1f, Random.Range(0.42f, 0.75f), 0.12f, 0.85f),
                };
                hot.Emit(flash, 1);
            }
            SoundBank.PlayAt(SoundBank.Explosion, point, Mathf.Clamp01(0.45f + size * 0.08f));
            var local = NetworkPlayer.Local;
            if (local)
            {
                // buried charge: dull thump from below, not a sideways blast
                float distance = Vector3.Distance(local.transform.position, point);
                if (distance < 26f)
                {
                    float k = 1f - distance / 26f;
                    CameraShake.Hit(0.55f * k);
                    CameraShake.Rumble(0.35f * k, 0.6f);
                }
            }
            Object.Destroy(root, 2.5f);
        }

        static ParticleSystem MineParticles(Transform parent, string name, Material material, int limit, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = limit;
            main.gravityModifier = gravity;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.6f));
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.75f, 0.35f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
            return ps;
        }

        /// <summary>A PartyModeNet.Splash here: zap or paint burst (color is the slot colour)</summary>
        public static void Splash(byte kind, Vector3 point, float size, int color)
        {
            if (kind is PartyModeNet.SplashPing or PartyModeNet.SplashStone) return; // a map's own rig answers it (PartyModeNet.Splashed)
            bool zap = kind == PartyModeNet.SplashZap;
            var paint = NetworkPlayer.SlotColors[Mathf.Abs(color) % NetworkPlayer.SlotColors.Length];
            if (!(zap ? CarParty.Fx.FxBursts.Zap(point, size, new Color(0.7f, 0.85f, 1f)) : CarParty.Fx.FxBursts.Paint(point, size, paint)))
                WarnNoLibrary();
            SoundBank.PlayAt(zap ? SoundBank.Zap : SoundBank.Splat, point, zap ? 1f : 0.9f);
            if (zap) SoundBank.PlayBig(SoundBank.Thunder, point, 0.7f, 12f, 160f);
            var near = NetworkPlayer.Local;
            if (zap && near && Vector3.Distance(near.transform.position, point) < 6f) CameraShake.Hit(0.4f);
        }
    }
}
