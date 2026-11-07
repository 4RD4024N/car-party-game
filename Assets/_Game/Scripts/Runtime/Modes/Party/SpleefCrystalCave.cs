using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Kristal Mağara's ambient motion, for the eye only (nothing here touches a car, so each machine runs it on its own
    /// clock): the Crystal Heart turns and bobs, the crystals and the heart's light breathe, the river shimmers.
    /// </summary>
    public sealed class SpleefCrystalCave : MonoBehaviour
    {
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        const float TurnPerSecond = 9f;
        const float BobHeight = 0.7f;
        const float BobRate = 0.55f;

        Light heartLight;
        Material crystals, river;
        Color riverColor;
        float lightBase, glowBase;
        Vector3 rest;

        public void Configure(Light light, Material crystalMaterial, Material riverMaterial, Color riverGlow)
        {
            heartLight = light;
            crystals = crystalMaterial;
            river = riverMaterial;
            riverColor = riverGlow;
            lightBase = light ? light.intensity : 0f;
            glowBase = crystals && crystals.HasProperty(EmissionId) ? crystals.GetColor(EmissionId).r : 1f;
            rest = transform.position;
        }

        void Update()
        {
            float t = Time.time;
            transform.SetPositionAndRotation(rest + Vector3.up * (Mathf.Sin(t * BobRate) * BobHeight), Quaternion.Euler(0f, t * TurnPerSecond, 0f));
            float breath = 0.5f + 0.5f * Mathf.Sin(t * 0.9f);
            if (heartLight) heartLight.intensity = lightBase * (0.75f + 0.4f * breath);
            if (crystals) crystals.SetColor(EmissionId, Color.white * (glowBase * (0.8f + 0.4f * breath)));
            if (river) ArenaKit.SetGlow(river, riverColor, 0.62f + 0.16f * Mathf.Sin(t * 1.7f) + 0.06f * Mathf.Sin(t * 3.1f));
        }
    }
}
