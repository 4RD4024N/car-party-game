using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Localization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>Settings in the garage: the camera first stops in front of the tool chest, a category's name on each drawer.
    /// Picking one opens it and the camera goes down into its tray (the page); Escape shuts it and steps back to the chest.</summary>
    public partial class GameUI
    {
        VisualElement chestLabels;
        readonly List<Button> drawerLabels = new();
        int drawerFocus;

        /// <summary>Settings is up in the garage with no drawer open: the chest from in front.</summary>
        bool ChestView => garageActive && page == Page.Settings && settingsDrawer < 0;

        void BuildChestLabels()
        {
            chestLabels = With(new VisualElement(), "garage-labels");
            chestLabels.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < DrawerKeys.Length; i++)
            {
                int index = i;
                var label = Loc.Bind(With(new Button(() => PickDrawer(index)) { focusable = false }, "garage-label", "chest-label"), DrawerKeys[i]);
                label.RegisterCallback<PointerEnterEvent>(_ => FocusDrawer(index));
                label.style.display = DisplayStyle.None;
                var anchor = With(new VisualElement(), "garage-label-anchor");
                anchor.pickingMode = PickingMode.Ignore;
                anchor.Add(label);
                chestLabels.Add(anchor);
                drawerLabels.Add(label);
            }
            root.Add(chestLabels);
        }

        void ChestShot(out Vector3 position, out Quaternion rotation, out float fov)
        {
            fov = ScreenFov;
            garage.ChestFrontCamera(fov, garageCam ? garageCam.aspect : 16f / 9f, out position, out rotation);
        }

        // each drawer's name on its front once the camera is there
        void PlaceChestLabels()
        {
            if (chestLabels == null) return;
            float now = Time.unscaledTime;
            bool up = ChestView && (!rig.Moving(now) || rig.Progress(now) >= 0.8f) && !GarageBusy && root.panel != null;
            for (int i = 0; i < drawerLabels.Count; i++)
            {
                var label = drawerLabels[i];
                bool visible = up && i < garage.Drawers;
                Vector3 at = default;
                if (visible)
                {
                    at = garageCam.WorldToScreenPoint(garage.DrawerFront(i));
                    visible = at.z > 0.1f;
                }
                label.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                label.EnableInClassList("garage-label--focus", i == drawerFocus);
                if (!visible) continue;
                float em = label.resolvedStyle.fontSize > 1f ? label.resolvedStyle.fontSize : 30f;
                float wide = label.text.Length * em * 0.46f + 56f;
                label.style.width = wide;
                label.style.minWidth = wide;
                var panelPoint = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(at.x, garageCam.pixelHeight - at.y));
                var local = chestLabels.WorldToLocal(panelPoint);
                // centred on the drawer front, not standing on it like the title's strips
                label.parent.style.left = local.x - AnchorWidth * 0.5f;
                label.parent.style.top = local.y - AnchorHeight * 0.5f;
            }
        }

        void ChestInput(Keyboard keys, Mouse mouse, Gamepad pad, bool overUi)
        {
            if (mouse != null && garageCam && !overUi)
            {
                var ray = garageCam.ScreenPointToRay(mouse.position.ReadValue());
                int drawer = garage.DrawerAt(ray);
                if (drawer >= 0 && mouse.delta.ReadValue().sqrMagnitude > 0.25f) FocusDrawer(drawer);
                if (drawer >= 0 && mouse.leftButton.wasPressedThisFrame)
                {
                    PickDrawer(drawer);
                    return;
                }
            }
            int step = 0;
            if (keys != null)
            {
                if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) step = -1;
                else if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) step = 1;
            }
            if (step == 0 && pad != null)
            {
                var dir = PadDirection(pad);
                if (dir.y > 0.5f) step = -1;
                else if (dir.y < -0.5f) step = 1;
            }
            if (step != 0 && garage.Drawers > 0) FocusDrawer(((drawerFocus + step) % garage.Drawers + garage.Drawers) % garage.Drawers);
            bool submit = keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame)
                          || pad != null && pad.buttonSouth.wasPressedThisFrame;
            if (submit) PickDrawer(drawerFocus);
            if (pad != null && pad.buttonEast.wasPressedThisFrame) GarageBackStep();
        }

        void FocusDrawer(int index)
        {
            if (index == drawerFocus) return;
            drawerFocus = index;
            SoundBank.PlayUi(SoundBank.UiHover, 0.35f);
        }

        void PickDrawer(int index)
        {
            if (!ChestView || GarageBusy) return;
            drawerFocus = index;
            SoundBank.PlayUi(SoundBank.UiClick, 0.6f);
            OpenDrawer(index);
        }

        // Escape in an open drawer: it shuts and the camera steps back to the chest's front
        bool CloseDrawerToChest()
        {
            if (!garageActive || page != Page.Settings || settingsDrawer < 0) return false;
            drawerFocus = settingsDrawer;
            settingsDrawer = -1;
            SetPadFocus(null);
            ShowPage(Page.Settings);
            return true;
        }
    }
}
