using UnityEngine;

namespace CarParty.Players
{
    /// <summary>This machine's look choices (car model and paint), remembered between sessions.</summary>
    public static class PlayerProfile
    {
        public const int AutoColor = -1;

        public static readonly string[] ColorNames =
            {
                "Kırmızı", "Mavi", "Sarı", "Yeşil", "Mor", "Turuncu", "Turkuaz", "Pembe",
                "Siyah", "Beyaz", "Gümüş", "Bordo", "Gece Mavisi", "Yarış Yeşili", "Limon", "Altın",
            };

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
