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
        static CarModelLibrary Library
        {
            get
            {
                var local = NetworkPlayer.Local;
                if (local && local.TryGetComponent(out CarVisuals v) && v.Library) return v.Library;
#if UNITY_EDITOR
                if (galleryCar) return galleryCar.Library;
#endif
                var any = FindAnyObjectByType<CarVisuals>();
                return any ? any.Library : null;
            }
        }

        VisualElement BuildGarage()
        {
            var garage = With(new VisualElement(), "garage-page");
            var library = Library;
            int modelCount = library ? library.Count : 1;
            var buttons = new List<Button>();
            var finishButtons = new List<Button>();
            Button auto = null;
            Button rimStock = null; // assigned below, Refresh reaches it earlier
            var rimButtons = new List<Button>();
            var pearlButtons = new List<Button>();
            Button pearlShift = null;
            VisualElement pearlSection = null;
            Label hatName = null, hornName = null;
            var kitNames = new Dictionary<KitSlot, Label>();
            var partRows = new List<(CarPartSlot slot, VisualElement section, Label name)>();
            // locked car being previewed, -1 for none
            int browsed = -1;

            var levelBlock = LevelBlock();
            garage.Add(levelBlock);
            // test only: max level, everything unlocked. remove before release
            var devMax = Btn(Loc.T("ui.garage.devmax"), () => { }, "btn-small");
            garage.Add(devMax);
            garage.Add(Loc.Bind(Text("", "section"), "ui.garage.car"));
            var modelName = Text("", "picker-name");
            var modelSummary = Text("", "muted");
            var modelLock = Text("", "garage-lock");
            var modelStats = With(new VisualElement(), "stat-grid");
            var statPips = new List<VisualElement[]>();
            foreach (var (statName, kind) in new[] { ("ui.garage.speed", "stat--speed"), ("ui.garage.accel", "stat--accel"), ("ui.garage.grip", "stat--grip"), ("ui.garage.weight", "stat--weight") })
            {
                var cell = With(new VisualElement(), "stat", kind);
                cell.Add(Loc.Bind(Text("", "stat-name"), statName));
                var pips = With(new VisualElement(), "stat-pips");
                var five = new VisualElement[5];
                for (int i = 0; i < five.Length; i++) pips.Add(five[i] = With(new VisualElement(), "stat-pip"));
                cell.Add(pips);
                modelStats.Add(cell);
                statPips.Add(five);
            }
            garage.Add(Row(Btn("◀", () => ChangeModel(-1), "btn-small"), modelName, Btn("▶", () => ChangeModel(1), "btn-small")));
            garage.Add(modelLock);
            garage.Add(modelSummary);
            garage.Add(modelStats);

            garage.Add(Loc.Bind(Text("", "section"), "ui.garage.paint"));
            var swatches = With(new VisualElement(), "chips");
            auto = Loc.Bind(Btn("", () =>
            {
                FocusRoomShot("CarSide");
                ApplyLook(CurrentModel(), PlayerProfile.AutoColor);
            }, "swatch", "swatch-auto"), "ui.rules.auto");
            swatches.Add(auto);
            foreach (int index in PaintCatalog.Order)
            {
                var swatch = Btn("", () =>
                {
                    FocusRoomShot("CarSide");
                    if (Progression.IsPaintOpen(index)) ApplyLook(CurrentModel(), index);
                }, "swatch");
                swatch.style.backgroundColor = PaintCatalog.Colors[index];
                swatches.Add(swatch);
                buttons.Add(swatch);
            }
            garage.Add(swatches);

            garage.Add(Loc.Bind(Text("", "section"), "ui.garage.finish"));
            var finishes = With(new VisualElement(), "chips");
            for (int i = 0; i < CarVisuals.FinishCount; i++)
            {
                int index = i;
                var chip = Btn("", () =>
                {
                    FocusRoomShot("CarSide");
                    if (Progression.IsFinishOpen(index)) ApplyLook(CurrentModel(), CurrentColor(), index);
                }, "chip");
                finishes.Add(chip);
                finishButtons.Add(chip);
            }
            garage.Add(finishes);

            // the pearl finish's second colour, only while the car wears pearl
            pearlSection = new VisualElement();
            pearlSection.Add(Loc.Bind(Text("", "section"), "ui.garage.pearl"));
            var pearlChips = With(new VisualElement(), "chips");
            pearlShift = Loc.Bind(Btn("", () => ApplyExtras(CurrentRim(), CurrentHat(), -1, "CarSide"), "swatch", "swatch-auto"), "ui.garage.pearl.shift");
            pearlChips.Add(pearlShift);
            foreach (int index in PaintCatalog.Order)
            {
                var swatch = Btn("", () => ApplyExtras(CurrentRim(), CurrentHat(), index, "CarSide"), "swatch");
                swatch.style.backgroundColor = PaintCatalog.Colors[index];
                swatch.tooltip = PaintTip(index);
                pearlChips.Add(swatch);
                pearlButtons.Add(swatch);
            }
            pearlSection.Add(pearlChips);
            garage.Add(pearlSection);

            garage.Add(Loc.Bind(Text("", "section"), "ui.garage.rims"));
            var rimChips = With(new VisualElement(), "chips");
            rimStock = Loc.Bind(Btn("", () => ApplyExtras(-1, CurrentHat(), shot: "CarWheel"), "swatch", "swatch-auto"), "rim.stock");
            rimChips.Add(rimStock);
            for (int i = 0; i < CarVisuals.RimColors.Length; i++)
            {
                int index = i;
                var swatch = Btn("", () => ApplyExtras(index, CurrentHat(), shot: "CarWheel"), "swatch");
                swatch.style.backgroundColor = CarVisuals.RimColors[i];
                rimChips.Add(swatch);
                rimButtons.Add(swatch);
            }
            garage.Add(rimChips);

            garage.Add(Loc.Bind(Text("", "section"), "ui.garage.hat"));
            hatName = Text("", "picker-name");
            garage.Add(Row(Btn("◀", () => StepHat(-1), "btn-small"), hatName, Btn("▶", () => StepHat(1), "btn-small")));

            // garage add-ons, one picker row each
            foreach (var slot in new[] { KitSlot.RimStyle, KitSlot.Tyre, KitSlot.Neon, KitSlot.Topper })
            {
                var s = slot;
                garage.Add(Loc.Bind(Text("", "section"), CarKit.SlotKey(s)));
                var name = Text("", "picker-name");
                kitNames[s] = name;
                garage.Add(Row(Btn("◀", () => StepKit(s, -1), "btn-small"), name, Btn("▶", () => StepKit(s, 1), "btn-small")));
            }

            // the car's modelled parts: a row for each slot it has any for
            for (int i = 0; i < CarPartSlots.Count; i++)
            {
                var slot = (CarPartSlot)i;
                var section = new VisualElement();
                section.Add(Loc.Bind(Text("", "section"), CarPartSlots.TextKey(slot)));
                var name = Text("", "picker-name");
                section.Add(Row(Btn("◀", () => StepPart(slot, -1), "btn-small"), name, Btn("▶", () => StepPart(slot, 1), "btn-small")));
                garage.Add(section);
                partRows.Add((slot, section, name));
            }

            void StepPart(CarPartSlot slot, int step)
            {
                FocusRoomShot(AreaShot(CarPartSlots.AreaOf(slot)));
                int count = PartCount(slot) + 1;
                PickPart(slot, ((PartNow(slot) + 1 + step) % count + count) % count - 1);
                garage.schedule.Execute(Refresh).ExecuteLater(150); // the networked look arrives a moment later
                Refresh();
            }

            void StepKit(KitSlot slot, int step)
            {
                int count = CarKit.Count(slot) + 1;
                FocusRoomShot(KitShot(slot));
                var now = CurrentKit();
                int next = ((now[slot] + 1 + step) % count + count) % count - 1;
                PickKit(now.With(slot, next));
                garage.schedule.Execute(Refresh).ExecuteLater(150); // the networked look arrives a moment later
                Refresh();
            }

            garage.Add(Loc.Bind(Text("", "section"), "ui.garage.horn"));
            hornName = Text("", "picker-name");
            garage.Add(Row(Btn("◀", () => StepHorn(-1), "btn-small"), hornName, Btn("▶", () => StepHorn(1), "btn-small")));

            void StepHorn(int step)
            {
                FocusRoomShot("CarFront");
                int count = SoundBank.HornChoices.Length + 1;
                PickHorn(((CurrentHorn() + 1 + step) % count + count) % count - 1);
                Refresh();
            }

            void StepHat(int step)
            {
                int count = CarVisuals.HatIds.Length + 1;
                int next = ((CurrentHat() + 1 + step) % count + count) % count - 1;
                ApplyExtras(CurrentRim(), next, shot: "CarRoof");
            }

            void ApplyExtras(int rim, int hatIndex, int pearl = -2, string shot = null)
            {
                if (shot != null) FocusRoomShot(shot);
                if (pearl == -2) pearl = CurrentPearl();
                var local = NetworkPlayer.Local;
                if (local) local.ChangeExtras(rim, hatIndex, pearl);
                else
                {
                    PlayerProfile.RimColor = rim;
                    PlayerProfile.Hat = hatIndex;
                    PlayerProfile.PearlColor = pearl;
                    ApplyOfflineLook();
                }
                garage.schedule.Execute(Refresh).ExecuteLater(150); // the networked look arrives a moment later
                Refresh();
            }

            void Refresh()
            {
                int model = browsed >= 0 ? browsed : CurrentModel();
                bool locked = browsed >= 0;
                modelName.text = library ? CarModelLibrary.ShownName(library[model].displayName) : "—";
                modelName.EnableInClassList("picker-name--locked", locked);
                modelLock.text = locked && library ? Loc.T("ui.garage.car.locked") : "";
                Show(modelLock, locked);
                var tuning = library ? library[model].tuning : null;
                modelSummary.text = tuning != null ? CarModelLibrary.ShownSummary(library[model].displayName, tuning.summary) : "";
                Show(modelStats, tuning != null);
                if (tuning != null)
                {
                    int[] ratings = { tuning.SpeedRating, tuning.AccelerationRating, tuning.HandlingRating, tuning.WeightRating };
                    for (int s = 0; s < ratings.Length; s++)
                        for (int i = 0; i < 5; i++) statPips[s][i].EnableInClassList("stat-pip--on", i < ratings[s]);
                }
                int color = CurrentColor();
                auto.EnableInClassList("swatch--active", color == PlayerProfile.AutoColor);
                for (int i = 0; i < buttons.Count; i++)
                {
                    int paint = PaintCatalog.Order[i];
                    bool open = Progression.IsPaintOpen(paint);
                    buttons[i].EnableInClassList("swatch--active", paint == color);
                    buttons[i].EnableInClassList("swatch--locked", !open);
                    buttons[i].text = open ? "" : Progression.PaintLevel(paint).ToString();
                    buttons[i].tooltip = open ? PaintTip(paint) : Loc.T("ui.garage.paint.locked", ("b", PaintTip(paint)), ("a", Progression.PaintLevel(paint)));
                }
                int rimNow = CurrentRim();
                rimStock.EnableInClassList("swatch--active", rimNow < 0);
                for (int i = 0; i < rimButtons.Count; i++)
                {
                    rimButtons[i].EnableInClassList("swatch--active", i == rimNow);
                    rimButtons[i].tooltip = PlayerProfile.RimName(i);
                }
                hatName.text = PlayerProfile.HatName(CurrentHat());
                var kitNow = CurrentKit();
                foreach (var pair in kitNames)
                {
                    int choice = kitNow[pair.Key];
                    pair.Value.text = CarKit.ChoiceName(pair.Key, choice);
                    pair.Value.style.color = pair.Key == KitSlot.Neon && choice >= 0 ? CarKit.NeonColors[choice] : new StyleColor(StyleKeyword.Null);
                }
                foreach (var (slot, section, name) in partRows)
                {
                    Show(section, PartCount(slot) > 0);
                    name.text = PartName(slot, PartNow(slot));
                }
                hornName.text = PlayerProfile.HornName(CurrentHorn());
                int finish = CurrentFinish();
                for (int i = 0; i < finishButtons.Count; i++)
                {
                    bool open = Progression.IsFinishOpen(i);
                    string name = PlayerProfile.FinishName(i);
                    finishButtons[i].text = open ? name : Loc.T("ui.garage.finish.locked", ("b", name), ("a", Progression.FinishLevel(i)));
                    finishButtons[i].EnableInClassList("chip--active", i == finish);
                    finishButtons[i].SetEnabled(open);
                }
                Show(pearlSection, finish == (int)PaintFinish.Pearl);
                int pearlNow = CurrentPearl();
                pearlShift.EnableInClassList("swatch--active", pearlNow < 0);
                for (int i = 0; i < pearlButtons.Count; i++) pearlButtons[i].EnableInClassList("swatch--active", PaintCatalog.Order[i] == pearlNow);
            }

            void ChangeModel(int step)
            {
                FocusRoomShot("CarFront");
                int from = browsed >= 0 ? browsed : CurrentModel();
                int next = library ? library.Step(from, step) : (from + step + modelCount) % modelCount;
                // it stands between the last car and the first
                if (library && Progression.ExtraCar && from != CarModelLibrary.Extra && (step > 0 ? next <= from : next >= from)) next = CarModelLibrary.Extra;
                if (Progression.IsCarOpen(library, next))
                {
                    browsed = -1;
                    ApplyLook(next, CurrentColor(), CurrentFinish());
                    return;
                }
                browsed = next == CurrentModel() ? -1 : next;
                Refresh();
            }

            void ApplyLook(int model, int color, int finish = -1)
            {
                var local = NetworkPlayer.Local;
                browsed = -1;
                if (finish < 0) finish = CurrentFinish();
                if (local) local.ChangeLook(model, color, finish);
                else
                {
                    PlayerProfile.CarModel = model;
                    PlayerProfile.ColorIndex = color;
                    PlayerProfile.Finish = finish;
                    ApplyOfflineLook();
                }
                garage.schedule.Execute(Refresh).ExecuteLater(150); // the networked look arrives a moment later
                Refresh();
            }

            devMax.clicked += () =>
            {
                Progression.SetMaxLevel();
                ShowLevel();
            };

            void ShowLevel()
            {
                var fresh = LevelBlock();
                garage.Insert(garage.IndexOf(levelBlock), fresh);
                levelBlock.RemoveFromHierarchy();
                levelBlock = fresh;
                browsed = -1;
                Refresh();
            }

            garage.Insert(garage.IndexOf(devMax) + 1, DevReset(ShowLevel));

            Refresh();
            return garage;
        }

        static string PaintTip(int paint) => $"{PlayerProfile.ColorName(paint)} · {PaintCatalog.Paints[paint].Code} · {PaintCatalog.Paints[paint].Hex}";

        // the room camera's shot for a garage add-on, as the main menu garage frames it
        static string KitShot(KitSlot slot) => slot switch
        {
            KitSlot.RimStyle or KitSlot.Tyre => "CarWheel",
            KitSlot.Topper => "CarRoof",
            KitSlot.Neon => "CarLow",
            _ => "CarSide",
        };

        static string AreaShot(CarPartArea area) => area switch
        {
            CarPartArea.Front => "CarFront",
            CarPartArea.Rear => "CarRear",
            CarPartArea.Engine => ShotOf(EngineShot),
            _ => "CarSide",
        };

        static int CurrentModel() => NetworkPlayer.Local ? NetworkPlayer.Local.ChosenModel : PlayerProfile.CarModel;
        static int CurrentColor() => NetworkPlayer.Local ? NetworkPlayer.Local.ChosenColor : PlayerProfile.ColorIndex;
        static int CurrentFinish() => NetworkPlayer.Local ? NetworkPlayer.Local.ChosenFinish : PlayerProfile.Finish;
        static int CurrentRim() => NetworkPlayer.Local ? NetworkPlayer.Local.ChosenRim : PlayerProfile.RimColor;
        static int CurrentHat() => NetworkPlayer.Local ? NetworkPlayer.Local.ChosenHat : PlayerProfile.Hat;
        static int CurrentHorn() => PlayerProfile.Horn; // the owner writes it before the network value comes back

        /// <summary>Puts a horn on the player's car and lets them hear it.</summary>
        static void PickHorn(int choice)
        {
            var local = NetworkPlayer.Local;
            if (local) local.ChangeHorn(choice);
            else
            {
                PlayerProfile.Horn = choice;
                var offline = OfflineCar();
                if (offline && offline.TryGetComponent(out CarLights lights)) lights.HornStyle = choice;
            }
            var car = local ? local.Car : null;
            float length = car ? car.BodyBounds.size.z : 4.5f;
            SoundBank.PlayUi(SoundBank.HornOf(choice, length), 0.55f);
        }

        static int CurrentPearl() => NetworkPlayer.Local ? NetworkPlayer.Local.ChosenPearl : PlayerProfile.PearlColor;

        // the owner's own choice first: the network value comes back a moment later
        static CarKit CurrentKit() => PlayerProfile.Kit;

        static void PickKit(CarKit value)
        {
            var local = NetworkPlayer.Local;
            if (local) local.ChangeKit(value);
            else
            {
                PlayerProfile.Kit = value;
                ApplyOfflineLook();
            }
        }

        // the owner's own choice first, as with the kit
        static CarParts CurrentParts() => PlayerProfile.PartsOf(CurrentModel());

        static CarModelLibrary.Entry CurrentEntry()
        {
            var library = Library;
            return library && library.Count > 0 ? library[CurrentModel()] : null;
        }

        // none in a slot another part leaves no room for: its row and tab go away while that part is on
        static int PartCount(CarPartSlot slot)
        {
            var entry = CurrentEntry();
            return entry == null || entry.PartBlocked(slot, CurrentParts()) ? 0 : entry.PartCount(slot);
        }

        /// <summary>The slot's choice as the garage counts them: -1 the stock part, then the car's own list.</summary>
        static int PartNow(CarPartSlot slot) => CurrentEntry()?.PartIndex(slot, CurrentParts()[slot]) ?? -1;

        static string PartName(CarPartSlot slot, int index) => CurrentEntry()?.PartAt(slot, index)?.ShownName ?? Loc.T("part.stock");

        static void PickPart(CarPartSlot slot, int index)
        {
            var value = CurrentParts().With(slot, CurrentEntry()?.PartAt(slot, index)?.id);
            var local = NetworkPlayer.Local;
            if (local) local.ChangeParts(value);
            else
            {
                PlayerProfile.SetParts(CurrentModel(), value);
                ApplyOfflineLook();
            }
        }

        // the car outside any room (in edit mode the UI gallery's own, never the open scene's)
        static GameObject OfflineCar()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) return galleryCar ? galleryCar.gameObject : null;
#endif
            var offline = FindAnyObjectByType<OfflineOnly>();
            return offline ? offline.gameObject : null;
        }

        static void ApplyOfflineLook()
        {
            var offline = OfflineCar();
            if (!offline || !offline.TryGetComponent(out CarVisuals visuals)) return;
            int color = Progression.OpenPaint(PlayerProfile.ColorIndex);
            int model = Progression.OpenModel(visuals.Library, PlayerProfile.CarModel);
            visuals.SetLook(new CarVisuals.Look
            {
                model = model,
                color = color >= 0 && color < NetworkPlayer.PaintColors.Length ? NetworkPlayer.PaintColors[color] : NetworkPlayer.SlotColors[0],
                finish = (PaintFinish)Progression.OpenFinish(PlayerProfile.Finish),
                rimColor = PlayerProfile.RimColor,
                hat = PlayerProfile.Hat,
                pearlTint = NetworkPlayer.PearlTint(PlayerProfile.PearlColor),
                kit = PlayerProfile.Kit,
                parts = PlayerProfile.PartsOf(model),
                plate = CarPlate.Shown(PlayerProfile.Plate, SessionManager.LocalPlayerName),
            });
        }
    }
}
