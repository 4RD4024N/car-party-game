using System;
using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace CarParty.Dev
{
    /// <summary>
    /// The drive lab (scene DriveLab, menu Car Party/Drive Lab): drive any model and turn its values while it moves, old and
    /// new a key apart. Offline and alone; the game's own values are never written (<see cref="DriveLabValues"/>).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class DriveLab : MonoBehaviour
    {
        /// <summary>A place to start from, rolling at speed (m/s).</summary>
        [Serializable]
        public struct Spot
        {
            public string name;
            public Transform at;
            public float speed;
        }

        [SerializeField] LocalCarDriver driver;
        [SerializeField] Spot[] spots = Array.Empty<Spot>();

        CarController car;
        CarVisuals visuals;
        Cameras.ChaseCamera chase;
        DriveLabValues values;
        int spot;

        static readonly Color Ground = new(0.06f, 0.07f, 0.09f, 0.86f), Dim = new(0.66f, 0.7f, 0.76f), Accent = new(1f, 0.72f, 0.2f),
            Good = new(0.35f, 0.85f, 0.5f), Bad = new(1f, 0.35f, 0.3f);

        VisualElement panel, revBar;
        Label carName, mode, note, gauges, timing;
        readonly List<Action> refresh = new();
        readonly (VisualElement bar, Label text)[] tyres = new (VisualElement, Label)[4];
        float noteUntil;
        bool panelOpen = true;

        // 0-100 from a standstill, and 100-0 on the brake
        float launchAt = -1f, lastLaunch, bestLaunch, brakeFrom, lastBrake;
        Vector3 brakeAt;

        void Start()
        {
            car = driver.GetComponent<CarController>();
            visuals = driver.GetComponent<CarVisuals>();
            chase = FindAnyObjectByType<Cameras.ChaseCamera>();
            values = new DriveLabValues(car, visuals.Library);
            BuildUi();
            values.SetModel(visuals.Model);
            if (values.Load()) Note("Kayıtlı ayarlar yüklendi");
            GoTo(0);
            Refresh();
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.f1Key.wasPressedThisFrame)
                {
                    panelOpen = !panelOpen;
                    panel.style.display = panelOpen ? DisplayStyle.Flex : DisplayStyle.None;
                }
                if (keys.f2Key.wasPressedThisFrame || keys.tabKey.wasPressedThisFrame) Compare();
                if (keys.pageUpKey.wasPressedThisFrame) NextCar(-1);
                if (keys.pageDownKey.wasPressedThisFrame) NextCar(1);
                if (keys.f5Key.wasPressedThisFrame) Save();
                for (int i = 0; i < spots.Length && i < 9; i++)
                    if (keys[Key.Digit1 + i].wasPressedThisFrame) GoTo(i);
            }
            if (chase) chase.FreeMouse = panelOpen;
            StepTiming();
            UpdateGauges();
            if (note != null && Time.unscaledTime > noteUntil) note.text = "";
        }

        void NextCar(int step)
        {
            var library = visuals.Library;
            int next = visuals.Model;
            do next = (next + step + library.Count) % library.Count;
            while (!library.IsSelectable(next) && next != visuals.Model);
            visuals.SetModel(next);
            values.SetModel(next);
            bestLaunch = lastLaunch = lastBrake = 0f;
            launchAt = -1f;
            GoTo(spot);
            Refresh();
        }

        void Compare()
        {
            values.Compare(!values.UseEdits);
            Refresh();
        }

        void GoTo(int index)
        {
            if (index < 0 || index >= spots.Length || !spots[index].at) return;
            spot = index;
            var at = spots[index].at;
            car.Teleport(at.position, at.rotation);
            driver.SetStart(at.position, at.rotation);
            launchAt = -1f;
            brakeFrom = 0f;
            if (spots[index].speed <= 0f) return;
            car.Body.linearVelocity = at.forward * spots[index].speed;
            car.Sim?.StartRolling();
        }

        void Save() => Note("Kaydedildi: " + values.Save());

        void Note(string text)
        {
            note.text = text;
            noteUntil = Time.unscaledTime + 6f;
        }

        void StepTiming()
        {
            float speed = car.Velocity.magnitude;
            if (speed < 0.4f) launchAt = car.Throttle > 0.1f ? Time.time : -1f;
            else if (launchAt > 0f && car.Throttle < 0.5f) launchAt = -1f;
            else if (launchAt > 0f && speed >= 100f / 3.6f)
            {
                lastLaunch = Time.time - launchAt;
                bestLaunch = bestLaunch > 0f ? Mathf.Min(bestLaunch, lastLaunch) : lastLaunch;
                launchAt = -1f;
            }

            bool braking = car.Throttle < -0.5f && car.ForwardSpeed > 0f;
            if (braking && brakeFrom <= 0f && speed >= 100f / 3.6f)
            {
                brakeFrom = speed;
                brakeAt = car.transform.position;
            }
            else if (brakeFrom > 0f && speed < 0.5f)
            {
                // from whatever speed it was, as if from 100
                lastBrake = Vector3.Distance(brakeAt, car.transform.position) * Mathf.Pow(100f / 3.6f / brakeFrom, 2f);
                brakeFrom = 0f;
            }
            else if (!braking && speed > 0.5f) brakeFrom = 0f;
        }

        void UpdateGauges()
        {
            var sim = car.Sim;
            if (sim == null) return;
            float revs = car.EngineRpm;
            revBar.style.width = Length.Percent(revs * 100f);
            revBar.style.backgroundColor = car.EngineLimiting ? Bad : revs > 0.85f ? Accent : Good;
            int gear = car.Gearbox.Gear;
            gauges.text = $"{car.Velocity.magnitude * 3.6f:0} km/s  ·  vites {(gear < 0 ? "G" : gear.ToString())}/{car.Gearbox.GearCount}  ·  " +
                          $"devir %{revs * 100f:0}  ·  çekiş %{car.Gearbox.Pull * 100f:0}  ·  kayma {sim.SlideAngle:0}°";
            timing.text = $"0-100: {Seconds(lastLaunch)}  ·  en iyi: {Seconds(bestLaunch)}  ·  100-0: {(lastBrake > 0f ? $"{lastBrake:0} m" : "-")}";
            for (int i = 0; i < tyres.Length && i < car.Wheels.Count; i++)
            {
                var wheel = car.Wheels[i];
                float used = wheel.grounded ? wheel.combinedSlip : 0f;
                tyres[i].bar.style.height = Length.Percent(Mathf.Clamp01(used / 2f) * 100f);
                tyres[i].bar.style.backgroundColor = used > 1.5f ? Bad : used > 1f ? Accent : Good;
                tyres[i].text.text = wheel.grounded ? $"%{used * 100f:0}\nısı %{wheel.heat * 100f:0}" : "havada";
            }
        }

        static string Seconds(float t) => t > 0f ? t.ToString("0.00") + " sn" : "-";

        void Refresh()
        {
            carName.text = visuals.Library[visuals.Model].displayName;
            mode.text = values.UseEdits ? "YENİ ayar" : "ESKİ ayar (oyundaki)";
            mode.style.color = values.UseEdits ? Accent : Dim;
            foreach (var action in refresh) action();
        }

        // ---- the panel: built here, no focus anywhere, so the driving keys never move a slider ----

        void BuildUi()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.style.flexGrow = 1f;
            root.pickingMode = PickingMode.Ignore;

            panel = Box(root);
            panel.style.position = Position.Absolute;
            panel.style.left = panel.style.top = panel.style.bottom = 16f;
            panel.style.width = 470f;

            var head = Row(panel);
            Button(head, "<", () => NextCar(-1));
            carName = Text(head, "", 24, Color.white);
            carName.style.flexGrow = 1f;
            carName.style.unityTextAlign = TextAnchor.MiddleCenter;
            Button(head, ">", () => NextCar(1));
            mode = Text(panel, "", 16, Accent);
            mode.style.unityTextAlign = TextAnchor.MiddleCenter;

            var tools = Row(panel);
            tools.style.flexWrap = Wrap.Wrap;
            tools.style.marginTop = 6f;
            Button(tools, "Eski / Yeni (Tab)", Compare);
            Button(tools, "Kaydet (F5)", Save);
            Button(tools, "Arabayı sıfırla", () => { values.ResetCar(); Refresh(); });
            Button(tools, "Hepsini sıfırla", () => { values.ResetAll(); Refresh(); });

            var places = Row(panel);
            places.style.flexWrap = Wrap.Wrap;
            for (int i = 0; i < spots.Length; i++)
            {
                int index = i;
                Button(places, $"{i + 1} {spots[i].name}", () => GoTo(index));
            }

            var list = new ScrollView(ScrollViewMode.Vertical) { focusable = false };
            list.style.flexGrow = 1f;
            list.style.marginTop = 8f;
            panel.Add(list);
            VisualElement body = null;
            string group = null;
            foreach (var p in DriveLabValues.Params)
            {
                if (p.group != group)
                {
                    group = p.group;
                    body = Group(list, group);
                }
                SliderRow(body, p);
            }
            note = Text(panel, "", 13, Good);
            note.style.whiteSpace = WhiteSpace.Normal;
            Text(panel, $"F1 panel · sağ tuş basılı: etrafa bak · Tab eski/yeni · PgUp/PgDn araba · 1-{spots.Length} yer · F5 kaydet · Backspace başa dön", 12, Dim).style.whiteSpace = WhiteSpace.Normal;

            var live = Box(root);
            live.pickingMode = PickingMode.Ignore;
            live.style.position = Position.Absolute;
            live.style.right = live.style.bottom = 16f;
            live.style.width = 620f;
            var track = new VisualElement();
            track.style.height = 14f;
            track.style.backgroundColor = new Color(1f, 1f, 1f, 0.12f);
            live.Add(track);
            revBar = new VisualElement();
            revBar.style.height = Length.Percent(100f);
            track.Add(revBar);
            gauges = Text(live, "", 18, Color.white);
            timing = Text(live, "", 15, Dim);
            var wheels = Row(live);
            string[] names = { "ön sol", "ön sağ", "arka sol", "arka sağ" };
            for (int i = 0; i < 4; i++)
            {
                var cell = Row(wheels);
                cell.style.flexGrow = 1f;
                var well = new VisualElement();
                well.style.width = 16f;
                well.style.height = 54f;
                well.style.marginRight = 8f;
                well.style.justifyContent = Justify.FlexEnd;
                well.style.backgroundColor = new Color(1f, 1f, 1f, 0.12f);
                cell.Add(well);
                var bar = new VisualElement();
                well.Add(bar);
                var column = new VisualElement();
                cell.Add(column);
                Text(column, names[i], 13, Dim);
                tyres[i] = (bar, Text(column, "", 13, Color.white));
            }
        }

        static VisualElement Group(VisualElement parent, string title)
        {
            var body = new VisualElement();
            var head = Text(parent, "▾ " + title, 17, Accent);
            head.style.marginTop = 10f;
            head.pickingMode = PickingMode.Position;
            head.RegisterCallback<PointerDownEvent>(_ =>
            {
                bool open = body.style.display == DisplayStyle.None;
                body.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                head.text = (open ? "▾ " : "▸ ") + title;
            });
            parent.Add(body);
            return body;
        }

        void SliderRow(VisualElement parent, DriveLabValues.Param p)
        {
            var row = Row(parent);
            if (p.hint.Length > 0) row.RegisterCallback<PointerEnterEvent>(_ => Note(p.label + ": " + p.hint));
            var label = Text(row, p.label, 14, Dim);
            label.style.width = 158f;
            var slider = new Slider(p.min, p.max) { focusable = false };
            slider.style.flexGrow = 1f;
            foreach (var child in slider.Query<VisualElement>().ToList()) child.focusable = false;
            row.Add(slider);
            var value = Text(row, "", 14, Color.white);
            value.style.width = 46f;
            value.style.unityTextAlign = TextAnchor.MiddleRight;
            var undo = Button(row, "↺", () => { values.Set(p, values.Stock(p)); Refresh(); });
            undo.style.paddingTop = undo.style.paddingBottom = 0f;
            void Show()
            {
                float now = values.UseEdits ? values.Value(p) : values.Stock(p);
                slider.SetValueWithoutNotify(now);
                value.text = now.ToString(p.field.FieldType == typeof(int) ? "0" : "0.00");
                bool edited = values.Edited(p);
                label.style.color = edited ? Accent : Dim;
                undo.style.visibility = edited ? Visibility.Visible : Visibility.Hidden;
            }
            slider.RegisterValueChangedCallback(change =>
            {
                bool was = values.UseEdits;
                values.Set(p, change.newValue);
                if (was) Show();
                else Refresh();
            });
            refresh.Add(Show);
        }

        static VisualElement Box(VisualElement parent)
        {
            var box = new VisualElement();
            box.style.backgroundColor = Ground;
            box.style.paddingLeft = box.style.paddingRight = 14f;
            box.style.paddingTop = box.style.paddingBottom = 10f;
            box.style.borderTopLeftRadius = box.style.borderTopRightRadius = 10f;
            box.style.borderBottomLeftRadius = box.style.borderBottomRightRadius = 10f;
            parent.Add(box);
            return box;
        }

        static VisualElement Row(VisualElement parent)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            parent.Add(row);
            return row;
        }

        static Label Text(VisualElement parent, string text, int size, Color color)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.style.fontSize = size;
            label.style.color = color;
            parent.Add(label);
            return label;
        }

        static Button Button(VisualElement parent, string text, Action pressed)
        {
            var button = new Button(pressed) { text = text, focusable = false };
            button.style.fontSize = 13;
            button.style.color = Color.white;
            button.style.backgroundColor = new Color(1f, 1f, 1f, 0.14f);
            button.style.borderTopWidth = button.style.borderBottomWidth = button.style.borderLeftWidth = button.style.borderRightWidth = 0f;
            button.style.borderTopLeftRadius = button.style.borderTopRightRadius = 5f;
            button.style.borderBottomLeftRadius = button.style.borderBottomRightRadius = 5f;
            button.style.marginLeft = button.style.marginTop = button.style.marginBottom = 1f;
            button.style.marginRight = 4f;
            button.style.paddingLeft = button.style.paddingRight = 8f;
            button.style.paddingTop = button.style.paddingBottom = 4f;
            parent.Add(button);
            return button;
        }
    }
}
