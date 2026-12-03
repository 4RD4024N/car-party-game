using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Trackside crowd: each child person jumps up and down now and then, in its own time.</summary>
    public class PortCheer : MonoBehaviour
    {
        Transform[] people;
        Vector3[] basePositions;
        Quaternion[] baseRotations;

        void Awake()
        {
            int n = transform.childCount;
            people = new Transform[n];
            basePositions = new Vector3[n];
            baseRotations = new Quaternion[n];
            for (int i = 0; i < n; i++)
            {
                people[i] = transform.GetChild(i);
                basePositions[i] = people[i].localPosition;
                baseRotations[i] = people[i].localRotation;
            }
        }

        void Update()
        {
            float t = PortClock.Now;
            for (int i = 0; i < people.Length; i++)
            {
                float seed = i * 1.618f;
                // excited in bursts, then still
                float mood = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sin(t * 0.35f + seed * 2.3f) * 2f));
                float hop = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * (7f + seed % 2f) + seed)), 2f) * 0.32f * mood;
                float turn = Mathf.Sin(t * 1.3f + seed) * 12f * mood;
                people[i].SetLocalPositionAndRotation(basePositions[i] + Vector3.up * hop, baseRotations[i] * Quaternion.Euler(0f, turn, 0f));
            }
        }
    }
}
