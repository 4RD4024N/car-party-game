using UnityEngine;

namespace CarParty.Players
{
    /// <summary>One car made ready in the garage: the model and everything put on it.</summary>
    public struct CarPreset : System.IEquatable<CarPreset>
    {
        public int model, color, finish, pearl, rim, hat, horn, kit;

        public bool Equals(CarPreset o) => model == o.model && color == o.color && finish == o.finish && pearl == o.pearl
                                           && rim == o.rim && hat == o.hat && horn == o.horn && kit == o.kit;

        public override bool Equals(object obj) => obj is CarPreset o && Equals(o);
        public override int GetHashCode() => System.HashCode.Combine(model, color, finish, pearl, rim, hat, horn, kit);

        internal string Write() => $"{model},{color},{finish},{pearl},{rim},{hat},{horn},{kit}";

        internal static bool Read(string text, out CarPreset preset)
        {
            preset = default;
            var parts = text.Split(',');
            if (parts.Length < 8) return false;
            var v = new int[8];
            for (int i = 0; i < 8; i++)
                if (!int.TryParse(parts[i], out v[i])) return false;
            preset = new CarPreset { model = v[0], color = v[1], finish = v[2], pearl = v[3], rim = v[4], hat = v[5], horn = v[6], kit = v[7] };
            return true;
        }
    }

    /// <summary>The player's ten saved cars (garage: CUSTOMIZATION saves one, CAR puts one on), kept on this machine.</summary>
    public static class CarPresets
    {
        public const int Count = 10;
        const string Key = "carparty.preset.";

        public static bool TryGet(int slot, out CarPreset preset)
        {
            preset = default;
            return slot >= 0 && slot < Count && CarPreset.Read(PlayerPrefs.GetString(Key + slot, ""), out preset);
        }

        public static void Save(int slot, CarPreset preset)
        {
            if (slot < 0 || slot >= Count) return;
            PlayerPrefs.SetString(Key + slot, preset.Write());
            PlayerPrefs.Save();
        }

        public static int FirstEmpty()
        {
            for (int i = 0; i < Count; i++)
                if (!TryGet(i, out _)) return i;
            return -1;
        }
    }
}
