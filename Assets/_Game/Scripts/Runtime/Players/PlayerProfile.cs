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
