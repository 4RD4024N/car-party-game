using UnityEngine;

namespace CarParty.Players
{
    /// <summary>This machine's look choices (car model and paint), remembered between sessions.</summary>
    public static class PlayerProfile
    {
        public const int AutoColor = -1;

        /// <summary>How many paints there are (named color.0 ... color.15 in the tables).</summary>
        public const int ColorCount = 16;

        /// <summary>The paints' names in this machine's language, by index.</summary>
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

        /// <summary>The paint's finish (<see cref="Cars.PaintFinish"/> as a number; 0 gloss).</summary>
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

        const string RimKey = "carparty.rimColor", HatKey = "carparty.hat";

        /// <summary>The rims' paint (index into <see cref="Cars.CarVisuals.RimColors"/>), or -1 for the model's own.</summary>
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

        /// <summary>The hat on the roof (index into <see cref="Cars.CarVisuals.HatIds"/>), or -1 for none.</summary>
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

        /// <summary>A rim paint's name ("Original" for -1).</summary>
        public static string RimName(int index) => Localization.Loc.T(index < 0 ? "rim.stock" : "rim." + index);

        /// <summary>A hat's name ("None" for -1).</summary>
        public static string HatName(int index) => Localization.Loc.T(index < 0 ? "hat.none" : "hat." + index);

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
