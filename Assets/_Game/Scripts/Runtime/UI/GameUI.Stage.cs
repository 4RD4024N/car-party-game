using CarParty.Cameras.Studio;
using CarParty.Fx;
using CarParty.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    // the stage's panel (Cameras.Studio.StageDirector), practice only: record and play the drive, the map's hour, the cars and their looks
    public partial class GameUI
    {
        static readonly string[] LineUpKeys = { "stage.lineup.row", "stage.lineup.ring", "stage.lineup.convoy" };
        static readonly string[] HourKeys = { "stage.hour.own", "stage.hour.sunny", "stage.hour.sunset", "stage.hour.evening" };

        VisualElement stagePanel, stageRec;
        ScrollView stageCars;
        Slider stageTime;
        Button stageRecord, stagePlay, stageLoop, stageOwn, stagePark;
        Label stageRecTime, stageClock, stageNote;
        readonly Button[] stageHours = new Button[4];
        int stageRevision = -1;
        VisualElement stageScenes;
        Button stageNew, stageReset, stageDrop, stageStudio;
        readonly Button[] stageLineUps = new Button[3];
        // a button that throws something away asks once more: which one, and until when
        Button stageAsked;
        float stageAskedUntil;
        string stageLanguage;

        void BuildStage()
        {
            stageRec = With(new VisualElement(), "stage-rec");
            stageRec.pickingMode = PickingMode.Ignore;
            stageRec.Add(With(new VisualElement(), "studio-rec-dot"));
            stageRecTime = Text("", "studio-rec-time");
            stageRec.Add(stageRecTime);
            root.Add(stageRec);

            stagePanel = With(new VisualElement(), "stage");
            var head = With(new VisualElement(), "stage-row");
            head.Add(Loc.Bind(Text("", "studio-title"), "stage.title"));
            head.Add(Spacer());
            head.Add(Loc.Bind(StageSmall("", () => StageDirector.Instance.ClosePanel()), "stage.close"));
            stagePanel.Add(head);

            stageScenes = With(new VisualElement(), "stage-row", "stage-row--wrap");
            stagePanel.Add(stageScenes);
            var sceneTools = With(new VisualElement(), "stage-row");
            sceneTools.Add(stageNew = StageWide(() => StageDirector.Instance.NewScene()));
            sceneTools.Add(stageReset = StageWide(() => StageAsk(stageReset, () => StageDirector.Instance.ResetScene())));
            sceneTools.Add(stageDrop = StageWide(() => StageAsk(stageDrop, () => StageDirector.Instance.DeleteScene())));
            stagePanel.Add(sceneTools);

            var transport = With(new VisualElement(), "stage-row");
            transport.Add(stageRecord = Btn("", () => StageDirector.Instance.ToggleRecording(), "btn-small", "stage-btn", "stage-btn--wide"));
            transport.Add(stagePlay = Btn("", () => StageDirector.Instance.TogglePlay(), "btn-small", "stage-btn", "stage-btn--wide"));
            stagePanel.Add(transport);

            var time = With(new VisualElement(), "stage-row");
            stageTime = With(new Slider(0f, 1f) { focusable = false }, "slider", "stage-time");
            stageTime.RegisterValueChangedCallback(e => StageDirector.Instance.Seek(e.newValue));
            time.Add(stageTime);
            stageClock = Text("", "stage-clock");
            time.Add(stageClock);
            stagePanel.Add(time);

            var options = With(new VisualElement(), "stage-row");
            options.Add(stageLoop = Btn("", () => StageDirector.Instance.Loop = !StageDirector.Instance.Loop, "btn-small", "stage-btn", "stage-btn--wide"));
            options.Add(stageOwn = Btn("", () => StageDirector.Instance.HideOwn = !StageDirector.Instance.HideOwn, "btn-small", "stage-btn", "stage-btn--wide"));
            stagePanel.Add(options);

            stagePanel.Add(Loc.Bind(Text("", "stage-section"), "stage.hour"));
            var hours = With(new VisualElement(), "stage-row");
            for (int i = 0; i < stageHours.Length; i++)
            {
                var hour = (MapHour)i;
                stageHours[i] = Btn("", () => StageDirector.Instance.SetHour(hour), "btn-small", "stage-btn", "stage-btn--wide");
                hours.Add(stageHours[i]);
            }
            stagePanel.Add(hours);

            stagePanel.Add(Loc.Bind(Text("", "stage-section"), "stage.lineup"));
            var lineUps = With(new VisualElement(), "stage-row");
            lineUps.Add(stageLineUps[0] = StageWide(() => StageDirector.Instance.LineUpRow()));
            lineUps.Add(stageLineUps[1] = StageWide(() => StageDirector.Instance.LineUpRing()));
            lineUps.Add(stageLineUps[2] = StageWide(() => StageDirector.Instance.LineUpConvoy()));
            stagePanel.Add(lineUps);

            stagePanel.Add(Loc.Bind(Text("", "stage-section"), "stage.cars"));
            stageCars = With(new ScrollView(ScrollViewMode.Vertical), "stage-cars");
            stageCars.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            stagePanel.Add(stageCars);
            stagePanel.Add(stagePark = Btn("", () => StageDirector.Instance.Park(), "btn-small", "stage-btn"));
            stagePanel.Add(stageStudio = Btn("", StudioCam.Toggle, "btn-small", "stage-btn"));
            stageNote = Text("", "stage-note");
            stagePanel.Add(stageNote);
            root.Add(stagePanel);
            Show(stagePanel, false);
            Show(stageRec, false);
        }

        static Button StageWide(System.Action onClick) => Btn("", onClick, "btn-small", "stage-btn", "stage-btn--wide");

        void StageAsk(Button button, System.Action act)
        {
            if (stageAsked == button && Time.unscaledTime < stageAskedUntil)
            {
                stageAsked = null;
                act();
                return;
            }
            stageAsked = button;
            stageAskedUntil = Time.unscaledTime + 3f;
        }

        void StageAskable(Button button, string key, bool enabled)
        {
            bool asking = stageAsked == button && Time.unscaledTime < stageAskedUntil;
            button.text = Loc.T(asking ? "stage.sure" : key);
            button.EnableInClassList("stage-btn--rec", asking);
            button.SetEnabled(enabled);
        }

        static bool StagePanelUp => StageDirector.Instance && StageDirector.Instance.PanelOpen;

        void RefreshStage(bool clean)
        {
            var stage = StageDirector.Instance;
            bool recording = stage && stage.Recording;
            bool up = stage && stage.PanelOpen && !clean && !menuOpen;
            Show(stageRec, recording && !menuOpen);
            if (recording) SetText(stageRecTime, $"F8 · {StageTime(stage.Clock)}");
            Show(stagePanel, up);
            if (!up) return;

            stageNew.text = Loc.T("stage.scene.new");
            stageNew.SetEnabled(!recording && stage.Scenes.Count < StageDirector.MaxScenes);
            StageAskable(stageReset, "stage.scene.reset", !recording);
            StageAskable(stageDrop, "stage.scene.delete", !recording);
            stageScenes.SetEnabled(!recording);
            for (int i = 0; i < stageLineUps.Length; i++)
            {
                stageLineUps[i].text = Loc.T(LineUpKeys[i]);
                stageLineUps[i].SetEnabled(!recording && !stage.Full);
            }
            stageStudio.text = Loc.T("stage.studio");
            stageStudio.EnableInClassList("stage-btn--on", StudioCam.Active);
            stageRecord.text = Loc.T(recording ? "stage.record.stop" : "stage.record");
            stageRecord.EnableInClassList("stage-btn--rec", recording);
            stagePlay.text = Loc.T(stage.Playing ? "stage.pause" : "stage.play");
            stagePlay.SetEnabled(!recording && stage.Length > 0f);
            stageLoop.text = Loc.T("stage.loop");
            stageLoop.EnableInClassList("stage-btn--on", stage.Loop);
            stageOwn.text = Loc.T("stage.own");
            stageOwn.EnableInClassList("stage-btn--on", stage.HideOwn);
            stagePark.text = Loc.T("stage.park");
            stagePark.SetEnabled(!recording && !stage.Full);
            stageTime.SetEnabled(!recording && stage.Length > 0f);
            stageTime.highValue = Mathf.Max(0.01f, stage.Length);
            stageTime.SetValueWithoutNotify(recording ? 0f : stage.Clock);
            SetText(stageClock, recording ? StageTime(stage.Clock) : $"{StageTime(stage.Clock)} / {StageTime(stage.Length)}");
            for (int i = 0; i < stageHours.Length; i++)
            {
                stageHours[i].text = Loc.T(HourKeys[i]);
                stageHours[i].EnableInClassList("stage-btn--on", (int)MapHours.Shown == i);
            }
            bool noteUp = Time.unscaledTime - stage.NoteAt < 4f;
            SetText(stageNote, noteUp ? stage.Note : Loc.T("stage.hint"));
            stageCars.SetEnabled(!recording);
            if (stage.Revision != stageRevision || stageLanguage != Loc.Language) BuildStageCars(stage);
        }

        static string StageTime(float seconds) => $"{(int)seconds / 60}:{seconds % 60f:00.0}";

        void BuildStageCars(StageDirector stage)
        {
            stageRevision = stage.Revision;
            stageLanguage = Loc.Language;
            stageScenes.Clear();
            foreach (int scene in stage.Scenes)
            {
                var chip = StageSmall(Loc.T("stage.scene", ("a", scene)), () => stage.PickScene(scene));
                chip.EnableInClassList("stage-btn--on", scene == stage.Scene);
                stageScenes.Add(chip);
            }
            stageCars.Clear();
            if (stage.Actors.Count == 0) stageCars.Add(Text(Loc.T("stage.cars.none"), "stage-empty"));
            for (int i = 0; i < stage.Actors.Count; i++)
            {
                int at = i;
                var part = stage.Actors[i].Part;
                var card = With(new VisualElement(), "stage-car");
                var top = With(new VisualElement(), "stage-row");
                top.Add(Text((i + 1).ToString(), "studio-chip-key"));
                top.Add(StageSmall("<", () => stage.StepModel(at, -1)));
                top.Add(Text(stage.ModelName(i), "stage-car-name"));
                top.Add(StageSmall(">", () => stage.StepModel(at, 1)));
                var paint = StageSmall("", () => stage.StepColor(at));
                paint.AddToClassList("stage-paint");
                paint.style.backgroundColor = part.Look.color;
                top.Add(paint);
                card.Add(top);

                var low = With(new VisualElement(), "stage-row");
                if (part.Take != null)
                {
                    low.Add(StageSmall("-", () => stage.ShiftDelay(at, -0.5f)));
                    low.Add(Text(Loc.T("stage.car.delay", ("a", part.Delay.ToString("0.0"))), "stage-car-info"));
                    low.Add(StageSmall("+", () => stage.ShiftDelay(at, 0.5f)));
                }
                else low.Add(Text(Loc.T("stage.car.parked"), "stage-car-info"));
                low.Add(Spacer());
                low.Add(StageSmall(Loc.T("stage.car.goto"), () => stage.GoTo(at)));
                low.Add(StageSmall(Loc.T("stage.car.copy"), () => stage.Duplicate(at)));
                var delete = StageSmall(Loc.T("stage.car.delete"), () => stage.Delete(at));
                delete.AddToClassList("stage-btn--rec");
                low.Add(delete);
                card.Add(low);
                stageCars.Add(card);
            }
        }

        static Button StageSmall(string text, System.Action onClick) => Btn(text, onClick, "btn-small", "stage-btn", "stage-btn--mini");
    }
}
