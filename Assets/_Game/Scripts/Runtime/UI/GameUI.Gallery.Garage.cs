#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using CarParty.Cars;
using CarParty.Dev;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>Editor only: the garage menu and the car editor in the UI gallery, in the real 3D garage with the real car, and the few
    /// buttons that may be pressed there: those that move about or change the car, never one that starts, joins or saves anything.</summary>
    public partial class GameUI
    {
        // the gallery's car on its lift (null outside its garage screens)
        static CarVisuals galleryCar;
        int galleryBody = -1;

        static readonly (string name, EditorPart part)[] GalleryEditorParts =
        {
            ("Araba", EditorPart.Car), ("Boya", EditorPart.Paint), ("Jant", EditorPart.RimStyle), ("Lastik", EditorPart.Tyre),
            ("Ön parçalar", EditorPart.Parts + (int)CarPartSlots.In(CarPartArea.Front)[0]), ("Yan parçalar", EditorPart.Parts + (int)CarPartSlots.In(CarPartArea.Side)[0]),
            ("Arka parçalar", EditorPart.Parts + (int)CarPartSlots.In(CarPartArea.Rear)[0]), ("Neon", EditorPart.Neon), ("Şapka", EditorPart.Hat),
            ("Anten süsü", EditorPart.Topper), ("Korna", EditorPart.Horn), ("Plaka", EditorPart.Plate), ("Kayıtlı", EditorPart.Saved),
            ("Motor", EditorPart.Parts + (int)CarPartSlot.Engine),
        };

        static string[] GalleryEditorNames()
        {
            var names = new List<string>();
            foreach (var (name, _) in GalleryEditorParts) names.Add(name);
            return names.ToArray();
        }

        void GalleryGarage(Page to, int drawer = -1)
        {
            (garage, garageCam, galleryCar) = galleryStage.MakeGarage();
            offlineCar = galleryCar.GetComponent<CarController>();
            view = View.Main;
            menuOpen = openMenuWithEscape = true;
            ApplyOfflineLook();
            GalleryFitCar();
            EnsureDevicePanel();
            garage.Enter(garageCam, snap: true);
            garage.Park(offlineCar);
            GalleryFitCar();
            garageActive = garageEnteredOnce = true;
            titleScreen.AddToClassList("title-screen--garage");
            mainMenuIndex = root.IndexOf(mainMenu);
            foreach (var layer in new[] { garageLabels, chestLabels }) Show(layer, true);
            Show(titleError, false);
            Show(titleRejoin, false);
            BuildTitlePlayer();
            settingsDrawer = drawer;
            rig.Cut(TitleShot);
            ShowPage(to);
            GalleryMenuNotes();
            rig.Cut(PageShot);
            garage.SetFocus(page == Page.Title ? focusSpot : null);
            MarkFocus();
        }

        void GalleryEditor(int shown)
        {
            GalleryGarage(Page.Garage);
            if (shown > 0)
            {
                var part = GalleryEditorParts[shown].part;
                // a car that has parts there, when the player's own has none
                var library = Library;
                for (int i = 0; library && i < library.Count && !EditorGroupShown(GroupOf(part)); i++)
                    if (library.Selectable(i) == i && Progression.IsCarOpen(library, i)) EditorLook(i, CurrentColor(), CurrentFinish());
                OpenEditorPart(part);
            }
            GalleryFitCar();
            rig.Cut(EditorShot);
        }

        // the body's box, which in the game comes with the physics shape, and the car down on its wheels
        void GalleryFitCar()
        {
            galleryBody = galleryCar.BodyVersion;
            var car = galleryCar.transform;
            car.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var box = new Bounds();
            bool any = false;
            var body = car.Find(CarVisuals.BodyName);
            if (body)
                foreach (var r in body.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!r.enabled || r.transform.parent && r.transform.parent.name == "LampRig" || r.name.StartsWith("Hat") || r.name.StartsWith("Kit")) continue;
                    if (any) box.Encapsulate(r.bounds);
                    else box = r.bounds;
                    any = true;
                }
            if (any) UiGalleryStage.SetField(offlineCar, "bodyBounds", box);
            garage.GalleryStand(car);
        }

        // UpdateGarage without the mouse and the keys, which are the editor's here
        void GalleryGarageTick()
        {
            if (!garageActive) return;
            float now = UiClock.Now, dt = UiClock.Delta;
            if (galleryCar.BodyVersion != galleryBody) GalleryFitCar();
            else garage.GalleryStand(galleryCar.transform);
            garage.GalleryTick();
            TickQuit(now);
            TickStation(now);
            rig.Tick(now, dt);
            Vector3 at = rig.Position;
            Quaternion turn = rig.Rotation;
            if (page != Page.Garage) carTurn.Return();
            carTurn.Ease(dt);
            if (carTurn.Turned)
            {
                carTurn.Apply(garage.CarFocus, ref at, ref turn);
                at = garage.RoundTheCar(at);
            }
            garageCam.transform.SetPositionAndRotation(garage.KeepInside(at, 0.3f), turn);
            garageCam.fieldOfView = rig.Fov;

            bool title = page == Page.Title;
            Show(titleScreen, title);
            Show(titlePlayer, title && quitStage == 0);
            Show(mainMenu, !title && page != Page.Garage && !ChestView);
            PlaceLabels();
            PlaceChestLabels();
            PlacePlaque();
            PlaceEditor();
        }

        /// <summary>The garage's own screens (the television, a drawer): a panel of their own.</summary>
        internal IPanel GalleryDevice => garageActive && deviceOn != null && deviceRoot != null ? deviceRoot.panel : null;

        internal void GalleryDispose()
        {
            if (garage) garage.GalleryLeave();
            garageActive = false;
            galleryCar = null;
            if (deviceDoc) DestroyImmediate(deviceDoc.gameObject);
            if (devicePanel) DestroyImmediate(devicePanel);
            if (!deviceTexture) return;
            deviceTexture.Release();
            DestroyImmediate(deviceTexture);
        }

        // ---- the pointer over the picture ----

        internal void GalleryHover(Vector2 at)
        {
            if (!garageActive || root?.panel == null) return;
            var over = GalleryButton(root.panel, at);
            if (over == null) return;
            foreach (var (spot, label) in spotLabels)
                if (label == over) FocusSpot(spot);
            int drawer = drawerLabels.IndexOf(over);
            if (drawer >= 0) FocusDrawer(drawer);
        }

        /// <summary>A click on the picture. Returns what to tell when the button there does nothing in the gallery.</summary>
        internal string GalleryPress(Vector2 at)
        {
            const string shut = "Bu düğme galeride çalışmaz: oyunu başlatır, odaya bağlanır ya da gerçek ayarları değiştirir.";
            if (root?.panel == null) return null;
            var button = GalleryButton(root.panel, at);
            if (button == null && garageActive && deviceOn != null)
            {
                // a page on one of the garage's screens: only its tabs
                var there = DeviceScreenToPanel(at);
                button = float.IsNaN(there.x) ? null : GalleryButton(deviceRoot.panel, there);
                int picked = pageTabs.IndexOf(button);
                if (picked >= 0) GalleryTab((Tab)picked, full: true);
                if (button != null && button.ClassListContains("settings-nav"))
                {
                    typeof(Clickable).GetMethod("Invoke", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(button.clickable, new object[] { null });
                    return null;
                }
                bool leave = button != null && button.ClassListContains("sound-back");
                if (leave) GarageBackStep();
                return button == null || picked >= 0 || leave ? null : shut;
            }
            if (button == null) return null;
            bool open = garageActive && (garageHints.Contains(button) || chestLabels.Contains(button)
                || garageLabels.Contains(button) && button != spotLabels[GarageSpot.Solo] && button != spotLabels[GarageSpot.FreeDrive]
                || garageEditor.Contains(button)
                || quitPlate.Contains(button) && button.parent.IndexOf(button) == 1);
            if (!open) return shut;
            tab = Tab.Create; // the list of rooms would ask Steam
            typeof(Clickable).GetMethod("Invoke", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(button.clickable, new object[] { null });
            GalleryMenuNotes();
            return null;
        }

        static Button GalleryButton(IPanel panel, Vector2 at)
        {
            var hit = panel.Pick(at);
            return hit as Button ?? hit?.GetFirstAncestorOfType<Button>();
        }

        /// <summary>Turns the car by hand, as the right button does in the game.</summary>
        internal void GalleryTurn(Vector2 by)
        {
            if (garageActive && page == Page.Garage && !GarageBusy) carTurn.Add(new Vector2(by.x * 0.25f, by.y * 0.15f), rig.Position, garage.CarFocus);
        }

        /// <summary>Escape in the garage: one step back.</summary>
        internal void GalleryBack()
        {
            if (garageActive) GarageBackStep();
        }
    }
}
#endif
