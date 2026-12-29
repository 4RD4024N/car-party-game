using CarParty.Audio;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>What a sumo map does to its players by itself (a crane's load, a train, sinking ground, water, fire). <see cref="SumoMode"/> starts it as an
    /// <see cref="ArenaHazard.Stage"/>; every machine plays it from that and the server's clock alone.</summary>
    public abstract class SumoStage : MonoBehaviour
    {
        public static SumoStage Here { get; private set; }

        /// <summary>The last one seen; it plays out here even after the next hazard has taken its place.</summary>
        protected ArenaHazard Now;
        double told;

        /// <summary>The next one as it would come from the way things stand; <paramref name="speed"/> above 1 in sudden death.</summary>
        public abstract ArenaHazard Next(float speed);

        /// <summary>The alarm, once per event.</summary>
        protected virtual void Announce() => SoundBank.PlayAt(SoundBank.Alarm, transform.position, 0.8f);

        protected virtual void OnEnable() => Here = this;

        protected virtual void OnDisable()
        {
            if (Here == this) Here = null;
        }

        /// <summary>True while there is one to play: <paramref name="t"/> s from its strike, below 0 while it warns.</summary>
        protected bool Playing(out float t)
        {
            t = 0f;
            var net = PartyModeNet.Instance;
            if (!net || !net.IsSpawned) return false;
            if (net.Hazard.Kind == ArenaHazard.Stage) Now = net.Hazard;
            if (Now.Kind != ArenaHazard.Stage) return false;
            t = (float)(net.ServerNow - Now.StartsAt);
            // the round broke off in the middle of it
            var gm = GameManager.Instance;
            if (gm && gm.State != GameState.Playing && t < Now.Duration)
            {
                Now = default;
                return false;
            }
            if (told != Now.StartsAt && t < 0f)
            {
                told = Now.StartsAt;
                Announce();
            }
            return true;
        }

        protected static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        /// <summary>A few of <paramref name="count"/> things as bits, never the same one twice.</summary>
        protected static int Pick(int count, int few)
        {
            int mask = 0;
            for (int left = Mathf.Min(few, count); left > 0;)
            {
                int bit = 1 << Random.Range(0, count);
                if ((mask & bit) != 0) continue;
                mask |= bit;
                left--;
            }
            return mask;
        }

        /// <summary>A red lane or patch on the floor (CarParty/Fx Marker), <paramref name="size"/> across and along.</summary>
        protected GameObject Lane(Vector3 middle, Quaternion turn, Vector2 size, out Material look)
        {
            var drawn = Shader.Find("CarParty/Fx Marker");
            if (drawn && drawn.isSupported)
            {
                look = new Material(drawn) { name = "StageLane" };
                look.SetFloat("_Path", 1f);
                look.SetVector("_Size", new Vector4(size.x, size.y, 0f, 0f));
                look.SetFloat("_Spin", 1.1f);
            }
            else look = new Material(ArenaKit.Fade(Color.red));
            var lane = ArenaKit.Box(null, "StageLane", middle + Vector3.up * 0.07f, new Vector3(size.x, 0.02f, size.y), Color.red, turn, collider: false);
            lane.GetComponent<Renderer>().sharedMaterial = look;
            return lane;
        }

        protected static void Pulse(Material look, float due)
        {
            if (!look) return;
            ArenaKit.SetColor(look, new Color(1f, 0.15f, 0.08f, 0.3f + 0.3f * Mathf.PingPong(Time.time * Mathf.Lerp(2f, 6f, due), 1f)));
            if (look.HasProperty("_Fill")) look.SetFloat("_Fill", due * due);
        }
    }
}
