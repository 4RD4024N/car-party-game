using UnityEngine;

namespace CarParty.Players
{
    public static class PlayerProfile
    {
        public const int AutoColor = -1;

        public static string ColorName(int index) => Localization.Loc.T("color." + index);

        const string ModelKey = "carparty.carModel";
        const string ColorKey = "carparty.carColor";

        static bool extraCar;

        public static int CarModel
        {
            get => extraCar && Progression.ExtraCar ? Cars.CarModelLibrary.Extra : ProfilePrefs.GetInt(ModelKey, 0);
            set
            {
                // never saved: the next start has the car from before it
                extraCar = value == Cars.CarModelLibrary.Extra;
                if (extraCar) return;
                ProfilePrefs.SetInt(ModelKey, value);
                ProfilePrefs.Save();
            }
        }

        const string FinishKey = "carparty.carFinish";

        public static int Finish
        {
            get => Mathf.Clamp(ProfilePrefs.GetInt(FinishKey, 0), 0, Cars.CarVisuals.FinishCount - 1);
            set
            {
                ProfilePrefs.SetInt(FinishKey, value);
                ProfilePrefs.Save();
            }
        }

        public static string FinishName(int index) => Localization.Loc.T("finish." + index);

        const string RimKey = "carparty.rimColor", HatKey = "carparty.hat", PearlKey = "carparty.pearlColor";

        /// <summary>The pearl finish's second colour, an index into <see cref="NetworkPlayer.PaintColors"/>; -1 for the plain hue shift.</summary>
        public static int PearlColor
        {
            get
            {
                int v = ProfilePrefs.GetInt(PearlKey, -1);
                return v >= 0 && v < NetworkPlayer.PaintColors.Length ? v : -1;
            }
            set
            {
                ProfilePrefs.SetInt(PearlKey, value);
                ProfilePrefs.Save();
            }
        }

        /// <summary>Index into <see cref="Cars.CarVisuals.RimColors"/>, -1 for the model's own.</summary>
        public static int RimColor
        {
            get
            {
                int v = ProfilePrefs.GetInt(RimKey, -1);
                return v >= 0 && v < Cars.CarVisuals.RimColors.Length ? v : -1;
            }
            set
            {
                ProfilePrefs.SetInt(RimKey, value);
                ProfilePrefs.Save();
            }
        }

        /// <summary>Index into <see cref="Cars.CarVisuals.HatIds"/>, -1 for none.</summary>
        public static int Hat
        {
            get
            {
                int v = ProfilePrefs.GetInt(HatKey, -1);
                return v >= 0 && v < Cars.CarVisuals.HatIds.Length ? v : -1;
            }
            set
            {
                ProfilePrefs.SetInt(HatKey, value);
                ProfilePrefs.Save();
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
                int v = ProfilePrefs.GetInt(HornKey, -1);
                return v >= 0 && v < Audio.SoundBank.HornChoices.Length ? v : -1;
            }
            set
            {
                ProfilePrefs.SetInt(HornKey, value);
                ProfilePrefs.Save();
            }
        }

        const string PlateKey = "carparty.plate";

        /// <summary>The number plates' text (Cars.CarPlate), the same on every car; empty: the player's name.</summary>
        public static string Plate
        {
            get => Cars.CarPlate.Clean(ProfilePrefs.GetString(PlateKey, ""));
            set
            {
                ProfilePrefs.SetString(PlateKey, Cars.CarPlate.Clean(value));
                ProfilePrefs.Save();
            }
        }

        public static string HatName(int index) => Localization.Loc.T(index < 0 ? "hat.none" : "hat." + index);

        const string KitKey = "carparty.kit";

        /// <summary>The garage add-ons for any car: aerial topper, rim model, tyre, underglow.</summary>
        public static Cars.CarKit Kit
        {
            get => new(ProfilePrefs.GetInt(KitKey, 0));
            set
            {
                ProfilePrefs.SetInt(KitKey, value.Packed);
                ProfilePrefs.Save();
            }
        }

        const string PartsKey = "carparty.parts.";

        const string ListKey = "carparty.carList";
        const int ListVersion = 1;

        // where each car of the list before version 1 stands now, in its old order; -1: the car is gone from the game
        static readonly int[] NewPlaces =
        {
            -1, -1, -1, 1, -1, -1, -1, -1, -1, 2, -1, -1, -1, 3, -1, 4, -1, 5, 6, 0, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19,
            20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31,
        };

        /// <summary>A place in the old car list as one in today's; the first car for one that is gone.</summary>
        public static int PlaceNow(int old) => old >= 0 && old < NewPlaces.Length ? Mathf.Max(0, NewPlaces[old]) : old;

        /// <summary>Once per save: the chosen car, each car's parts and the presets follow their cars to today's places in the list.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void BringOver()
        {
            if (ProfilePrefs.GetInt(ListKey, 0) >= ListVersion) return;
            ProfilePrefs.SetInt(ListKey, ListVersion);
            ProfilePrefs.SetInt(ModelKey, PlaceNow(ProfilePrefs.GetInt(ModelKey, 0)));
            // all read before any is written: old and new places overlap
            var parts = new string[NewPlaces.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i] = ProfilePrefs.GetString(PartsKey + i, "");
                ProfilePrefs.DeleteKey(PartsKey + i);
            }
            for (int i = 0; i < parts.Length; i++)
                if (NewPlaces[i] >= 0 && parts[i].Length > 0) ProfilePrefs.SetString(PartsKey + NewPlaces[i], parts[i]);
            for (int slot = 0; slot < CarPresets.Count; slot++)
            {
                if (!CarPresets.TryGet(slot, out var preset)) continue;
                bool gone = preset.model >= 0 && preset.model < NewPlaces.Length && NewPlaces[preset.model] < 0;
                preset.model = PlaceNow(preset.model);
                if (gone) preset.parts = default; // another car's
                CarPresets.Save(slot, preset);
            }
            ProfilePrefs.Save();
        }

        /// <summary>The modelled parts chosen for a car (an index into the car library): each car keeps its own.</summary>
        public static Cars.CarParts PartsOf(int model) => new(ProfilePrefs.GetString(PartsKey + model, ""));

        public static void SetParts(int model, Cars.CarParts value)
        {
            if (value.IsEmpty) ProfilePrefs.DeleteKey(PartsKey + model);
            else ProfilePrefs.SetString(PartsKey + model, value.Text);
            ProfilePrefs.Save();
        }

        /// <summary>Index into <see cref="NetworkPlayer.PaintColors"/>, or <see cref="AutoColor"/> for the room slot's colour.</summary>
        public static int ColorIndex
        {
            get => ProfilePrefs.GetInt(ColorKey, AutoColor);
            set
            {
                ProfilePrefs.SetInt(ColorKey, value);
                ProfilePrefs.Save();
            }
        }
    }
}
