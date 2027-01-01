using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>One of the green ones up on the crater's rim: its head follows whoever looks, and now and then it waves.</summary>
    public class RimVisitor : MonoBehaviour
    {
        [SerializeField] Transform head, arm;
        [SerializeField] float waveEvery = 14f, waveFor = 3.2f, phase;
        Quaternion headRest, armRest;
        Transform lens;

        public void Configure(Transform head, Transform arm, float waveEvery, float phase) => (this.head, this.arm, this.waveEvery, this.phase) = (head, arm, waveEvery, phase);

        void Awake()
        {
            if (head) headRest = head.localRotation;
            if (arm) armRest = arm.localRotation;
        }

        void Update()
        {
            if (!lens && Camera.main) lens = Camera.main.transform;
            float t = Time.time + phase;
            if (head)
            {
                var want = headRest;
                if (lens)
                {
                    Vector3 way = transform.InverseTransformDirection(lens.position - head.position);
                    float turn = Mathf.Clamp(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, -75f, 75f);
                    float nod = Mathf.Clamp(-Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg, -25f, 40f);
                    want = Quaternion.Euler(nod, turn, 7f * Mathf.Sin(t * 0.7f)) * headRest;
                }
                head.localRotation = Quaternion.Slerp(head.localRotation, want, 1f - Mathf.Exp(-3f * Time.deltaTime));
            }
            if (!arm || waveEvery <= 0f) return;
            float into = Mathf.Repeat(t, waveEvery), up = Mathf.SmoothStep(0f, 1f, into / 0.4f) * Mathf.SmoothStep(0f, 1f, (waveFor - into) / 0.5f);
            arm.localRotation = armRest * Quaternion.Euler(0f, 0f, up * (135f + 24f * Mathf.Sin(t * 9f)));
        }
    }
}
