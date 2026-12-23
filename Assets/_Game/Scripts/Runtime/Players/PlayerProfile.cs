using UnityEngine;

namespace CarParty.Players
{
    public static class PlayerProfile
    {
        public const int AutoColor = -1;

        public const int ColorCount = 16;

        public static string[] ColorNames
        {
            get
            {
                var names = new string[ColorCount];
                for (int i = 0; i < ColorCount; i++) names[i] = ColorName(i);
                return names;
            }
        }

        public static string ColorName(int index) => Localization.Loc.T("color." + index);

        const string ModelKey = "carparty.carModel";
        const string ColorKey = "carparty.carColor";

        public static int CarModel
        {
            get => PlayerPrefs.GetInt(ModelKey, 0);
            set
            {
                PlayerPrefs.SetInt(ModelKey, value);
                PlayerPrefs.Save();
            }
        }

        const string FinishKey = "carparty.carFinish";

        public static int Finish
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(FinishKey, 0), 0, Cars.CarVisuals.FinishCount - 1);
            set
            {
                PlayerPrefs.SetInt(FinishKey, value);
                PlayerPrefs.Save();
            }
        }

        public static string FinishName(int index) => Localization.Loc.T("finish." + index);

        const string RimKey = "carparty.rimColor", HatKey = "carparty.hat", PearlKey = "carparty.pearlColor";

        /// <summary>The pearl finish's second colour, an index into <see cref="NetworkPlayer.PaintColors"/>; -1 for the plain hue shift.</summary>
        public static int PearlColor
        {
            get
            {
                int v = PlayerPrefs.GetInt(PearlKey, -1);
                return v >= 0 && v < NetworkPlayer.PaintColors.Length ? v : -1;
            }
            set
            {
                PlayerPrefs.SetInt(PearlKey, value);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Index into <see cref="Cars.CarVisuals.RimColors"/>, -1 for the model's own.</summary>
        public static int RimColor
        {
            get
            {
                int v = PlayerPrefs.GetInt(RimKey, -1);
                return v >= 0 && v < Cars.CarVisuals.RimColors.Length ? v : -1;
            }
            set
            {
                PlayerPrefs.SetInt(RimKey, value);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Index into <see cref="Cars.CarVisuals.HatIds"/>, -1 for none.</summary>
        public static int Hat
        {
            get
            {
                int v = PlayerPrefs.GetInt(HatKey, -1);
                return v >= 0 && v < Cars.CarVisuals.HatIds.Length ? v : -1;
            }
            set
            {
                PlayerPrefs.SetInt(HatKey, value);
                PlayerPrefs.Save();
            }
        }

        public static string RimName(int index) => Localization.Loc.T(index < 0 ? "rim.stock" : "rim." + index);

        public static string HornName(int index) => Localization.Loc.T(index < 0 ? "horn.none" : "horn." + index);

        const string HornKey = "carparty.horn";

        /// <summary>Index into <see cref="Audio.SoundBank.HornChoices"/>, -1 for the car's own horn.</summary>
        public static int Horn
        {
            get
            {
                int v = PlayerPrefs.GetInt(HornKey, -1);
                return v >= 0 && v < Audio.SoundBank.HornChoices.Length ? v : -1;
            }
            set
            {
                PlayerPrefs.SetInt(HornKey, value);
                PlayerPrefs.Save();
            }
        }

        const string PlateKey = "carparty.plate";

        /// <summary>The number plates' text (Cars.CarPlate), the same on every car; empty: the player's name.</summary>
        public static string Plate
        {
            get => Cars.CarPlate.Clean(PlayerPrefs.GetString(PlateKey, ""));
            set
            {
                PlayerPrefs.SetString(PlateKey, Cars.CarPlate.Clean(value));
                PlayerPrefs.Save();
            }
        }

        public static string HatName(int index) => Localization.Loc.T(index < 0 ? "hat.none" : "hat." + index);

        const string KitKey = "carparty.kit";

        /// <summary>The garage add-ons for any car: aerial topper, rim model, tyre, underglow.</summary>
        public static Cars.CarKit Kit
        {
            get => new(PlayerPrefs.GetInt(KitKey, 0));
            set
            {
                PlayerPrefs.SetInt(KitKey, value.Packed);
                PlayerPrefs.Save();
            }
        }

        const string PartsKey = "carparty.parts.";

        /// <summary>The modelled parts chosen for a car (an index into the car library): each car keeps its own.</summary>
        public static Cars.CarParts PartsOf(int model) => new(PlayerPrefs.GetString(PartsKey + model, ""));

        public static void SetParts(int model, Cars.CarParts value)
        {
            if (value.IsEmpty) PlayerPrefs.DeleteKey(PartsKey + model);
            else PlayerPrefs.SetString(PartsKey + model, value.Text);
            PlayerPrefs.Save();
        }

        /// <summary>Index into <see cref="NetworkPlayer.PaintColors"/>, or <see cref="AutoColor"/> for the room slot's colour.</summary>
        public static int ColorIndex
        {
            get => PlayerPrefs.GetInt(ColorKey, AutoColor);
            set
            {
                PlayerPrefs.SetInt(ColorKey, value);
                PlayerPrefs.Save();
            }
        }
    }
}
