using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>The bang in the exhaust: a burst of flame out of the pipe (a flipbook, CarParty/Fx Exhaust Pop) with sparks, a wisp of smoke, a flash and its sound.</summary>
    public partial class CarFx
    {
        /// <summary>m from the camera past which a bang is neither drawn nor heard.</summary>
        const float PopReach = 80f;
        const float PopShortest = 0.15f, PopLongest = 0.26f; // s
        const float PopGlowTime = 0.16f;
        // flashes that light the road at once, over all cars
        static readonly float[] popLights = new float[3];

        /// <summary>One burst burning at a pipe.</summary>
        struct PopFlame
        {
            public float strength, age, seed; // 0: out; s since it lit (below 0: about to); picks the picture and its turn
        }

        static readonly int PopAgeId = Shader.PropertyToID("_Age");
        static Material popMaterial;
        static Mesh popMesh;
        static bool popMissing;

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
            float volume = Mathf.Lerp(0.3f, 0.6f, strength) * (voice ? voice.VolumeScale * (voice.Focused ? 1f : 0.75f) : 1f);
            if (volume < 0.01f) return;
            // never the single bang's recording: a few of those in a row are a machine gun
            var clip = SoundBank.ExhaustCrackle;
            ExhaustAt(first, out Vector3 at, out _, out _);
            OneShotPool.Play(clip, at, volume, SoundBank.PitchOf(clip) * Mathf.Lerp(1.12f, 0.92f, strength), far: PopReach);
        }

        void Ignite(ExhaustFx fx, float strength, float share)
        {
            Light(fx, strength, 0f);
            // the patter that is heard: a small lick or two after the burst
            for (int i = Random.Range(0, 3); i > 0; i--) Light(fx, strength * Random.Range(0.25f, 0.55f), Random.Range(0.05f, 0.15f));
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
            if (PopReady())
            {
                if (fx.glow)
                    fx.glow.Emit(new ParticleSystem.EmitParams
                    {
                        // faint: the flame itself is the show, this only warms the pipe
                        startColor = new Color(0.42f, 0.22f, 0.08f, 0.4f), startSize = Mathf.Lerp(0.3f, 0.6f, strength), startLifetime = 0.07f,
                    }, 1);
            }
            else fx.flame.Emit(Mathf.CeilToInt(Mathf.Lerp(4f, 12f, strength) * share));
            if (fx.sparks) fx.sparks.Emit(Mathf.CeilToInt(Mathf.Lerp(1f, 9f, strength * strength) * share));
            fx.idle.Emit(new ParticleSystem.EmitParams
            {
                startColor = new Color(0.4f, 0.39f, 0.38f, Mathf.Lerp(0.2f, 0.42f, strength)), startSize = Mathf.Lerp(0.16f, 0.3f, strength),
            }, strength > 0.55f ? 2 : 1);
        }

        // into a slot that is out, or over the oldest
        static void Light(ExhaustFx fx, float strength, float wait)
        {
            int at = 0;
            for (int i = 0; i < fx.pops.Length; i++)
            {
                if (fx.pops[i].strength <= 0f)
                {
                    at = i;
                    break;
                }
                if (fx.pops[i].age > fx.pops[at].age) at = i;
            }
            fx.pops[at] = new PopFlame { strength = strength, age = -wait, seed = Random.value };
        }

        // the drawn burst (CarParty/Fx Exhaust Pop and its flipbook, Tools/fx/exhaust_pop.py); false without them, and the particle flame spits instead
        static bool PopReady()
        {
            if (popMaterial) return true;
            if (popMissing) return false;
            var shader = Shader.Find("CarParty/Fx Exhaust Pop");
            var sheet = Resources.Load<Texture2D>("Fx/T_ExhaustPop");
            if (!shader || !shader.isSupported || !sheet)
            {
                popMissing = true;
                return false;
            }
            popMaterial = new Material(shader) { name = "FxExhaustPop", mainTexture = sheet };
            if (popMesh) return true;
            // two cards, the shader stands them up: UV z 0 the one seen from the side, 1 the one from behind
            var uvs = new List<Vector3>();
            for (int i = 0; i < 8; i++) uvs.Add(new Vector3(i & 1, (i >> 1) & 1, i >> 2));
            popMesh = new Mesh { name = "FxExhaustPop", vertices = new Vector3[8], triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 6, 5, 5, 6, 7 } };
            popMesh.SetUVs(0, uvs);
            popMesh.bounds = new Bounds(new Vector3(0f, 0f, 0.8f), new Vector3(2.4f, 2.4f, 2.4f));
            return true;
        }

        void DrawPops(ExhaustFx fx, Vector3 mouth, Quaternion aim)
        {
            for (int i = 0; i < fx.pops.Length; i++)
            {
                ref var pop = ref fx.pops[i];
                if (pop.strength <= 0f) continue;
                float t = pop.age / Mathf.Lerp(PopShortest, PopLongest, pop.strength);
                pop.age += Time.deltaTime;
                if (t < 0f) continue;
                if (t >= 1f || !PopReady())
                {
                    pop.strength = 0f;
                    continue;
                }
                Vector3 wind = Quaternion.Inverse(aim) * -car.Velocity;
                popBlock ??= new MaterialPropertyBlock();
                DressPop(popBlock, pop.strength, t, pop.seed, Vector2.ClampMagnitude(new Vector2(wind.x, wind.y) / NitroGasSpeed, 0.55f));
                Graphics.DrawMesh(popMesh, Matrix4x4.TRS(mouth, aim, Vector3.one * fx.size), popMaterial, gameObject.layer, null, 0, popBlock,
                    UnityEngine.Rendering.ShadowCastingMode.Off, false);
            }
        }

        static void DressPop(MaterialPropertyBlock block, float strength, float t, float seed, Vector2 bend)
        {
            float length = Mathf.Lerp(0.5f, 1.4f, strength);
            block.SetFloat(PopAgeId, t);
            block.SetFloat(NitroSeedId, seed);
            block.SetVector(NitroBendId, bend);
            block.SetFloat(NitroLengthId, length);
            // the pictures are twice as long as wide
            block.SetFloat(NitroWidthId, length * 0.5f);
            block.SetFloat(NitroBrightnessId, Mathf.Lerp(0.8f, 1.15f, strength));
        }
    }
}
