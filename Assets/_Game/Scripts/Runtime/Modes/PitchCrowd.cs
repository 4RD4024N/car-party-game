using CarParty.Audio;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The stands at a football round: a murmur that grows as the ball nears a goal, a shout at a hard shot, a long "aah" off the woodwork and a roar
    /// at a goal. Every machine hears its own, from where the ball is seen to go; the people in the stands get up with it (Race Crowd's _CrowdRoused).</summary>
    public sealed class PitchCrowd : MonoBehaviour
    {
        // in the pitch's own metres
        const float ShotJump = 6f, ShotSpeed = 13f, ShotFull = 30f, Window = 0.25f;
        const float WoodSpeed = 6.5f, WoodBeside = 2.4f, MissBeside = 6f;
        const float BedQuiet = 0.1f, BedRoused = 0.34f;
        static readonly int RousedId = Shader.PropertyToID("_CrowdRoused");

        AudioSource bed, voice;
        Vector3 lastAt, lastVelocity;
        float roused, shoutAt, aahAt, quietUntil;
        float low = float.MaxValue, lowAt;
        bool seen;

        /// <summary>The crowd of this mode, made the first time.</summary>
        public static PitchCrowd Of(Component mode) => mode.TryGetComponent(out PitchCrowd crowd) ? crowd : mode.gameObject.AddComponent<PitchCrowd>();

        AudioSource Source(bool loop, int priority)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.loop = loop;
            s.priority = priority;
            return s;
        }

        /// <summary>A goal went in.</summary>
        public void Goal()
        {
            Say(SoundBank.CrowdGoal, 0.85f);
            roused = 1.6f;
            // the ball's trip back to the middle is no shot
            quietUntil = Time.time + 2.5f;
            seen = false;
        }

        /// <summary>A frame of play. <paramref name="at"/> and <paramref name="velocity"/>: the ball's, in the pitch's frame (x toward the goals).</summary>
        public void Watch(Vector3 at, Vector3 velocity, float goalLine, float goalHalfWidth, float goalHeight)
        {
            float now = Time.time, speed = velocity.magnitude;
            if (!seen || (at - lastAt).sqrMagnitude > 64f)
            {
                seen = true;
                (lastAt, lastVelocity, low, lowAt) = (at, velocity, speed, now);
            }
            if (now > quietUntil)
            {
                if (speed < low || now - lowAt > Window) (low, lowAt) = (speed, now);
                bool shot = speed > ShotSpeed && speed - low > ShotJump;
                if (shot && now > shoutAt)
                {
                    // one struck at a goal lifts them more than one struck anywhere
                    float toward = Mathf.Clamp01(Mathf.Abs(velocity.x) / speed) * Mathf.InverseLerp(0f, goalLine * 0.6f, at.x * Mathf.Sign(velocity.x));
                    float much = Mathf.InverseLerp(ShotSpeed - 4f, ShotFull, speed) * (0.7f + 0.3f * toward);
                    Say(SoundBank.CrowdRise, 0.28f + 0.45f * much);
                    roused = Mathf.Max(roused, 0.5f + 0.6f * much);
                    (shoutAt, low, lowAt) = (now + 1.3f, speed, now);
                }
                if (now > aahAt && OffTheGoal(at, velocity, goalLine, goalHalfWidth, goalHeight, out bool wood))
                {
                    Say(SoundBank.CrowdAah, wood ? 0.85f : 0.45f);
                    roused = Mathf.Max(roused, wood ? 1.1f : 0.7f);
                    aahAt = shoutAt = now + 1.8f;
                }
            }
            // the closer to a goal and the faster on its way, the louder they get
            float near = Mathf.InverseLerp(goalLine * 0.35f, goalLine * 0.95f, Mathf.Abs(at.x)) * Mathf.InverseLerp(goalHalfWidth * 3.5f, goalHalfWidth, Mathf.Abs(at.z));
            roused = Mathf.Max(roused, near * (0.25f + 0.35f * Mathf.InverseLerp(4f, 20f, velocity.x * Mathf.Sign(at.x))));
            (lastAt, lastVelocity) = (at, velocity);
        }

        /// <summary>The ball flew at the goal and came back off its frame (<paramref name="wood"/>) or off the wall right by it.</summary>
        bool OffTheGoal(Vector3 at, Vector3 velocity, float goalLine, float goalHalfWidth, float goalHeight, out bool wood)
        {
            wood = false;
            float side = Mathf.Sign(lastAt.x), before = lastVelocity.x * side, after = velocity.x * side;
            if (before < WoodSpeed || after > before * 0.35f) return false;
            float x = Mathf.Abs(lastAt.x);
            if (x < goalLine - 4f || x > goalLine + 1.2f) return false;
            float beside = Mathf.Abs(lastAt.z) - goalHalfWidth, above = lastAt.y - goalHeight;
            // well inside the mouth it was a car that stopped it: a save, and they groan at that too, only less
            bool frame = Mathf.Max(beside, above) > -2.2f;
            wood = frame && beside < WoodBeside && above < WoodBeside;
            return wood || (beside < MissBeside && above < MissBeside);
        }

        void Say(AudioClip clip, float volume)
        {
            if (!clip) return;
            if (!voice) voice = Source(false, 90);
            voice.pitch = SoundBank.PitchOf(clip, 0.95f, 1.05f);
            voice.PlayOneShot(clip, volume * GameSettings.EffectsVolume);
        }

        /// <summary>Called every frame the mode lives; off between rounds.</summary>
        public void Breathe(bool playing)
        {
            float dt = Time.deltaTime;
            roused = Mathf.MoveTowards(roused, 0f, dt * (roused > 1f ? 0.25f : 0.42f));
            if (!playing) seen = false;
            if (playing && !bed)
            {
                bed = Source(true, 170);
                bed.clip = SoundBank.CrowdBed;
                bed.volume = 0f;
            }
            if (!bed || !bed.clip) return;
            float want = playing ? Mathf.Lerp(BedQuiet, BedRoused, Mathf.Clamp01(roused)) * GameSettings.EffectsVolume : 0f;
            bed.volume = Mathf.MoveTowards(bed.volume, want, dt * (want > bed.volume ? 0.5f : 0.16f));
            bed.pitch = 1f + 0.05f * Mathf.Clamp01(roused);
            if (bed.volume > 0.001f && !bed.isPlaying)
            {
                bed.time = Random.value * bed.clip.length * 0.9f;
                bed.Play();
            }
            else if (bed.volume <= 0.001f && bed.isPlaying && !playing) bed.Stop();
            Shader.SetGlobalFloat(RousedId, Mathf.Clamp01(roused));
        }

        void OnDisable()
        {
            if (bed) bed.Stop();
            Shader.SetGlobalFloat(RousedId, 0f);
        }
    }
}
