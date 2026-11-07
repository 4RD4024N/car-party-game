using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Dev Yapboz's lamp, alive: the light trembles a little, the pull chain sways, moths go round under the shade.
    /// Looks only, on each machine's own clock.
    /// </summary>
    public sealed class SpleefPuzzleLampMotion : MonoBehaviour
    {
        const float Tremble = 0.035f;
        const float SwayDegrees = 7f;
        const float OrbitRadius = 34f;

        Light lamp;
        Transform chain;
        Transform[] moths;
        Vector3 orbitAt;
        float brightness;
        Vector3[] wings;

        public void Init(Light light, Transform pullChain, Transform[] mothShapes, Vector3 orbitCentre)
        {
            lamp = light;
            chain = pullChain;
            moths = mothShapes;
            orbitAt = orbitCentre;
            brightness = light.intensity;
            wings = new Vector3[moths.Length];
            for (int i = 0; i < moths.Length; i++) wings[i] = moths[i].localScale;
        }

        void Update()
        {
            if (!lamp) return;
            float t = Time.time;
            lamp.intensity = brightness * (1f + Tremble * Mathf.Sin(t * 1.7f) + Tremble * 0.4f * Mathf.Sin(t * 11.3f));
            chain.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.67f) * SwayDegrees * 0.4f, 0f, Mathf.Sin(t * 0.9f) * SwayDegrees);
            for (int i = 0; i < moths.Length; i++)
            {
                float phase = i * 2.1f, speed = 0.9f + i * 0.17f;
                float a = t * speed + phase, r = OrbitRadius * (0.7f + 0.3f * Mathf.Sin(t * 0.4f + phase));
                moths[i].position = orbitAt + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(t * 1.9f + phase) * 7f, Mathf.Sin(a) * r);
                moths[i].rotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                var wing = wings[i];
                wing.x *= Mathf.Lerp(0.35f, 1f, Mathf.Abs(Mathf.Sin(t * 19f + phase)));
                moths[i].localScale = wing;
            }
        }
    }
}
