using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A snail crawling to and fro between two points, turning round slowly at each end, its body stretching as it goes.
    /// Its place comes from the server's clock (the same on every machine, nothing synced). On the road it has a round
    /// shell to bump into (a car glances off it) and moves through its Rigidbody.
    /// </summary>
    public class StuntGardenSnail : MonoBehaviour
    {
        const float TurnSeconds = 2.5f;

        Vector3 from, to;
        float crawl, startPhase, journey;
        Quaternion headingOut, headingBack;
        Transform visual;
        Vector3 visualScale;
        Rigidbody body;

        /// <summary>
        /// Between <paramref name="a"/> and <paramref name="b"/> at <paramref name="speed"/> m/s. The object's
        /// <paramref name="look"/> child is the model, its foot at this object's origin.
        /// </summary>
        public void Configure(Vector3 a, Vector3 b, float speed, float phase, Transform look, bool solid, float shellRadius)
        {
            from = a;
            to = b;
            crawl = Mathf.Max(0.01f, speed);
            journey = Vector3.Distance(a, b) / crawl;
            startPhase = phase;
            visual = look;
            visualScale = look ? look.localScale : Vector3.one;
            Vector3 along = b - a;
            along.y = 0f;
            headingOut = Quaternion.LookRotation(along.normalized);
            headingBack = Quaternion.LookRotation(-along.normalized);
            transform.SetPositionAndRotation(a, headingOut);
            Fx.SurfaceLibrary.AttachToObject(gameObject); // the shell's surface moves with it
            if (!solid) return;
            var shell = gameObject.AddComponent<SphereCollider>();
            shell.center = new Vector3(0f, shellRadius, -0.1f * shellRadius);
            shell.radius = shellRadius;
            body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        void FixedUpdate()
        {
            if (!body) return;
            Place(FixedClock(), out Vector3 p, out Quaternion r);
            body.MovePosition(p);
            body.MoveRotation(r);
        }

        void Update()
        {
            if (journey <= 0f) return;
            double time = Clock();
            if (!body)
            {
                Place(time, out Vector3 p, out Quaternion r);
                transform.SetPositionAndRotation(p, r);
            }
            if (!visual) return;
            float stretch = Mathf.Sin((float)(time * 2.2));
            visual.localScale = new Vector3(visualScale.x * (1f - 0.02f * stretch), visualScale.y * (1f - 0.03f * stretch), visualScale.z * (1f + 0.05f * stretch));
        }

        void Place(double time, out Vector3 position, out Quaternion rotation)
        {
            // A round trip: crawl out, turn, crawl back, turn.
            double cycle = 2.0 * (journey + TurnSeconds);
            float t = (float)((time / cycle + startPhase) % 1.0) * (float)cycle;
            if (t < journey)
            {
                position = Vector3.Lerp(from, to, t / journey);
                rotation = headingOut;
            }
            else if (t < journey + TurnSeconds)
            {
                position = to;
                rotation = Quaternion.Slerp(headingOut, headingBack, Mathf.SmoothStep(0f, 1f, (t - journey) / TurnSeconds));
            }
            else if (t < 2f * journey + TurnSeconds)
            {
                position = Vector3.Lerp(to, from, (t - journey - TurnSeconds) / journey);
                rotation = headingBack;
            }
            else
            {
                position = from;
                rotation = Quaternion.Slerp(headingBack, headingOut, Mathf.SmoothStep(0f, 1f, (t - 2f * journey - TurnSeconds) / TurnSeconds));
            }
        }

        static double Clock()
        {
            var network = NetworkManager.Singleton;
            return network && network.IsListening ? network.ServerTime.Time : Time.timeAsDouble;
        }

        static double FixedClock()
        {
            var network = NetworkManager.Singleton;
            return network && network.IsListening ? network.ServerTime.FixedTime : Time.fixedTimeAsDouble;
        }
    }
}
