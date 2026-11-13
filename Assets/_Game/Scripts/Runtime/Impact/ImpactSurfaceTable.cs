using System;
using UnityEngine;

namespace CarParty.Impact
{
    /// <summary>
    /// One row of numbers per material (docs/IMPACT_PLAN.md section 4): how much a hit on it dents the car, the colour
    /// of the scrape it leaves, how far its hits are heard. Loaded from Resources/ImpactSurfaceTable when there is one,
    /// else the defaults below.
    /// </summary>
    [CreateAssetMenu(menuName = "Car Party/Impact Surface Table", fileName = "ImpactSurfaceTable")]
    public class ImpactSurfaceTable : ScriptableObject
    {
        [Serializable]
        public struct Row
        {
            public ImpactSurface surface;
            [Tooltip("Dent depth multiplier: 1 a full dent, 0 none.")]
            [Range(0f, 1f)] public float dentScale;
            [Tooltip("The scrape it leaves on the paint (alpha 0: none). A car leaves its own paint instead.")]
            public Color scratchColor;
            [Tooltip("Distance (m) at which its hits fade out.")]
            public float hearDistance;
        }

        [SerializeField] Row[] rows = Defaults();

        static ImpactSurfaceTable current;

        /// <summary>The table in use: Resources/ImpactSurfaceTable, else the defaults.</summary>
        public static ImpactSurfaceTable Current
        {
            get
            {
                if (current) return current;
                current = Resources.Load<ImpactSurfaceTable>("ImpactSurfaceTable");
                if (!current)
                {
                    current = CreateInstance<ImpactSurfaceTable>();
                    current.hideFlags = HideFlags.HideAndDontSave;
                }
                return current;
            }
        }

        /// <summary>The row of <paramref name="surface"/> (the default row when the table has none).</summary>
        public Row this[ImpactSurface surface]
        {
            get
            {
                if (rows != null)
                    foreach (var row in rows)
                        if (row.surface == surface) return row;
                foreach (var row in Defaults())
                    if (row.surface == surface) return row;
                return Defaults()[(int)ImpactSurface.Concrete];
            }
        }

        public static Row[] Defaults() => new[]
        {
            new Row { surface = ImpactSurface.MetalCar, dentScale = 1f, scratchColor = new Color(0f, 0f, 0f, 0f), hearDistance = 90f },
            new Row { surface = ImpactSurface.MetalBarrier, dentScale = 1f, scratchColor = new Color(0.75f, 0.76f, 0.78f, 1f), hearDistance = 90f },
            new Row { surface = ImpactSurface.Concrete, dentScale = 1f, scratchColor = new Color(0.82f, 0.8f, 0.76f, 1f), hearDistance = 70f },
            new Row { surface = ImpactSurface.Wood, dentScale = 0.6f, scratchColor = new Color(0.72f, 0.56f, 0.38f, 1f), hearDistance = 50f },
            new Row { surface = ImpactSurface.Plastic, dentScale = 0.15f, scratchColor = new Color(1f, 0.45f, 0.1f, 1f), hearDistance = 30f },
            new Row { surface = ImpactSurface.Rubber, dentScale = 0.3f, scratchColor = new Color(0.08f, 0.08f, 0.08f, 1f), hearDistance = 35f },
            new Row { surface = ImpactSurface.Soft, dentScale = 0.1f, scratchColor = new Color(0f, 0f, 0f, 0f), hearDistance = 25f },
            new Row { surface = ImpactSurface.Glass, dentScale = 0.5f, scratchColor = new Color(0f, 0f, 0f, 0f), hearDistance = 60f },
        };
    }
}
