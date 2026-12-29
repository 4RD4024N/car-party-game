using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>Adds the symbol font (ArtSource/UI/icon_font.py) behind the panel fonts for signs Barlow lacks.</summary>
    public static class UiIconFont
    {
        static FontAsset icons;

        public static void Attach(PanelSettings panel)
        {
            if (!panel) return;
            // its picture can go while the font stays: the editor opened another scene
            if (icons == null || !icons.atlasTexture)
            {
                var font = Resources.Load<Font>("Fonts/CarPartyIcons");
                if (!font) return;
                icons = FontAsset.CreateFontAsset(font);
                if (icons == null) return;
                icons.name = "CarPartyIcons (runtime)";
                icons.hideFlags = HideFlags.DontSave;
                if (icons.atlasTexture) icons.atlasTexture.hideFlags = HideFlags.DontSave;
                if (icons.material) icons.material.hideFlags = HideFlags.DontSave;
            }
            var current = panel.textSettings ? panel.textSettings : DefaultSettings();
            if (!current) return;
            if (current.fallbackFontAssets != null && current.fallbackFontAssets.Contains(icons)) return;
            var settings = Object.Instantiate(current);
            settings.name = current.name + " (icons)";
            settings.hideFlags = HideFlags.DontSave;
            var fallbacks = settings.fallbackFontAssets != null ? new List<FontAsset>(settings.fallbackFontAssets) : new List<FontAsset>();
            fallbacks.Insert(0, icons);
            settings.fallbackFontAssets = fallbacks;
            // restore when play ends (in the editor the panel asset outlives the session)
            var original = panel.textSettings;
            panel.textSettings = settings;
            void Restore()
            {
                Application.quitting -= Restore;
                if (panel && panel.textSettings == settings) panel.textSettings = original;
            }
            Application.quitting += Restore;
        }

        // internal to UI Toolkit, read once by reflection
        static PanelTextSettings DefaultSettings()
        {
            const BindingFlags Any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            var type = typeof(PanelTextSettings);
            var property = type.GetProperty("defaultPanelTextSettings", Any);
            if (property != null) return property.GetValue(null) as PanelTextSettings;
            var field = type.GetField("s_DefaultPanelTextSettings", Any);
            return field != null ? field.GetValue(null) as PanelTextSettings : null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => icons = null;
    }
}
