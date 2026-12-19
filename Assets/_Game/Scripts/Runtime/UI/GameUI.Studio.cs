using CarParty.Cameras.Studio;
using CarParty.Localization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    // the studio camera's panel (Cameras.Studio): what is filmed and how, the shots by number, REC, and a clean screen for filming
    public partial class GameUI
    {
        /// <summary>A menu, the chat or a rebind has the keyboard: the studio leaves its keys alone.</summary>
        public static bool KeyboardTaken { get; private set; }

        static readonly string[] ShotKeys =
        {
            "studio.shot.auto", "studio.shot.drone", "studio.shot.free", "studio.shot.orbit", "studio.shot.tracking",
            "studio.shot.heli", "studio.shot.front", "studio.shot.wheel", "studio.shot.tripod", "studio.shot.game",
        };

        VisualElement studioPanel, studioBars, studioHelp, studioRec;
        Label studioShot, studioTarget, studioInfo, studioNote, studioRecTime, studioReason;
        readonly Button[] studioChips = new Button[10];
        string studioSignature;
        bool hudHidden;

        void BuildStudio()
        {
            studioBars = With(new VisualElement(), "studio-bars");
            studioBars.pickingMode = PickingMode.Ignore;
            studioBars.Add(With(new VisualElement(), "studio-bar", "studio-bar--top"));
            studioBars.Add(With(new VisualElement(), "studio-bar", "studio-bar--bottom"));
            root.Add(studioBars);

            studioPanel = With(new VisualElement(), "studio");
            studioPanel.pickingMode = PickingMode.Ignore;

            var plate = With(new VisualElement(), "studio-plate");
            var head = With(new VisualElement(), "studio-head");
            head.Add(Text(Loc.T("studio.title"), "studio-title"));
            studioRec = With(new VisualElement(), "studio-rec");
            studioRec.Add(With(new VisualElement(), "studio-rec-dot"));
            studioRecTime = Text("", "studio-rec-time");
            studioRec.Add(studioRecTime);
            head.Add(studioRec);
            plate.Add(head);
            studioShot = Text("", "studio-shot");
            plate.Add(studioShot);
            studioReason = Text("", "studio-reason");
            plate.Add(studioReason);
            studioTarget = Text("", "studio-target");
            studioTarget.enableRichText = false;
            plate.Add(studioTarget);
            studioPanel.Add(plate);

            studioInfo = Text("", "studio-info");
            studioPanel.Add(studioInfo);

            var strip = With(new VisualElement(), "studio-strip");
            for (int i = 0; i < studioChips.Length; i++)
            {
                var shot = (StudioShot)i;
                var chip = Btn(string.Empty, () => { if (StudioCam.Instance) StudioCam.Instance.Select(shot); }, "studio-chip");
                chip.Add(Text(((i + 1) % 10).ToString(), "studio-chip-key"));
                var name = Text(Loc.T(ShotKeys[i]), "studio-chip-name");
                Loc.Bind(name, ShotKeys[i]);
                chip.Add(name);
                studioChips[i] = chip;
                strip.Add(chip);
            }
            studioPanel.Add(strip);

            studioNote = Text("", "studio-note");
            studioPanel.Add(studioNote);

            studioHelp = With(new VisualElement(), "studio-help", "panel");
            studioHelp.pickingMode = PickingMode.Ignore;
            studioHelp.Add(Loc.Bind(Text("", "section"), "studio.help.title"));
            foreach (string key in new[]
                     {
                         "studio.help.shots", "studio.help.target", "studio.help.move", "studio.help.drone", "studio.help.dronepad",
                         "studio.help.zoom", "studio.help.clean", "studio.help.photo", "studio.help.film", "studio.help.auto", "studio.help.time", "studio.help.close",
                     })
                studioHelp.Add(Loc.Bind(Text("", "studio-help-line"), key));
            studioPanel.Add(studioHelp);
            root.Add(studioPanel);
            Show(studioPanel, false);
            Show(studioBars, false);
        }

        void RefreshStudio()
        {
            KeyboardTaken = ChatFocused || Controls.KeyBindings.Busy || (menuOpen && view is View.Main or View.Match);
            var cam = StudioCam.Instance;
            bool open = cam && StudioCam.Active;
            var keys = Keyboard.current;
            // F2 toggles clean HUD for recording while driving (unused in gameplay, menus, Steam and StudioCam)
            if (!open && !KeyboardTaken && !IntroPlaying && keys != null && keys.f2Key.wasPressedThisFrame
                && !keys.altKey.isPressed && !keys.ctrlKey.isPressed && !keys.shiftKey.isPressed)
                hudHidden = !hudHidden;
            // filming clean: the game's screens go (a menu opened on top still shows)
            bool clean = open && cam.Clean && !menuOpen;
            // the stage's panel stands where the HUD is
            bool hideHud = (hudHidden || StagePanelUp) && !menuOpen;
            for (int i = 0; i < root.childCount; i++)
            {
                var child = root[i];
                if (child == studioPanel || child == studioBars || child == stagePanel || child == stageRec) continue;
                bool hide = clean || (hideHud && (child == hud || child == roomHint || (child == chatPanel && !ChatFocused)));
                child.style.visibility = hide ? Visibility.Hidden : StyleKeyword.Null;
            }
            Show(studioBars, open && cam.Letterbox);
            Show(studioPanel, open && !clean);
            RefreshStage(clean);
            if (!open || clean) return;

            int shown = (int)cam.Shot;
            for (int i = 0; i < studioChips.Length; i++)
            {
                studioChips[i].EnableInClassList("studio-chip--on", i == shown);
                studioChips[i].EnableInClassList("studio-chip--live", cam.Shot == StudioShot.Auto && i == (int)cam.ShownShot);
            }
            string shot = Loc.T(ShotKeys[(int)cam.ShownShot]);
            if (cam.Shot == StudioShot.Auto) shot = Loc.T("studio.auto.on", ("a", shot));
            if (cam.Shot == StudioShot.Game) shot += " · " + cam.GameViewName;
            SetText(studioShot, shot);
            SetText(studioReason, cam.Shot == StudioShot.Auto ? cam.Director.Reason : string.Empty);
            SetText(studioTarget, cam.Target ? Loc.T("studio.target", ("player", StageDirector.NameOf(cam.Target))) : Loc.T("studio.target.none"));

            var recorder = StudioRecorder.Instance;
            bool recording = recorder && recorder.Recording;
            Show(studioRec, recording);
            if (recording)
            {
                int s = Mathf.FloorToInt(recorder.Seconds);
                SetText(studioRecTime, $"REC {s / 60:00}:{s % 60:00}");
            }

            string info = Loc.T("studio.info.lens", ("a", Mathf.RoundToInt(StudioCam.FieldOfView)));
            if (cam.ShownShot == StudioShot.Drone)
                info += "\n" + Loc.T(cam.Drone.Acro ? "studio.info.acro" : "studio.info.level", ("a", Mathf.RoundToInt(cam.Drone.Speed * 3.6f)));
            if (cam.Shot == StudioShot.Heli) info += "\n" + Loc.T("studio.info.heli");
            if (cam.Shot == StudioShot.Game) info += "\n" + Loc.T("studio.info.game");
            if (cam.Focus) info += "\n" + Loc.T("studio.info.focus");
            if (cam.Letterbox) info += "\n" + Loc.T("studio.info.letterbox");
            if (StudioCam.CanBendTime && cam.TimeScale < 1f)
                info += "\n" + (cam.TimeScale <= 0f ? Loc.T("studio.info.frozen") : Loc.T("studio.info.slow", ("a", cam.TimeScale.ToString("0.##"))));
            if (StudioRecorder.AutoRecord && StudioRecorder.Available) info += "\n" + Loc.T("studio.info.autorec");
            info += "\n" + Loc.T("studio.info.help");
            SetText(studioInfo, info);

            bool noteUp = Time.unscaledTime - cam.NoteAt < 2.5f;
            SetText(studioNote, noteUp ? cam.Note : string.Empty);
            Show(studioNote, noteUp);
            Show(studioHelp, cam.Help);
        }
    }
}
