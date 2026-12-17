using System;
using UnityEngine;

namespace CarParty.Cars
{
    public enum KitSlot { Spoiler, Front, Skirts, Topper, RimStyle, Tyre, Neon }

    /// <summary>
    /// The garage's add-ons: body parts, aerial topper, rim model, tyre and underglow. Each slot holds -1 (none, or the
    /// model's own rims and tyres) or an index; packed four bits a slot (index + 1) so it travels as one int.
    /// </summary>
    [Serializable]
    public struct CarKit : IEquatable<CarKit>
    {
        public const int SlotCount = 7;

        // spoiler: lip, ducktail, GT wing, rally wing; front: splitter, bull bar; skirts: skirts, side steps
        public const int SpoilerCount = 4, FrontCount = 2, SkirtCount = 2;
        // garage order
        public static readonly string[] TopperIds = { "ball", "star", "heart", "duck", "flag", "dice" };
        // five-spoke, multi-spoke, mesh, deep dish, steel, turbine, aero disc
        public const int RimStyleCount = 7;
        // road, whitewall, off-road, slick, red line
        public const int TyreCount = 5;

        public static readonly Color[] NeonColors =
        {
            new(1.00f, 0.18f, 0.62f), // pink
            new(0.62f, 0.22f, 1.00f), // purple
            new(0.16f, 0.38f, 1.00f), // blue
            new(0.10f, 0.92f, 1.00f), // cyan
            new(0.18f, 1.00f, 0.32f), // green
            new(1.00f, 0.90f, 0.12f), // yellow
            new(1.00f, 0.46f, 0.06f), // orange
            new(1.00f, 0.10f, 0.08f), // red
            new(0.92f, 0.94f, 1.00f), // white
        };

        public static int Count(KitSlot slot) => slot switch
        {
            KitSlot.Spoiler => SpoilerCount,
            KitSlot.Front => FrontCount,
            KitSlot.Skirts => SkirtCount,
            KitSlot.Topper => TopperIds.Length,
            KitSlot.RimStyle => RimStyleCount,
            KitSlot.Tyre => TyreCount,
            _ => NeonColors.Length,
        };

        [SerializeField] int packed;

        public CarKit(int packed) => this.packed = Clean(packed);

        public int Packed => packed;
        public bool IsEmpty => packed == 0;

        public int this[KitSlot slot]
        {
            get => ((packed >> ((int)slot * 4)) & 0xF) - 1;
            set
            {
                int shift = (int)slot * 4;
                int v = value >= 0 && value < Count(slot) ? value + 1 : 0;
                packed = (packed & ~(0xF << shift)) | (v << shift);
            }
        }

        public CarKit With(KitSlot slot, int value)
        {
            var copy = this;
            copy[slot] = value;
            return copy;
        }

        public int Spoiler => this[KitSlot.Spoiler];
        public int Front => this[KitSlot.Front];
        public int Skirts => this[KitSlot.Skirts];
        public int Topper => this[KitSlot.Topper];
        public int RimStyle => this[KitSlot.RimStyle];
        public int Tyre => this[KitSlot.Tyre];
        public int Neon => this[KitSlot.Neon];

        /// <summary>Whether the wheels differ from the model's own.</summary>
        public bool ChangesWheels => RimStyle >= 0 || Tyre >= 0;

        /// <summary>Drops out-of-range slots and unused bits (a value from an older or newer build, or a forged one).</summary>
        public static int Clean(int raw)
        {
            int clean = 0;
            for (int s = 0; s < SlotCount; s++)
            {
                int v = (raw >> (s * 4)) & 0xF;
                if (v > 0 && v <= Count((KitSlot)s)) clean |= v << (s * 4);
            }
            return clean;
        }

        public static string SlotKey(KitSlot slot) => "kit." + slot.ToString().ToLowerInvariant();

        /// <summary>Shown name of a slot's choice; -1 is "none" (or "original" for rims and tyres).</summary>
        public static string ChoiceName(KitSlot slot, int index) =>
            Localization.Loc.T(index < 0 ? SlotKey(slot) + ".none" : SlotKey(slot) + "." + index);

        public bool Equals(CarKit other) => packed == other.packed;
        public override bool Equals(object obj) => obj is CarKit other && Equals(other);
        public override int GetHashCode() => packed;
        public static bool operator ==(CarKit a, CarKit b) => a.packed == b.packed;
        public static bool operator !=(CarKit a, CarKit b) => a.packed != b.packed;
    }
}
