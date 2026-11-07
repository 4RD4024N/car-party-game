using CarParty.Cars;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// SAVAŞ YARIŞI "Gelecek Şehri" (Map_Combat_Future): what moves. The maglev trains glide round their line in the west
    /// infield, behind the glass gallery alongside the tube; light hoops run down the tube; the halo over the park's spire
    /// turns; air taxis circle the city. None of it touches a car and each machine runs its own clock.
    /// <para>
    /// And the tube's reward: a car driving through it on its own machine (the host's for bots) gets the magnetic pull
    /// along it, a little over its top speed. The tube has no boxes and nowhere to dodge; the garden road round it is
    /// longer and has the boxes.
    /// </para>
    /// </summary>
    public class CombatFutureRig : MonoBehaviour
    {
        [SerializeField] Vector3 tubeA, tubeB;
        [SerializeField] Transform[] hoops = System.Array.Empty<Transform>();
        [SerializeField] Vector3[] maglevLine = System.Array.Empty<Vector3>();
        [SerializeField] Transform[] carriages = System.Array.Empty<Transform>();
        [SerializeField] Quaternion[] carriageTurn = System.Array.Empty<Quaternion>();
        [SerializeField] int carriagesPerTrain = 3;
        [SerializeField] Transform halo;
        [SerializeField] Transform[] pods = System.Array.Empty<Transform>();
        [SerializeField] Quaternion[] podTurn = System.Array.Empty<Quaternion>();
        [SerializeField] Vector3 podCentre;
        [SerializeField] float[] podRadius = System.Array.Empty<float>();

        const float TrainSpeed = 34f, CarriageGap = 20.8f;
        const float HoopSpeed = 58f;
        const float HaloDegrees = 9f;
        const float PodSpeed = 30f;
        // The pull (m/s2) against the car's own limiter, which brakes up to 8 m/s2 past top speed at 3 per m/s over it:
        // about 2 m/s over the top in the tube.
        const float TubePull = 6.5f;
        const float TubeHalfWidth = 8.5f, TubeHeight = 16f, TubeMinSpeed = 6f;

        float[] lineS = System.Array.Empty<float>();
        float lineLength;
        Vector3 tubeDir;
        float tubeLength;

        /// <summary>Editor (the map's builder): the parts and where they run.</summary>
        public void Configure(Vector3 tubeA, Vector3 tubeB, Transform[] hoops, Vector3[] maglevLine, Transform[] carriages, Quaternion[] carriageTurn, int carriagesPerTrain,
            Transform halo, Transform[] pods, Quaternion[] podTurn, Vector3 podCentre, float[] podRadius)
        {
            this.tubeA = tubeA;
            this.tubeB = tubeB;
            this.hoops = hoops;
            this.maglevLine = maglevLine;
            this.carriages = carriages;
            this.carriageTurn = carriageTurn;
            this.carriagesPerTrain = Mathf.Max(1, carriagesPerTrain);
            this.halo = halo;
            this.pods = pods;
            this.podTurn = podTurn;
            this.podCentre = podCentre;
            this.podRadius = podRadius;
        }

        void Awake()
        {
            int n = maglevLine.Length;
            lineS = new float[n + 1];
            for (int i = 0; i < n; i++) lineS[i + 1] = lineS[i] + Vector3.Distance(maglevLine[i], maglevLine[(i + 1) % n]);
            lineLength = n > 0 ? lineS[n] : 0f;
            Vector3 along = tubeB - tubeA;
            along.y = 0f;
            tubeLength = along.magnitude;
            tubeDir = tubeLength > 0.01f ? along / tubeLength : Vector3.zero;
        }

        Vector3 OnLine(float s)
        {
            s = Mathf.Repeat(s, lineLength);
            int lo = 0, hi = maglevLine.Length;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (lineS[mid] <= s) lo = mid;
                else hi = mid;
            }
            float seg = Mathf.Max(1e-4f, lineS[lo + 1] - lineS[lo]);
            return Vector3.Lerp(maglevLine[lo], maglevLine[(lo + 1) % maglevLine.Length], (s - lineS[lo]) / seg);
        }

        void Update()
        {
            float t = Time.time;
            MoveTrains(t);
            for (int i = 0; i < hoops.Length; i++)
            {
                if (!hoops[i] || tubeLength <= 0f) continue;
                float along = Mathf.Repeat(t * HoopSpeed + i * tubeLength / Mathf.Max(1, hoops.Length), tubeLength);
                Vector3 at = tubeA + tubeDir * along;
                hoops[i].position = new Vector3(at.x, hoops[i].position.y, at.z);
            }
            if (halo) halo.Rotate(Vector3.up, HaloDegrees * Time.deltaTime, Space.World);
            for (int i = 0; i < pods.Length && i < podRadius.Length && i < podTurn.Length; i++)
            {
                if (!pods[i]) continue;
                float r = Mathf.Max(1f, podRadius[i]);
                float dir = i % 2 == 0 ? 1f : -1f;
                float a = dir * t * PodSpeed / r + i * 1.7f;
                var offset = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                var ahead = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * dir;
                float y = pods[i].position.y;
                pods[i].position = new Vector3(podCentre.x + offset.x, y, podCentre.z + offset.z);
                pods[i].rotation = Quaternion.LookRotation(ahead, Vector3.up) * podTurn[i];
            }
        }

        void MoveTrains(float t)
        {
            if (lineLength <= 0f || carriagesPerTrain <= 0) return;
            int trains = Mathf.Max(1, carriages.Length / carriagesPerTrain);
            for (int i = 0; i < carriages.Length && i < carriageTurn.Length; i++)
            {
                if (!carriages[i]) continue;
                int train = i / carriagesPerTrain, carriage = i % carriagesPerTrain;
                float s = t * TrainSpeed + train * lineLength / trains - carriage * CarriageGap;
                Vector3 back = OnLine(s - 8f), front = OnLine(s + 8f);
                Vector3 ahead = front - back;
                if (ahead.sqrMagnitude < 0.01f) continue;
                carriages[i].SetPositionAndRotation((back + front) * 0.5f, Quaternion.LookRotation(ahead, Vector3.up) * carriageTurn[i]);
            }
        }

        void FixedUpdate()
        {
            if (tubeLength <= 0f) return;
            foreach (var car in CarController.All)
            {
                if (!car || !car.Simulate || !car.IsInWorld || !car.Body || car.Body.isKinematic) continue;
                Vector3 p = car.transform.position - tubeA;
                float along = p.x * tubeDir.x + p.z * tubeDir.z;
                if (along < 0f || along > tubeLength || p.y < -2f || p.y > TubeHeight) continue;
                Vector3 flat = new(p.x - tubeDir.x * along, 0f, p.z - tubeDir.z * along);
                if (flat.sqrMagnitude > TubeHalfWidth * TubeHalfWidth) continue;
                if (Vector3.Dot(car.Velocity, tubeDir) < TubeMinSpeed) continue;
                car.Body.AddForce(tubeDir * TubePull, ForceMode.Acceleration);
            }
        }
    }
}
