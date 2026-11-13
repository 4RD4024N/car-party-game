using System;
using CarParty.Audio;
using UnityEngine;

namespace CarParty.Impact
{
    /// <summary>
    /// What each material sounds like when hit (docs/IMPACT_PLAN.md section 5): its own sound (synthesised, or clips
    /// when any are given), a harder layer for a hard hit (wood splitting, grit), and how much of the car's own body
    /// (<see cref="SoundBank.ImpactLayers"/>) comes with it. Loaded from Resources/ImpactSoundSet when there is one,
    /// else the defaults below.
    /// </summary>
    [CreateAssetMenu(menuName = "Car Party/Impact Sound Set", fileName = "ImpactSoundSet")]
    public class ImpactSoundSet : ScriptableObject
    {
        [Serializable]
        public struct Row
        {
            public ImpactSurface surface;
            [Tooltip("No sound of its own: the car's body layers alone (another car).")]
            public bool bodyOnly;
            [Tooltip("The synthesised sound, used when no clips are given.")]
            public ImpactSound sound;
            [Tooltip("Recorded takes; any number (one picked each time, never the same twice running). Empty: synthesised.")]
            public AudioClip[] clips;
            public bool hasHard;
            public ImpactSound hardSound;
            public AudioClip[] hardClips;
            [Tooltip("Closing speed (m/s) from which the hard layer comes in.")]
            public float hardFrom;
            [Range(0f, 1.5f)] public float volume;
        }

        [SerializeField] Row[] rows = Defaults();

        static ImpactSoundSet current;

        public static ImpactSoundSet Current
        {
            get
            {
                if (current) return current;
                current = Resources.Load<ImpactSoundSet>("ImpactSoundSet");
                if (!current)
                {
                    current = CreateInstance<ImpactSoundSet>();
                    current.hideFlags = HideFlags.HideAndDontSave;
                }
                return current;
            }
        }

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
            new Row { surface = ImpactSurface.MetalCar, bodyOnly = true, volume = 1f },
            new Row { surface = ImpactSurface.MetalBarrier, sound = ImpactSound.Metal, volume = 0.7f },
            new Row { surface = ImpactSurface.Concrete, sound = ImpactSound.Concrete, hasHard = true, hardSound = ImpactSound.Gravel, hardFrom = 10f, volume = 0.95f },
            new Row { surface = ImpactSurface.Wood, sound = ImpactSound.Wood, hasHard = true, hardSound = ImpactSound.WoodCrack, hardFrom = 9f, volume = 0.9f },
            new Row { surface = ImpactSurface.Plastic, sound = ImpactSound.Plastic, volume = 0.8f },
            new Row { surface = ImpactSurface.Rubber, sound = ImpactSound.Rubber, volume = 0.95f },
            new Row { surface = ImpactSurface.Soft, sound = ImpactSound.Soft, volume = 0.9f },
            new Row { surface = ImpactSurface.Glass, sound = ImpactSound.Glass, volume = 0.75f },
        };
    }
}
