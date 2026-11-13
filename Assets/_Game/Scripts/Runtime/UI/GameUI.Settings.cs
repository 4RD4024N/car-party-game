using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Networking;
using CarParty.Players;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    public partial class GameUI
    {
        /// <summary>
        /// The settings (this machine's only, see <see cref="GameSettings"/>): the volumes, each player's car on its own,
        /// how a car on the rev limiter sounds, the screen; the controls on the title screen's page.
        /// </summary>
        void BuildSettings(VisualElement into, bool withControls)
        {
            // One column whose rows keep their height (see .settings in the style sheet): squeezed into a short panel
            // they would otherwise shrink and run into each other.
            var list = With(new VisualElement(), "settings");
            into.Add(list);
            into = list;
            BuildLanguagePicker(into);
            into.Add(Text("DRİFT MODU SÜRÜŞÜ", "section"));
            into.Add(Text("Yalnızca Drift modunda uygulanır; diğer modlar ve serbest sürüş orijinal sürüşü kullanır. Seçim bu oturum boyunca geçerli. " +
                          "Online oyunda yalnızca bu cihazın simüle ettiği araçları etkiler.", "muted"));
            var drivingV1 = Btn("V1 · Orijinal", () => { }, "chip");
            var drivingV2 = Btn("V2 · chillDrift", () => { }, "chip");
            void MarkDriving()
            {
                var versions = CarController.All.Where(c => c && c.Simulate).Select(c => c.SelectedDriftVersion).Distinct().ToArray();
                DrivingVersion? selected = CarController.SessionDrivingVersion
                    ?? (versions.Length == 1 ? versions[0] : (DrivingVersion?)null);
                drivingV1.EnableInClassList("chip--active", selected == DrivingVersion.V1);
                drivingV2.EnableInClassList("chip--active", selected == DrivingVersion.V2);
            }
            drivingV1.clicked += () => { CarController.SetSessionDrivingVersion(DrivingVersion.V1); MarkDriving(); };
            drivingV2.clicked += () => { CarController.SetSessionDrivingVersion(DrivingVersion.V2); MarkDriving(); };
            MarkDriving();
            into.Add(With(Row(drivingV1, drivingV2), "chips"));
            into.Add(Text("SES", "section"));
            into.Add(VolumeSlider("Ana ses", GameSettings.MasterVolume, v => GameSettings.MasterVolume = v));
            into.Add(VolumeSlider("Araba sesleri", GameSettings.CarVolume, v => GameSettings.CarVolume = v));
            into.Add(VolumeSlider("Ses efektleri", GameSettings.EffectsVolume, v => GameSettings.EffectsVolume = v));
            into.Add(VolumeSlider("Müzik", GameSettings.MusicVolume, v => GameSettings.MusicVolume = v));

            into.Add(Text("OYUNCULARIN ARABA SESİ", "section"));
            var players = NetworkPlayer.All.Where(p => p).ToList();
            if (players.Count == 0)
                into.Add(Text("Bir odadayken buradan her oyuncunun araba sesini ayrı ayarlayabilirsin. Ayar sadece senin oyununda geçerli.", "muted"));
            foreach (var p in players)
            {
                string key = p.SettingsKey;
                string name = p == NetworkPlayer.Local ? $"{p.DisplayName} (sen)" : p.DisplayName;
                var row = VolumeSlider(name, GameSettings.PlayerCarVolume(key), v => GameSettings.SetPlayerCarVolume(key, v));
                row.Q<Label>().style.color = p.TextColor;
                into.Add(row);
            }

            into.Add(Text("DEVİR SINIRI SESİ", "section"));
            into.Add(Text("Araçlar son viteste devir sınırına gelince ne duyulsun? Senin ve çevrendeki bütün araçlar için, sadece senin oyununda.", "muted"));
            var endless = Btn("Sonsuz vites", () => { }, "chip");
            var limiter = Btn("Kesici", () => { }, "chip");
            void Mark()
            {
                endless.EnableInClassList("chip--active", GameSettings.Limiter == LimiterSound.EndlessShift);
                limiter.EnableInClassList("chip--active", GameSettings.Limiter == LimiterSound.Limiter);
            }
            endless.clicked += () => { GameSettings.Limiter = LimiterSound.EndlessShift; Mark(); };
            limiter.clicked += () => { GameSettings.Limiter = LimiterSound.Limiter; Mark(); };
            Mark();
            into.Add(With(Row(endless, limiter), "chips"));

            into.Add(Text("GÖRÜNTÜ", "section"));
            var fullscreen = With(new Toggle("Tam ekran") { value = Screen.fullScreen, focusable = false }, "toggle");
            fullscreen.RegisterValueChangedCallback(e => Screen.fullScreen = e.newValue);
            into.Add(fullscreen);

            into.Add(Text("GRAFİK", "section"));
            into.Add(Text("Sadece senin oyununda. FPS düşükse önce çözünürlük ölçeğini, gölgeleri ve kenar yumuşatmayı azalt. " +
                          "Dikey senkron açıkken kare hızı ekranın yenileme hızına kilitlenir, sınır kullanılmaz.", "muted"));
            foreach (var setting in GraphicsOptions.All) into.Add(GraphicsRow(setting));

            into.Add(Text("KAMERA", "section"));
            into.Add(Text("Sadece senin oyununda. Ekran sarsıntısı başını döndürüyorsa azalt ya da kapat.", "muted"));
            foreach (var setting in GraphicsOptions.Camera) into.Add(GraphicsRow(setting));
            into.Add(GraphicsRow(GraphicsOptions.Rumble));

            if (withControls) BuildControls(into);
        }

        /// <summary>The controls, drawn for the device in use (the settings page, and the pause menu's own button).</summary>
        static void BuildControls(VisualElement into)
        {
            into.Add(Text("KONTROLLER", "section"));
            // Actions, drawn as the device in use has them (a pad touched: its buttons; rebound keys as rebound).
            into.Add(With(new GlyphText("{Throttle}: Gaz / Fren-Geri   ·   {Steer}: Direksiyon   ·   {Handbrake}: El freni   ·   {Boost}: Boost"), "muted", "key-hints"));
            into.Add(With(new GlyphText("{Camera}: Kamera değiştir (Takip / Uzak takip / Kaput / Arena)   ·   {Look}: Etrafa bak (1,5 sn sonra öne döner)   ·   {LookBack} basılı: Arkaya bak   ·   {Spectate}: İzlenen oyuncu"), "muted", "key-hints"));
            into.Add(With(new GlyphText("{Reset}: Başa dön   ·   {Ready}: Hazır   ·   {Start}: Maçı başlat (host)   ·   {Chat}: Oda sohbeti   ·   {Menu}: Menü"), "muted", "key-hints"));
            into.Add(With(new GlyphText("Gece Avı   ·   {Muffle} basılı: Egzozu kapat (sessiz, en fazla 40 km/h, sınırlı süre)   ·   {Headlights}: Far   ·   {Horn}: Korna"), "muted", "key-hints"));
        }

        /// <summary>
        /// The language: a chip per language in its own name (never translated, so anyone finds theirs). The open
        /// screen follows at once: its labels are bound to their keys (Loc.Bind).
        /// </summary>
        static void BuildLanguagePicker(VisualElement into)
        {
            into.Add(Loc.Bind(Text("", "section"), "settings.language"));
            into.Add(Loc.Bind(Text("", "muted"), "settings.language.hint"));
            var chips = new List<(Button chip, LocLanguage language)>();
            void Mark()
            {
                foreach (var (chip, language) in chips) chip.EnableInClassList("chip--active", language == Loc.Current);
            }
            foreach (var language in Loc.Offered)
            {
                var chip = Btn(language.NativeName, () =>
                {
                    Loc.SetLanguage(language.Code);
                    Mark();
                }, "chip");
                chips.Add((chip, language));
            }
            Mark();
            var row = With(new VisualElement(), "chips");
            foreach (var (chip, _) in chips) row.Add(chip);
            into.Add(row);
        }

        /// <summary>One graphics setting: its name, then a chip for each choice (the picked one lit).</summary>
        static VisualElement GraphicsRow(GraphicsOptions.Setting setting)
        {
            var row = With(new VisualElement(), "graphics-row");
            row.Add(Text(setting.Name, "graphics-name"));
            var chips = With(new VisualElement(), "chips");
            var buttons = new List<Button>();
            void Mark()
            {
                for (int i = 0; i < buttons.Count; i++) buttons[i].EnableInClassList("chip--active", i == setting.Index);
            }
            for (int i = 0; i < setting.Options.Length; i++)
            {
                int index = i;
                var chip = Btn(setting.Options[i].Label, () =>
                {
                    setting.Index = index;
                    Mark();
                }, "chip");
                buttons.Add(chip);
                chips.Add(chip);
            }
            Mark();
            row.Add(chips);
            return row;
        }

        /// <summary>A 0-100% slider with its value beside it.</summary>
        static VisualElement VolumeSlider(string label, float value, Action<float> set)
        {
            var slider = With(new Slider(label, 0f, 1f) { value = value, focusable = false }, "slider");
            var shown = Text($"%{value * 100f:0}", "muted", "slider-value");
            slider.RegisterValueChangedCallback(e =>
            {
                set(e.newValue);
                shown.text = $"%{e.newValue * 100f:0}";
            });
            slider.style.flexGrow = 1;
            return Row(slider, shown);
        }
    }
}
