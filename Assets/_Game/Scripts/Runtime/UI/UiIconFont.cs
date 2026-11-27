using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// The signs the Barlow fonts lack (▲ ● for the teams, arrows, ◀ ▶ on buttons, the pad's ✕ ○ □ △, ★) come from the
    /// game's own symbol font (Resources/Fonts/CarPartyIcons, drawn by ArtSource/UI/icon_font.py on Barlow's grid), hung
    /// in front of the panel's text fallbacks: one geometric style everywhere instead of a system font's or a box.
    /// The panel gets a copy of its text settings with the font added; the asset itself is left as it was.
    /// </summary>
    public static class UiIconFont
    {
        static FontAsset icons;

        /// <summary>Puts the symbol font behind every font of <paramref name="panel"/>. Safe to call more than once.</summary>
        public static void Attach(PanelSettings panel)
        {
            if (!panel) return;
            if (icons == null)
            {
                var font = Resources.Load<Font>("Fonts/CarPartyIcons");
                if (!font) return;
                icons = FontAsset.CreateFontAsset(font);
                if (icons == null) return;
                icons.name = "CarPartyIcons (runtime)";
                icons.hideFlags = HideFlags.DontSave;
            }
            var current = panel.textSettings ? panel.textSettings : DefaultSettings();
            // Without a settings object to copy, leave the text as it is rather than guess one.
            if (!current) return;
            if (current.fallbackFontAssets != null && current.fallbackFontAssets.Contains(icons)) return;
            var settings = Object.Instantiate(current);
            settings.name = current.name + " (icons)";
            settings.hideFlags = HideFlags.DontSave;
            var fallbacks = settings.fallbackFontAssets != null ? new List<FontAsset>(settings.fallbackFontAssets) : new List<FontAsset>();
            fallbacks.Insert(0, icons);
            settings.fallbackFontAssets = fallbacks;
            // Back as it was when play ends (in the editor the panel is an asset that outlives the session).
            var original = panel.textSettings;
            panel.textSettings = settings;
            void Restore()
            {
                Application.quitting -= Restore;
                if (panel && panel.textSettings == settings) panel.textSettings = original;
            }
            Application.quitting += Restore;
        }

        // The settings UI Toolkit uses when a panel names none (internal to it, read once by reflection).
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
