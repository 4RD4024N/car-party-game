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
        // ================= Garage (car model + paint) =================

        static CarModelLibrary Library
        {
            get
            {
                var local = NetworkPlayer.Local;
                if (local && local.TryGetComponent(out CarVisuals v) && v.Library) return v.Library;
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
            Button rimStock = null; // the rims' and hat's pickers, made below the finishes (Refresh reaches them earlier)
            var rimButtons = new List<Button>();
            Label hatName = null;
            // A locked car being looked at (-1: none, the car driven is shown): its name and stats, not driven.
            int browsed = -1;

            var levelBlock = LevelBlock();
            garage.Add(levelBlock);
            // TEST ONLY: straight to the last level, every car and paint open. Remove before release.
            var devMax = Btn(Loc.T("ui.garage.devmax"), () => { }, "btn-small"); // its click is wired below, after Refresh
            garage.Add(devMax);
            garage.Add(Loc.Bind(Text("", "section"), "ui.garage.car"));
            var modelName = Text("", "picker-name");
            var modelSummary = Text("", "muted");
            var modelLock = Text("", "garage-lock");
            // Speed, acceleration, grip and weight as bars of five, each in its own colour.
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
            auto = Loc.Bind(Btn("", () => ApplyLook(CurrentModel(), PlayerProfile.AutoColor), "swatch", "swatch-auto"), "ui.rules.auto");
            swatches.Add(auto);
            for (int i = 0; i < NetworkPlayer.PaintColors.Length; i++)
            {
                int index = i;
                var swatch = Btn("", () =>
                {
                    if (Progression.IsPaintOpen(index)) ApplyLook(CurrentModel(), index);
                }, "swatch");
                swatch.style.backgroundColor = NetworkPlayer.PaintColors[i];
                swatches.Add(swatch);
                buttons.Add(swatch);
            }
            garage.Add(swatches);

            // The paint's finish: gloss from the start, the others opened by levels (Progression.Unlocks).
            garage.Add(Loc.Bind(Text("", "section"), "ui.garage.finish"));
            var finishes = With(new VisualElement(), "chips");
            for (int i = 0; i < CarVisuals.FinishCount; i++)
            {
                int index = i;
                var chip = Btn("", () =>
                {
                    if (Progression.IsFinishOpen(index)) ApplyLook(CurrentModel(), CurrentColor(), index);
                }, "chip");
                finishes.Add(chip);
                finishButtons.Add(chip);
            }
            garage.Add(finishes);

            // The rims' paint (the model's own first) and the hat on the roof: open to everyone.
            garage.Add(Loc.Bind(Text("", "section"), "ui.garage.rims"));
            var rimChips = With(new VisualElement(), "chips");
            rimStock = Loc.Bind(Btn("", () => ApplyExtras(-1, CurrentHat()), "swatch", "swatch-auto"), "rim.stock");
            rimChips.Add(rimStock);
            for (int i = 0; i < CarVisuals.RimColors.Length; i++)
            {
                int index = i;
                var swatch = Btn("", () => ApplyExtras(index, CurrentHat()), "swatch");
                swatch.style.backgroundColor = CarVisuals.RimColors[i];
                rimChips.Add(swatch);
                rimButtons.Add(swatch);
            }
            garage.Add(rimChips);

            garage.Add(Loc.Bind(Text("", "section"), "ui.garage.hat"));
            hatName = Text("", "picker-name");
            garage.Add(Row(Btn("◀", () => StepHat(-1), "btn-small"), hatName, Btn("▶", () => StepHat(1), "btn-small")));

            void StepHat(int step)
            {
                // -1 (no hat), then every hat, round and round.
                int count = CarVisuals.HatIds.Length + 1;
                int next = ((CurrentHat() + 1 + step) % count + count) % count - 1;
                ApplyExtras(CurrentRim(), next);
            }

            void ApplyExtras(int rim, int hatIndex)
            {
                var local = NetworkPlayer.Local;
                if (local) local.ChangeExtras(rim, hatIndex);
                else
                {
                    PlayerProfile.RimColor = rim;
                    PlayerProfile.Hat = hatIndex;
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
                modelLock.text = locked && library ? Loc.T("ui.garage.locked", ("a", Progression.CarLevel(library[model].displayName))) : "";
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
                    bool open = Progression.IsPaintOpen(i);
                    buttons[i].EnableInClassList("swatch--active", i == color);
                    buttons[i].EnableInClassList("swatch--locked", !open);
                    buttons[i].text = open ? "" : Progression.PaintLevel(i).ToString();
                    buttons[i].tooltip = open ? PlayerProfile.ColorNames[i] : Loc.T("ui.garage.paint.locked", ("b", PlayerProfile.ColorNames[i]), ("a", Progression.PaintLevel(i)));
                }
                int rimNow = CurrentRim();
                rimStock.EnableInClassList("swatch--active", rimNow < 0);
                for (int i = 0; i < rimButtons.Count; i++)
                {
                    rimButtons[i].EnableInClassList("swatch--active", i == rimNow);
                    rimButtons[i].tooltip = PlayerProfile.RimName(i);
                }
                hatName.text = PlayerProfile.HatName(CurrentHat());
                int finish = CurrentFinish();
                for (int i = 0; i < finishButtons.Count; i++)
                {
                    bool open = Progression.IsFinishOpen(i);
                    string name = PlayerProfile.FinishName(i);
                    finishButtons[i].text = open ? name : Loc.T("ui.garage.finish.locked", ("b", name), ("a", Progression.FinishLevel(i)));
                    finishButtons[i].EnableInClassList("chip--active", i == finish);
                    finishButtons[i].SetEnabled(open);
                }
            }

            // Every car is shown, the locked ones too (what a level will open), but only an open one is driven.
            void ChangeModel(int step)
            {
                int from = browsed >= 0 ? browsed : CurrentModel();
                int next = library ? library.Step(from, step) : (from + step + modelCount) % modelCount;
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
                var fresh = LevelBlock();
                garage.Insert(garage.IndexOf(levelBlock), fresh);
                levelBlock.RemoveFromHierarchy();
                levelBlock = fresh;
                browsed = -1;
                Refresh();
            };

            Refresh();
            return garage;
        }

        static int CurrentModel() => NetworkPlayer.Local ? NetworkPlayer.Local.CarModel : PlayerProfile.CarModel;
        static int CurrentColor() => NetworkPlayer.Local ? NetworkPlayer.Local.ColorChoice : PlayerProfile.ColorIndex;
        static int CurrentFinish() => NetworkPlayer.Local ? (int)NetworkPlayer.Local.Finish : PlayerProfile.Finish;
        static int CurrentRim() => NetworkPlayer.Local ? NetworkPlayer.Local.RimColor : PlayerProfile.RimColor;
        static int CurrentHat() => NetworkPlayer.Local ? NetworkPlayer.Local.Hat : PlayerProfile.Hat;

        /// <summary>Offline: show the saved look on the drivable car (OfflineOnly) right away.</summary>
        static void ApplyOfflineLook()
        {
            var offline = FindAnyObjectByType<OfflineOnly>();
            if (!offline || !offline.TryGetComponent(out CarVisuals visuals)) return;
            visuals.SetModel(Progression.OpenModel(visuals.Library, PlayerProfile.CarModel));
            int color = Progression.OpenPaint(PlayerProfile.ColorIndex);
            visuals.SetColor(color >= 0 && color < NetworkPlayer.PaintColors.Length ? NetworkPlayer.PaintColors[color] : NetworkPlayer.SlotColors[0]);
            visuals.SetFinish((PaintFinish)Progression.OpenFinish(PlayerProfile.Finish));
            visuals.SetRimColor(PlayerProfile.RimColor);
            visuals.SetHat(PlayerProfile.Hat);
        }
    }
}
