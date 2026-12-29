using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Dev;
using CarParty.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Every screen of the game's interface in one window, without play mode: built by the game's own code with made-up players
    /// (<see cref="UiGalleryStage"/>). Each screen's state and reference come from docs/UI_SCREENS.md; screens listed there that
    /// have no preview yet are in the list too, so nothing is forgotten.
    /// </summary>
    public sealed class UiGalleryWindow : EditorWindow
    {
        const string ListPath = "docs/UI_SCREENS.md", ShotFolder = "Recordings/UiGallery";
        const double SettleSeconds = 1.2, WorldSettleSeconds = 2.5, WorldFrame = 1.0 / 24.0;

        static readonly (string name, int width, int height)[] Sizes = { ("16:9", 1920, 1080), ("4:3", 1440, 1080), ("21:9", 2520, 1080) };
        static readonly (string name, string code)[] Languages = { ("Türkçe", "tr"), ("English", "en"), ("Uzatılmış deneme", "qps") };
        static readonly (string name, Color color)[] Grounds =
        {
            ("Asfalt", new Color(0.27f, 0.29f, 0.32f)), ("Gece", new Color(0.05f, 0.07f, 0.11f)), ("Gökyüzü", new Color(0.62f, 0.8f, 0.93f)), ("Kum", new Color(0.86f, 0.74f, 0.52f)),
        };

        sealed class Entry
        {
            public string Id, Group, Name, State = "", Files = "", Reference = "", Note = "";
            public GameUI.GalleryScreen Screen;
        }

        [SerializeField] string picked = "hud.race";
        [SerializeField] int variant, size, language, ground, players = 4;
        [SerializeField] bool longNames, host = true;

        readonly List<Entry> entries = new();
        readonly Queue<(string id, int variant)> toSave = new();
        UiGalleryStage stage;
        double shownAt, tickedAt;
        bool saving;
        int savedCount;
        string pickedBeforeSave;
        int variantBeforeSave;

        ScrollView list;
        VisualElement picture;
        Label info, message;
        DropdownField variantField;

        [MenuItem("Car Party/UI Gallery")]
        static void Open() => GetWindow<UiGalleryWindow>("UI Galerisi").minSize = new Vector2(900f, 520f);

        void OnEnable()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayMode;
            AssemblyReloadEvents.beforeAssemblyReload += CloseStage;
            EditorSceneManager.sceneOpened += OnScene;
            EditorSceneManager.sceneClosing += OnSceneClosing;
        }

        void OnDisable()
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            AssemblyReloadEvents.beforeAssemblyReload -= CloseStage;
            EditorSceneManager.sceneOpened -= OnScene;
            EditorSceneManager.sceneClosing -= OnSceneClosing;
            CloseStage();
            UiGalleryStage.ForgetFonts();
        }

        // the game must find none of the made-up objects
        void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode) CloseStage();
            else if (change == PlayModeStateChange.EnteredEditMode) Build();
        }

        void OnScene(UnityEngine.SceneManagement.Scene scene, OpenSceneMode mode) => Build();
        void OnSceneClosing(UnityEngine.SceneManagement.Scene scene, bool removing) => CloseStage();

        void CloseStage()
        {
            stage?.Dispose();
            stage = null;
            if (picture != null) picture.style.backgroundImage = StyleKeyword.None;
        }

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            var bar = new Toolbar();
            bar.Add(Choice(Sizes.Select(s => s.name), size, i => size = i));
            bar.Add(Choice(Languages.Select(l => l.name), language, i => language = i));
            bar.Add(Choice(new[] { "4 oyuncu", "8 oyuncu" }, players == 8 ? 1 : 0, i => players = i == 1 ? 8 : 4));
            bar.Add(Choice(Grounds.Select(g => "Zemin: " + g.name), ground, i => ground = i));
            bar.Add(Switch("Uzun isimler", longNames, on => longNames = on));
            bar.Add(Switch("Ev sahibi", host, on => host = on));
            bar.Add(new ToolbarSpacer { flex = true });
            bar.Add(new ToolbarButton(() => stage?.Back()) { text = "Geri (Esc)", tooltip = "Garajda bir adım geri" });
            bar.Add(new ToolbarButton(Build) { text = "Yenile" });
            bar.Add(new ToolbarButton(() => SaveAll(picked)) { text = "Bu ekranı kaydet" });
            bar.Add(new ToolbarButton(() => SaveAll(null)) { text = "Hepsini kaydet" });
            root.Add(bar);

            var split = new TwoPaneSplitView(0, 260f, TwoPaneSplitViewOrientation.Horizontal);
            split.style.flexGrow = 1f;
            list = new ScrollView();
            split.Add(list);
            var right = new VisualElement();
            var head = new VisualElement { style = { flexDirection = FlexDirection.Row, paddingLeft = 8f, paddingTop = 4f, paddingBottom = 4f } };
            variantField = new DropdownField { style = { minWidth = 180f } };
            variantField.RegisterValueChangedCallback(_ =>
            {
                if (variantField.index < 0 || variantField.index == variant) return;
                variant = variantField.index;
                Build();
            });
            info = new Label { style = { flexGrow = 1f, flexShrink = 1f, whiteSpace = WhiteSpace.Normal, marginLeft = 8f } };
            head.Add(variantField);
            head.Add(info);
            right.Add(head);
            picture = new VisualElement { style = { flexGrow = 1f, marginLeft = 8f, marginRight = 8f, marginBottom = 4f } };
            picture.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            picture.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            picture.RegisterCallback<WheelEvent>(OnWheel);
            picture.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (stage == null || saving) return;
                if ((e.pressedButtons & 2) != 0) stage.Turn(e.deltaPosition);
                else stage.Hover(OnPicture(e.localPosition));
            });
            picture.RegisterCallback<PointerDownEvent>(e =>
            {
                picture.Focus();
                if (stage == null || saving || e.button != 0) return;
                message.text = stage.Press(OnPicture(e.localPosition)) ?? Help;
            });
            picture.focusable = true;
            picture.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode != KeyCode.Escape || stage == null || saving) return;
                stage.Back();
                e.StopPropagation();
            });
            right.Add(picture);
            message = new Label { style = { paddingLeft = 8f, paddingBottom = 4f, whiteSpace = WhiteSpace.Normal } };
            right.Add(message);
            split.Add(right);
            root.Add(split);
            Build();
        }

        ToolbarMenu Choice(IEnumerable<string> names, int now, Action<int> set)
        {
            var all = names.ToArray();
            int at = Mathf.Clamp(now, 0, all.Length - 1);
            var menu = new ToolbarMenu { text = all[at] };
            for (int i = 0; i < all.Length; i++)
            {
                int index = i;
                menu.menu.AppendAction(all[i], _ =>
                {
                    at = index;
                    menu.text = all[index];
                    set(index);
                    Build();
                }, _ => at == index ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            }
            return menu;
        }

        ToolbarToggle Switch(string text, bool now, Action<bool> set)
        {
            var toggle = new ToolbarToggle { text = text, value = now };
            toggle.RegisterValueChangedCallback(e =>
            {
                set(e.newValue);
                Build();
            });
            return toggle;
        }

        void Build()
        {
            if (list == null) return;
            CloseStage();
            ReadList();
            FillList();
            var entry = entries.FirstOrDefault(e => e.Id == picked) ?? entries.First();
            picked = entry.Id;
            var screen = entry.Screen;
            variant = screen == null ? 0 : Mathf.Clamp(variant, 0, screen.Variants.Length - 1);
            variantField.choices = screen?.Variants.ToList() ?? new List<string>();
            variantField.SetValueWithoutNotify(screen?.Variants[variant] ?? string.Empty);
            variantField.style.display = screen is { Variants: { Length: > 1 } } ? DisplayStyle.Flex : DisplayStyle.None;
            info.text = string.Join("   ·   ", new[] { entry.Id, entry.State, entry.Files, entry.Reference, entry.Note }.Where(t => !string.IsNullOrEmpty(t)));
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                message.text = "Oyun çalışırken galeri kapalıdır.";
                return;
            }
            if (screen == null)
            {
                message.text = "Bu ekranın galeride önizlemesi henüz yok.";
                return;
            }
            try
            {
                var (_, width, height) = Sizes[size];
                stage = new UiGalleryStage(new UiGalleryStage.Options
                {
                    Width = width, Height = height, Players = players, Language = Languages[language].code, LongNames = longNames, Host = host,
                    Background = Grounds[ground].color,
                });
                stage.Show(picked, variant);
                picture.style.backgroundImage = Background.FromRenderTexture(stage.Texture);
                shownAt = EditorApplication.timeSinceStartup;
                message.text = Help;
            }
            catch (Exception e)
            {
                CloseStage();
                message.text = "Bu ekran çizilemedi: " + (e.InnerException ?? e).Message;
                Debug.LogException(e);
            }
        }

        void Tick()
        {
            if (stage == null)
            {
                // a screen that fails is skipped, not the whole run
                if (saving) SaveNext();
                return;
            }
            double now = EditorApplication.timeSinceStartup;
            if (stage.HasWorld && now - tickedAt < WorldFrame) return;
            try
            {
                stage.Tick((float)(now - tickedAt));
                tickedAt = now;
            }
            catch (Exception e)
            {
                CloseStage();
                message.text = "Bu ekran çizilirken durdu: " + e.Message;
                Debug.LogException(e);
                return;
            }
            picture.MarkDirtyRepaint();
            if (saving && EditorApplication.timeSinceStartup - shownAt > (stage.HasWorld ? WorldSettleSeconds : SettleSeconds) && !ShaderUtil.anythingCompiling)
            {
                SavePicture();
                SaveNext();
            }
        }

        void OnWheel(WheelEvent e)
        {
            if (stage == null) return;
            stage.Scroll(OnPicture(e.localMousePosition), e.delta.y * 30f);
            e.StopPropagation();
        }

        string Help => stage is { HasWorld: true } ? "Tıkla: gez ve arabayı değiştir (gerçek kaydın değişmez). Sağ tuşla sürükle: modifiyede arabayı döndür. Geri: bir adım geri."
            : "Tekerlek: üstüne gelinen listeyi kaydırır.";

        // a point of the element to the picture's own pixels
        Vector2 OnPicture(Vector2 local)
        {
            var box = picture.contentRect;
            float scale = Mathf.Min(box.width / stage.Texture.width, box.height / stage.Texture.height);
            var corner = new Vector2((box.width - stage.Texture.width * scale) * 0.5f, (box.height - stage.Texture.height * scale) * 0.5f);
            return (local - corner) / scale;
        }

        // ---- the list ----

        void ReadList()
        {
            entries.Clear();
            foreach (var screen in GameUI.GalleryScreens) entries.Add(new Entry { Id = screen.Id, Group = screen.Group, Name = screen.Name, Screen = screen });
            if (!File.Exists(ListPath)) return;
            string group = "";
            foreach (string line in File.ReadLines(ListPath))
            {
                if (line.StartsWith("## ")) group = line.Substring(3).Trim();
                // | `id` | name | state | files | reference | note |
                if (!line.StartsWith("| `")) continue;
                var cells = line.Trim().Trim('|').Split('|').Select(c => c.Trim().Replace("`", string.Empty)).ToArray();
                if (cells.Length < 6) continue;
                var entry = entries.FirstOrDefault(e => e.Id == cells[0]);
                if (entry == null) entries.Add(entry = new Entry { Id = cells[0], Group = group, Name = cells[1] });
                (entry.State, entry.Files, entry.Reference, entry.Note) = (cells[2], cells[3], cells[4], cells[5]);
            }
        }

        static Color StateColour(string state) => state switch
        {
            "onaylandı" => new Color(0.2f, 0.75f, 0.4f),
            "yapıldı" => new Color(0.25f, 0.55f, 1f),
            "tasarlandı" => new Color(0.97f, 0.73f, 0.15f),
            _ => new Color(0.5f, 0.5f, 0.5f),
        };

        void FillList()
        {
            list.Clear();
            int done = entries.Count(e => e.State == "onaylandı");
            list.Add(new Label($"Onaylanan: {done}/{entries.Count}") { style = { paddingLeft = 8f, paddingTop = 6f } });
            foreach (var group in entries.GroupBy(e => e.Group))
            {
                list.Add(new Label(group.Key) { style = { unityFontStyleAndWeight = FontStyle.Bold, paddingLeft = 8f, paddingTop = 10f, paddingBottom = 2f } });
                foreach (var entry in group)
                {
                    var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, paddingLeft = 14f, paddingTop = 3f, paddingBottom = 3f } };
                    var dot = new VisualElement { style = { width = 8f, height = 8f, marginRight = 8f, backgroundColor = StateColour(entry.State) } };
                    dot.tooltip = string.IsNullOrEmpty(entry.State) ? "listede yok" : entry.State;
                    row.Add(dot);
                    row.Add(new Label(entry.Name) { style = { opacity = entry.Screen == null ? 0.5f : 1f } });
                    if (entry.Id == picked) row.style.backgroundColor = new Color(0.24f, 0.49f, 0.9f, 0.35f);
                    string id = entry.Id;
                    row.RegisterCallback<ClickEvent>(_ =>
                    {
                        if (saving) return;
                        picked = id;
                        variant = 0;
                        Build();
                    });
                    list.Add(row);
                }
            }
        }

        // ---- pictures ----

        /// <summary>Saves a screen in all its states (null: every screen, "menu.": that group) under Recordings/UiGallery, one after another.</summary>
        public void SaveAll(string only)
        {
            if (saving) return;
            toSave.Clear();
            foreach (var screen in GameUI.GalleryScreens)
                if (only == null || screen.Id == only || only.EndsWith(".") && screen.Id.StartsWith(only))
                    for (int i = 0; i < screen.Variants.Length; i++) toSave.Enqueue((screen.Id, i));
            if (toSave.Count == 0) return;
            saving = true;
            savedCount = 0;
            pickedBeforeSave = picked;
            variantBeforeSave = variant;
            SaveNext();
        }

        void SaveNext()
        {
            if (toSave.Count > 0)
            {
                (picked, variant) = toSave.Dequeue();
                Build();
                return;
            }
            saving = false;
            picked = pickedBeforeSave;
            variant = variantBeforeSave;
            Build();
            message.text = $"{savedCount} kare kaydedildi: {ShotFolder}";
            Debug.Log($"[UI Gallery] {savedCount} pictures in {Path.GetFullPath(ShotFolder)}");
        }

        void SavePicture()
        {
            string folder = Path.Combine(ShotFolder, $"{Sizes[size].name.Replace(':', 'x')}-{Languages[language].code}-{players}{(longNames ? "-uzun" : "")}");
            Directory.CreateDirectory(folder);
            var before = RenderTexture.active;
            RenderTexture.active = stage.Texture;
            var image = new Texture2D(stage.Texture.width, stage.Texture.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0f, 0f, image.width, image.height), 0, 0);
            RenderTexture.active = before;
            File.WriteAllBytes(Path.Combine(folder, $"{picked}{(variant > 0 ? "-" + (variant + 1) : "")}.png"), image.EncodeToPNG());
            DestroyImmediate(image);
            savedCount++;
        }
    }
}
