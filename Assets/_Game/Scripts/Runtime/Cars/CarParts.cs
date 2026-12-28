using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Where a modelled part goes on a car. New ones go at the end.</summary>
    public enum CarPartSlot
    {
        BumperFront, Lip, Bonnet, Grille, Headlamps, Skirts, Fenders, Mirrors, Spoiler, BumperRear, Taillamps, Exhaust, Roof, Body, Engine,
    }

    /// <summary>The garage pin a slot is changed from.</summary>
    public enum CarPartArea { Front, Side, Rear, Engine }

    /// <summary>What feeds the engine, by the part in its slot: heard (CarAudio) and seen, never felt.</summary>
    public enum Induction { Stock, Turbo, Supercharger }

    /// <summary>One modelled part of one car: Art/RealCars/&lt;car&gt;/parts/&lt;id&gt;.fbx. Found and listed by PrototypeBuilder.</summary>
    [Serializable]
    public class CarPart
    {
        [Tooltip("The file's name: <slot>-<variant>. Saved and sent by name, so parts may be added or reordered freely.")]
        public string id;
        public CarPartSlot slot;
        public GameObject model;
        [Tooltip("Slots this part leaves no room for (empties named Without_<slot> in its file).")]
        public CarPartSlot[] without = Array.Empty<CarPartSlot>();

        /// <summary>Name start of those empties.</summary>
        public const string WithoutName = "Without_";

        /// <summary>Shown name: "part.&lt;slot&gt;.&lt;variant&gt;" in the tables, else the variant as it is written.</summary>
        public string ShownName
        {
            get
            {
                string key = "part." + id.Replace('-', '.');
                if (Localization.Loc.Has(key)) return Localization.Loc.T(key);
                string variant = id.Substring(id.IndexOf('-') + 1).Replace('-', ' ');
                return variant.Length > 0 ? char.ToUpperInvariant(variant[0]) + variant.Substring(1) : id;
            }
        }
    }

    /// <summary>The one list of slots: the name files use, and the garage pin. A new slot is a line here, an enum value and its
    /// "part.&lt;name&gt;" text.</summary>
    public static class CarPartSlots
    {
        static readonly (CarPartSlot slot, string name, CarPartArea area)[] Table =
        {
            (CarPartSlot.BumperFront, "bumper_front", CarPartArea.Front),
            (CarPartSlot.Lip, "lip", CarPartArea.Front),
            (CarPartSlot.Bonnet, "bonnet", CarPartArea.Front),
            (CarPartSlot.Grille, "grille", CarPartArea.Front),
            (CarPartSlot.Headlamps, "headlamps", CarPartArea.Front),
            (CarPartSlot.Skirts, "skirts", CarPartArea.Side),
            (CarPartSlot.Fenders, "fenders", CarPartArea.Side),
            (CarPartSlot.Mirrors, "mirrors", CarPartArea.Side),
            (CarPartSlot.Spoiler, "spoiler", CarPartArea.Rear),
            (CarPartSlot.BumperRear, "bumper_rear", CarPartArea.Rear),
            (CarPartSlot.Taillamps, "taillamps", CarPartArea.Rear),
            (CarPartSlot.Exhaust, "exhaust", CarPartArea.Rear),
            (CarPartSlot.Roof, "roof", CarPartArea.Rear),
            (CarPartSlot.Body, "body", CarPartArea.Rear), // everything behind the cab: a pickup's bed on a van
            (CarPartSlot.Engine, "engine", CarPartArea.Engine), // a turbo or a supercharger through the lid over the engine
        };

        public static int Count => Table.Length;

        public static bool TryNamed(string name, out CarPartSlot slot)
        {
            slot = default;
            foreach (var row in Table)
                if (row.name == name)
                {
                    slot = row.slot;
                    return true;
                }
            return false;
        }

        public static string NameOf(CarPartSlot slot) => Table[(int)slot].name;
        public static CarPartArea AreaOf(CarPartSlot slot) => Table[(int)slot].area;
        public static string TextKey(CarPartSlot slot) => "part." + NameOf(slot);

        public static CarPartSlot[] In(CarPartArea area)
        {
            var list = new List<CarPartSlot>();
            foreach (var row in Table) if (row.area == area) list.Add(row.slot);
            return list.ToArray();
        }

        /// <summary>The slot of a part id ("bonnet-vented"); false when it is not written as one.</summary>
        public static bool TryParse(string id, out CarPartSlot slot)
        {
            slot = default;
            if (string.IsNullOrEmpty(id) || id.Length > CarParts.MaxId) return false;
            int dash = id.IndexOf('-');
            if (dash <= 0 || dash == id.Length - 1) return false;
            foreach (char c in id)
                if (!(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-')) return false;
            foreach (var row in Table)
                if (row.name.Length == dash && string.CompareOrdinal(id, 0, row.name, 0, dash) == 0)
                {
                    slot = row.slot;
                    return true;
                }
            return false;
        }
    }

    /// <summary>
    /// The modelled parts chosen for a car, at most one a slot, by name: "bonnet-vented,exhaust-twin". A slot that is not in it
    /// keeps the stock part, and so does a name the car (or this build) does not know, so nothing breaks when parts come and go.
    /// </summary>
    public readonly struct CarParts : IEquatable<CarParts>
    {
        public const int MaxId = 40;
        // fits FixedString512Bytes with every slot filled by ordinary names
        public const int MaxLength = 480;

        readonly string text;

        /// <summary>From saved or received text: anything that is not a part's name is dropped, one part a slot, in slot order.</summary>
        public CarParts(string raw) => text = Clean(raw);

        public string Text => text ?? "";
        public bool IsEmpty => string.IsNullOrEmpty(text);

        /// <summary>The part's id in a slot, "" for the stock one.</summary>
        public string this[CarPartSlot slot]
        {
            get
            {
                if (IsEmpty) return "";
                foreach (string id in text.Split(','))
                    if (CarPartSlots.TryParse(id, out var s) && s == slot) return id;
                return "";
            }
        }

        /// <summary>The same with another part in a slot; null or "" puts the stock one back.</summary>
        public CarParts With(CarPartSlot slot, string id)
        {
            var kept = new StringBuilder(id ?? "");
            if (!IsEmpty)
                foreach (string other in text.Split(','))
                    if (CarPartSlots.TryParse(other, out var s) && s != slot) kept.Append(',').Append(other);
            return new CarParts(kept.ToString());
        }

        static string Clean(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            if (raw.Length > MaxLength) raw = raw.Substring(0, MaxLength);
            var bySlot = new string[CarPartSlots.Count];
            foreach (string id in raw.Split(','))
                if (CarPartSlots.TryParse(id, out var slot)) bySlot[(int)slot] ??= id;
            var clean = new StringBuilder();
            foreach (string id in bySlot)
            {
                if (id == null) continue;
                if (clean.Length > 0) clean.Append(',');
                clean.Append(id);
            }
            return clean.ToString();
        }

        public bool Equals(CarParts other) => Text == other.Text;
        public override bool Equals(object obj) => obj is CarParts other && Equals(other);
        public override int GetHashCode() => Text.GetHashCode();
        public override string ToString() => Text;
        public static bool operator ==(CarParts a, CarParts b) => a.Equals(b);
        public static bool operator !=(CarParts a, CarParts b) => !a.Equals(b);
    }
}
