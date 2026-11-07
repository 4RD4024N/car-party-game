using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The disco's beat (looks only, on every machine): the DJ bobbing with one fist pumping, the equaliser bars before
    /// the LED wall, the neon of the seams and the rim kicking. From the reveal on the bars take the colour of the picked
    /// number. Added by the arena builder under the arena's root, gone with it.
    /// </summary>
    public class NumberDiamondRig : MonoBehaviour
    {
        const float BeatsPerSecond = 124f / 60f;

        Transform dj, arm;
        Vector3 djStart;
        Quaternion djTurn;
        Transform[] bars;
        float barBase; // the bars' feet, world height
        Material[] barMaterials;
        Color[] barColours;
        Material neonA, neonB;
        Color colourA, colourB;
        Mesh ownedMesh;
        Color[] numberColours;

        public void Init(Transform djRoot, Transform djArm, Transform[] eqBars, float eqBase, Material[] eqMaterials, Color[] eqColours,
            Material firstNeon, Color firstColour, Material secondNeon, Color secondColour, Mesh meshToFree, Color[] pickColours)
        {
            dj = djRoot;
            arm = djArm;
            djStart = djRoot.position;
            djTurn = djRoot.rotation;
            bars = eqBars;
            barBase = eqBase;
            barMaterials = eqMaterials;
            barColours = eqColours;
            neonA = firstNeon;
            colourA = firstColour;
            neonB = secondNeon;
            colourB = secondColour;
            ownedMesh = meshToFree;
            numberColours = pickColours;
        }

        void Update()
        {
            if (bars == null) return;
            float beat = Time.time * BeatsPerSecond;
            float kick = 1f - Mathf.Repeat(beat, 1f);
            kick = kick * kick * kick;

            if (dj)
            {
                float bounce = Mathf.Abs(Mathf.Sin(beat * Mathf.PI));
                dj.SetPositionAndRotation(djStart + Vector3.up * (bounce * 0.12f),
                    djTurn * Quaternion.Euler(0f, Mathf.Sin(beat * Mathf.PI * 0.25f) * 14f, Mathf.Sin(beat * Mathf.PI * 0.5f) * 3f));
            }
            if (arm) arm.localRotation = Quaternion.Euler(30f + Mathf.Abs(Mathf.Sin(beat * Mathf.PI * 0.5f)) * 34f, 0f, -18f);

            for (int i = 0; i < bars.Length; i++)
            {
                var bar = bars[i];
                if (!bar) continue;
                float level = 0.5f + 0.5f * Mathf.Sin(beat * Mathf.PI * (0.5f + (i % 3) * 0.25f) + i * 1.3f);
                float height = 1f + (level * 0.75f + kick * 0.25f) * (6f + 3f * Mathf.Abs(Mathf.Sin(i * 0.9f)));
                Vector3 scale = bar.localScale;
                scale.y = height;
                bar.localScale = scale;
                Vector3 at = bar.position;
                at.y = barBase + height * 0.5f;
                bar.position = at;
            }

            float glow = 1.6f + 2.2f * kick;
            if (neonA) ArenaKit.SetGlow(neonA, colourA, glow);
            if (neonB) ArenaKit.SetGlow(neonB, colourB, glow);

            var net = PartyModeNet.Instance;
            bool shown = net && net.IsSpawned && net.Phase is NumberFloorMode.Reveal or NumberFloorMode.Vanish;
            Color picked = shown ? numberColours[Mathf.Clamp(net.Pick, 1, numberColours.Length - 1)] : Color.white;
            for (int i = 0; i < barMaterials.Length; i++)
                if (barMaterials[i]) ArenaKit.SetGlow(barMaterials[i], shown ? picked : barColours[i], 1.8f + 1.4f * kick);
        }

        void OnDestroy()
        {
            if (ownedMesh) Destroy(ownedMesh);
        }
    }
}
