using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// A crowd at the drift port's trackside: each of its people (the children) now and then gets excited and jumps up
    /// and down, turning about a little - each in their own time.
    /// </summary>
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
                // Excited in bursts, then still for a while.
                float mood = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sin(t * 0.35f + seed * 2.3f) * 2f));
                float hop = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * (7f + seed % 2f) + seed)), 2f) * 0.32f * mood;
                float turn = Mathf.Sin(t * 1.3f + seed) * 12f * mood;
                people[i].SetLocalPositionAndRotation(basePositions[i] + Vector3.up * hop, baseRotations[i] * Quaternion.Euler(0f, turn, 0f));
            }
        }
    }
}
