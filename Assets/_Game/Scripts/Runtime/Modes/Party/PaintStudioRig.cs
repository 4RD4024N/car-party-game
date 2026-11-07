using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The Ressam Atölyesi's slow life: the giant brush swaying in front of the picture and the ceiling fan turning. Both
    /// only to look at (nothing here touches a car), so each machine runs them on its own clock. Also lets go of the
    /// arena's own see-through materials when the arena goes.
    /// </summary>
    public class PaintStudioRig : MonoBehaviour
    {
        const float BrushSwing = 13f, BrushRate = 0.7f, FanRate = 38f;

        Transform brush, fan;
        Quaternion brushRest;
        readonly List<Material> materials = new();

        public void Brush(Transform pivot)
        {
            brush = pivot;
            brushRest = pivot.localRotation;
        }

        public void Fan(Transform hub) => fan = hub;

        public void Own(Material material) => materials.Add(material);

        void Update()
        {
            // Strokes across the picture, pausing a little at each end.
            if (brush)
            {
                float stroke = Mathf.Sin(Time.time * BrushRate);
                stroke = Mathf.Sign(stroke) * Mathf.Pow(Mathf.Abs(stroke), 0.7f);
                brush.localRotation = brushRest * Quaternion.Euler(0f, 0f, stroke * BrushSwing);
            }
            if (fan) fan.Rotate(0f, FanRate * Time.deltaTime, 0f, Space.World);
        }

        void OnDestroy()
        {
            foreach (var material in materials)
                if (material) Destroy(material);
        }
    }
}
