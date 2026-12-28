using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>The bang in the exhaust: a short orange tongue out of the pipe with sparks, a wisp of smoke, a flash and its sound.</summary>
    public partial class CarFx
    {
        /// <summary>m from the camera past which a bang is neither drawn nor heard.</summary>
        const float PopReach = 80f;
        const float PopShortest = 0.11f, PopLongest = 0.19f; // s
        const float PopGlowTime = 0.16f;
        // flashes that light the road at once, over all cars
        static readonly float[] popLights = new float[3];

        static readonly Color PopHeart = new(2.4f, 1.75f, 0.95f), PopFlame = new(2.5f, 0.85f, 0.13f), PopTail = new(2f, 0.28f, 0.04f);
        static readonly int PopHotId = Shader.PropertyToID("_HotColor"), PopColorId = Shader.PropertyToID("_Color"),
            PopTailId = Shader.PropertyToID("_TailColor"), PopDiamondsId = Shader.PropertyToID("_Diamonds"), PopRaggedId = Shader.PropertyToID("_Ragged");

        ExhaustPops pops;
        CarTuning popsOf;
        CarAudio voice;
        Players.NetworkPlayer popPlayer;
        MaterialPropertyBlock popBlock;
        float popGlow; // 1 as it bangs, gone in PopGlowTime; stays 0 when this one gets no light

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPops() => System.Array.Clear(popLights, 0, popLights.Length);

        void StepPops(bool boosting)
        {
            float dt = Time.deltaTime;
            popGlow = Mathf.MoveTowards(popGlow, 0f, dt / PopGlowTime);
            var tuning = car.Tuning;
            if (pops == null || popsOf != tuning)
            {
                popsOf = tuning;
                pops = new ExhaustPops(tuning != null ? tuning.engineSound : EngineSound.Standard, tuning != null && tuning.turbo, GetHashCode());
            }
            if (!car.IsInWorld || CarAudio.EnginesOff || car.IsMuffled || exhausts.Count == 0)
            {
                pops.Reset();
                return;
            }
            float bang = pops.Step(new ExhaustPops.Moment
            {
                rpm = car.EngineRpm, gas = Mathf.Max(0f, car.Throttle), gear = car.Gearbox.Gear, limiting = car.EngineLimiting, boosting = boosting,
            }, dt);
            if (bang > 0f && !Hiding) Pop(bang);
        }

        /// <summary>In the hiding modes a flame would give the car away by chance: the one bang there is the rule's own (NetworkPlayer).</summary>
        bool Hiding
        {
            get
            {
                if (!CarLights.TailLights) return true;
                if (!popPlayer) TryGetComponent(out popPlayer);
                var gm = GameManager.Instance;
                return popPlayer && gm && gm.IsSpawned && gm.Mode && gm.Mode.AllowsMuffle(popPlayer);
            }
        }

        /// <summary>Bangs in the exhaust, 0..1: a weak one out of one pipe, a hard one out of all. Shown here only; call it on every machine.</summary>
        public void Pop(float strength, bool sound = true)
        {
            if (exhausts.Count == 0 || electricExhaust || !(strength > 0f)) return;
            strength = Mathf.Clamp01(strength);
            var cam = Camera.main;
            if (cam && (cam.transform.position - transform.position).sqrMagnitude > PopReach * PopReach) return;
            int count = strength > 0.55f ? exhausts.Count : 1, first = count == 1 ? Random.Range(0, exhausts.Count) : 0;
            float share = Share(count);
            for (int i = 0; i < count; i++) Ignite(exhausts[first + i], strength * Random.Range(0.85f, 1f), share);
            for (int i = 0; i < popLights.Length; i++)
            {
                if (popGlow <= 0f && popLights[i] > Time.time) continue;
                if (popGlow <= 0f) popLights[i] = Time.time + PopGlowTime;
                popGlow = Mathf.Max(popGlow, strength);
                break;
            }
            if (!sound) return;
            if (!voice) TryGetComponent(out voice);
            float volume = Mathf.Lerp(0.2f, 0.6f, strength) * (voice ? voice.VolumeScale * (voice.Focused ? 1f : 0.75f) : 1f);
            if (volume < 0.01f) return;
            var clip = SoundBank.Backfire;
            // a small one is a quick high crack, a hard one the recording as it is
            ExhaustAt(first, out Vector3 at, out _, out _);
            OneShotPool.Play(clip, at, volume, SoundBank.PitchOf(clip) * Mathf.Lerp(1.45f, 1f, strength), far: PopReach);
        }

        void Ignite(ExhaustFx fx, float strength, float share)
        {
            fx.pop = strength;
            fx.popAge = 0f;
            fx.popSeed = Random.value * 10f;
            // where the pipe is now: they still stand where the last frame left them, and at speed that is half a metre back
            if (exhaustBody)
            {
                Vector3 mouth = exhaustBody.TransformPoint(fx.at);
                Quaternion aim = exhaustBody.rotation * fx.facing;
                fx.flame.transform.SetPositionAndRotation(mouth, aim);
                fx.idle.transform.SetPositionAndRotation(mouth, aim);
                if (fx.sparks) fx.sparks.transform.SetPositionAndRotation(mouth, aim);
                if (fx.glow) fx.glow.transform.SetPositionAndRotation(mouth, aim);
            }
            if (fx.nitro)
            {
                if (fx.glow)
                    fx.glow.Emit(new ParticleSystem.EmitParams
                    {
                        // faint: the flame itself is the show, this only warms the pipe
                        startColor = new Color(0.42f, 0.22f, 0.08f, 0.4f), startSize = Mathf.Lerp(0.3f, 0.6f, strength), startLifetime = 0.07f,
                    }, 1);
                fx.flame.Emit(Mathf.CeilToInt(Mathf.Lerp(1f, 4f, strength) * share));
            }
            else fx.flame.Emit(Mathf.CeilToInt(Mathf.Lerp(4f, 12f, strength) * share));
            if (fx.sparks) fx.sparks.Emit(Mathf.CeilToInt(Mathf.Lerp(1f, 9f, strength * strength) * share));
            fx.idle.Emit(new ParticleSystem.EmitParams
            {
                startColor = new Color(0.4f, 0.39f, 0.38f, Mathf.Lerp(0.2f, 0.42f, strength)), startSize = Mathf.Lerp(0.16f, 0.3f, strength),
            }, strength > 0.55f ? 2 : 1);
        }

        void DrawPop(ExhaustFx fx, Vector3 mouth, Quaternion aim)
        {
            float t = fx.popAge / Mathf.Lerp(PopShortest, PopLongest, fx.pop);
            fx.popAge += Time.deltaTime;
            if (t >= 1f)
            {
                fx.pop = 0f;
                return;
            }
            // there at once, largest a moment later, then it burns off
            float burn = t < 0.2f ? Mathf.Lerp(0.75f, 1f, t / 0.2f) : Mathf.Pow(1f - (t - 0.2f) / 0.8f, 0.8f);
            Vector3 wind = Quaternion.Inverse(aim) * -car.Velocity;
            var bend = Vector2.ClampMagnitude(new Vector2(wind.x, wind.y) / NitroGasSpeed, 0.55f);
            popBlock ??= new MaterialPropertyBlock();
            popBlock.SetColor(PopHotId, PopHeart);
            popBlock.SetColor(PopColorId, PopFlame);
            popBlock.SetColor(PopTailId, PopTail);
            popBlock.SetFloat(PopDiamondsId, 0.4f);
            popBlock.SetFloat(PopRaggedId, 1.1f);
            popBlock.SetFloat(NitroStrengthId, burn);
            popBlock.SetFloat(NitroKickId, (1f - t) * (1f - t) * 0.8f);
            popBlock.SetVector(NitroBendId, bend);
            popBlock.SetFloat(NitroSeedId, fx.popSeed);
            popBlock.SetFloat(NitroLengthId, Mathf.Lerp(0.3f, 1.1f, fx.pop));
            popBlock.SetFloat(NitroWidthId, Mathf.Lerp(0.055f, 0.125f, fx.pop));
            popBlock.SetFloat(NitroBrightnessId, Mathf.Lerp(0.36f, 0.5f, fx.pop));
            Graphics.DrawMesh(nitroMesh, Matrix4x4.TRS(mouth, aim, Vector3.one * fx.size), nitroMaterial, gameObject.layer, null, 0, popBlock,
                UnityEngine.Rendering.ShadowCastingMode.Off, false);
        }
    }
}
