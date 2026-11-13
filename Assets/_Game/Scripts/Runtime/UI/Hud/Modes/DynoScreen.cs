using System.Collections.Generic;
using CarParty.Localization;
using CarParty.Modes;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// The dyno hall's big screen (task M-09; UI_HUD_PLAN 7, row 9): a console drawn with the HUD's own UI into a
    /// texture and laid on the hall's one screen, where the camera already looks. Each machine draws its own player's
    /// run there (<see cref="DynoMode.HudConsole(out DynoMode.DynoConsole)"/>, read on this machine, never sent):
    /// <list type="bullet">
    /// <item>the key strip - the key to press big, the next three smaller, sliding along a key at a time; green on a
    /// right key, red and shaking on a wrong one; the shift (SPACE) wide and yellow;</item>
    /// <item>the key's time as a bar under it (yellow for the shift, red when nearly out); overheated, the console goes
    /// red and the bar is the cooling;</item>
    /// <item>the three heat tries (top left), the gear and streak (top right), the power now and the best (bottom right);</item>
    /// <item>the run's power curve faintly behind the keys, the best as a dashed line.</item>
    /// </list>
    /// The bays' power columns round it stay as they are (everyone's).
    /// </summary>
    public sealed class DynoScreen : MonoBehaviour
    {
        const int Tiles = 4;
        // One key's slide (px of the texture): from the next key's place to the active one's.
        const float SlideStep = 190f;
        static readonly Color ScreenBlack = new(0.03f, 0.045f, 0.08f, 1f);

        RenderTexture texture;
        PanelSettings settings;
        Material material;
        VisualElement console, strip, bar, barFill, heatBox;
        readonly VisualElement[] tiles = new VisualElement[Tiles];
        readonly Label[] letters = new Label[Tiles];
        readonly Label[] notes = new Label[Tiles];
        readonly List<VisualElement> heats = new();
        Label status, big, gear, streak, power;
        DynoCurve curve;

        /// <summary>
        /// A console on the screen at this pose (in <paramref name="parent"/>'s space), <paramref name="size"/> metres
        /// across and high; null when the game's UI is not there to borrow its look from (a test without it).
        /// </summary>
        public static DynoScreen Create(Transform parent, Vector3 localPosition, Quaternion localRotation, Vector2 size)
        {
            var source = GameUI.SharedPanel;
            if (!source || !parent) return null;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "DynoConsole";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = localPosition;
            quad.transform.localRotation = localRotation;
            Vector3 lossy = parent.lossyScale;
            quad.transform.localScale = new Vector3(size.x / Mathf.Max(0.001f, lossy.x), size.y / Mathf.Max(0.001f, lossy.y), 1f);
            var screen = quad.AddComponent<DynoScreen>();
            screen.Build(source, size);
            return screen;
        }

        void Build(PanelSettings source, Vector2 size)
        {
            // About 1536 px across at the usual shape; never so short the strip does not fit, nor so wide it costs.
            float aspect = size.x / Mathf.Max(0.1f, size.y);
            int height = Mathf.Clamp(Mathf.RoundToInt(1536f / aspect), 440, 768);
            int width = Mathf.Clamp(Mathf.RoundToInt(height * aspect), 1100, 2048);
            texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "DynoConsole" };
            texture.Create();

            settings = Instantiate(source);
            settings.name = "DynoConsolePanel";
            settings.targetTexture = texture;
            settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            settings.scale = 1f;
            settings.clearColor = true;
            settings.colorClearValue = ScreenBlack;
            settings.sortingOrder = source.sortingOrder - 10f;
            // Nothing on it to point at: no click lands on it.
            settings.SetScreenToPanelSpaceFunction(_ => new Vector2(float.NaN, float.NaN));

            var holder = new GameObject("DynoConsoleUI");
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
            var document = holder.AddComponent<UIDocument>();
            document.panelSettings = settings;
            holder.SetActive(true);
            var root = document.rootVisualElement;
            if (GameUI.SharedStyle) root.styleSheets.Add(GameUI.SharedStyle);
            root.AddToClassList("cp-root");
            BuildConsole(root);
            foreach (var e in root.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore;

            // Lit by itself (a screen), opaque, a touch past full so the bloom finds its brights.
            material = ArenaKit.Fade(Color.white);
            material.SetFloat("_Surface", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlend", (float)BlendMode.Zero);
            material.SetFloat("_ZWrite", 1f);
            material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Geometry;
            material.SetTexture("_BaseMap", texture);
            material.mainTexture = texture;
            ArenaKit.SetGlow(material, Color.white, 1.15f);
            var view = GetComponent<MeshRenderer>();
            view.sharedMaterial = material;
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.receiveShadows = false;
        }

        void BuildConsole(VisualElement root)
        {
            console = Make(new VisualElement(), "dyno-console");
            root.Add(console);
            curve = new DynoCurve();
            console.Add(curve);

            var top = Make(new VisualElement(), "dyno-top");
            heatBox = Make(new VisualElement(), "dyno-heat");
            status = NewLabel("dyno-status");
            var meta = Make(new VisualElement(), "dyno-meta");
            gear = NewLabel("dyno-gear");
            streak = NewLabel("dyno-streak");
            meta.Add(gear);
            meta.Add(streak);
            top.Add(heatBox);
            top.Add(status);
            top.Add(meta);
            console.Add(top);

            var keys = Make(new VisualElement(), "dyno-keys");
            strip = Make(new VisualElement(), "dyno-strip");
            for (int i = 0; i < Tiles; i++)
            {
                tiles[i] = Make(new VisualElement(), "dyno-key");
                letters[i] = NewLabel("dyno-key-letter");
                notes[i] = NewLabel("dyno-key-note");
                tiles[i].Add(letters[i]);
                tiles[i].Add(notes[i]);
                strip.Add(tiles[i]);
            }
            tiles[0].AddToClassList("dyno-key--active");
            big = NewLabel("dyno-big");
            keys.Add(strip);
            keys.Add(big);
            console.Add(keys);

            var bottom = Make(new VisualElement(), "dyno-bottom");
            bar = Make(new VisualElement(), "dyno-bar");
            barFill = Make(new VisualElement(), "dyno-bar-fill");
            bar.Add(barFill);
            power = NewLabel("dyno-power");
            bottom.Add(bar);
            bottom.Add(power);
            console.Add(bottom);
        }

        /// <summary>Every frame, from this machine's run.</summary>
        public void Refresh(in DynoMode.DynoConsole v)
        {
            if (console == null) return;
            var phase = v.Phase;
            console.EnableInClassList("dyno-console--ready", phase == DynoMode.DynoPhase.Ready);
            console.EnableInClassList("dyno-console--cooling", phase == DynoMode.DynoPhase.Cooling);
            console.EnableInClassList("dyno-console--done", phase == DynoMode.DynoPhase.Done);

            // The heat tries: lit while left, grey once spent.
            while (heats.Count < v.Heat)
            {
                var icon = Make(new VisualElement(), "dyno-heat-icon", "hud-icon--heat");
                icon.pickingMode = PickingMode.Ignore;
                heats.Add(icon);
                heatBox.Add(icon);
            }
            for (int i = 0; i < heats.Count; i++)
            {
                Show(heats[i], i < v.Heat);
                heats[i].EnableInClassList("dyno-heat-icon--spent", i >= v.HeatLeft);
            }

            Set(gear, Loc.T(v.Gear >= v.MaxGear ? "hud.dyno.gear.max" : "hud.dyno.gear", ("a", v.Gear)));
            Set(streak, Loc.T("hud.dyno.streak", ("a", v.Streak)));
            streak.EnableInClassList("dyno-streak--hot", v.Streak >= v.StreakTop);
            Set(power, Loc.T("hud.dyno.now", ("a", v.Power)) + "   ·   " + Loc.T("hud.dyno.peak", ("a", v.Peak)));

            bool running = phase == DynoMode.DynoPhase.Running && v.Keys != null && v.Keys.Count > 0;
            bool shifting = running && v.Keys[0] == DynoMode.ShiftKeyIndex;
            Show(strip, running);
            Show(big, !running);

            string word = null, bigWord = null;
            bool green = false;
            switch (phase)
            {
                case DynoMode.DynoPhase.Ready: bigWord = "hud.dyno.ready"; break;
                case DynoMode.DynoPhase.Cooling: bigWord = "hud.dyno.overheat"; word = "hud.dyno.cooling"; break;
                case DynoMode.DynoPhase.Done: bigWord = "hud.dyno.done"; break;
                default:
                    if (v.SinceShift < 0.6f) { word = "hud.dyno.shift"; green = true; }
                    else if (shifting && Mathf.Repeat(Time.time * 4f, 1f) < 0.6f) word = "hud.dyno.shift";
                    break;
            }
            Set(status, word != null ? Loc.T(word) : string.Empty);
            status.EnableInClassList("dyno-status--good", green);
            Set(big, bigWord != null ? Loc.T(bigWord) : string.Empty);

            if (running)
            {
                for (int i = 0; i < Tiles; i++)
                {
                    bool has = i < v.Keys.Count;
                    Show(tiles[i], has);
                    if (!has) continue;
                    int key = v.Keys[i];
                    bool shift = key == DynoMode.ShiftKeyIndex;
                    Set(letters[i], DynoMode.KeyLabel(key));
                    Set(notes[i], shift ? Loc.T("hud.dyno.key.shift") : string.Empty);
                    Show(notes[i], shift);
                    tiles[i].EnableInClassList("dyno-key--shift", shift);
                }
                tiles[0].EnableInClassList("dyno-key--good", v.SinceGood < 0.15f);
                bool bad = v.SinceBad < 0.3f;
                tiles[0].EnableInClassList("dyno-key--bad", bad);
                // The strip slides one key along as the keys come (quicker as they quicken), easing in.
                float eased = 1f - Mathf.Pow(1f - v.Slide, 3f);
                strip.style.translate = new Translate((1f - eased) * SlideStep, 0f);
                float shake = bad ? Mathf.Sin(Time.time * 70f) * 10f * (1f - v.SinceBad / 0.3f) : 0f;
                tiles[0].style.translate = new Translate(shake, 0f);
            }

            float left = phase switch
            {
                DynoMode.DynoPhase.Ready => 1f,
                DynoMode.DynoPhase.Done => 0f,
                _ => v.Left,
            };
            barFill.style.width = Length.Percent(Mathf.Clamp01(left) * 100f);
            barFill.EnableInClassList("dyno-bar-fill--cool", phase == DynoMode.DynoPhase.Cooling);
            barFill.EnableInClassList("dyno-bar-fill--shift", shifting);
            barFill.EnableInClassList("dyno-bar-fill--low", running && !shifting && left < 0.3f);

            curve.Set(v.Trace, v.Peak);
        }

        void OnDestroy()
        {
            if (settings) Destroy(settings);
            if (material) Destroy(material);
            if (texture)
            {
                texture.Release();
                Destroy(texture);
            }
        }
    }

    /// <summary>The run's power over the round, faint behind the keys; the best so far a dashed line across.</summary>
    public sealed class DynoCurve : VisualElement
    {
        static readonly Color Line = new(0.32f, 0.68f, 1f, 0.5f);
        static readonly Color Best = new(1f, 0.82f, 0.25f, 0.45f);
        IReadOnlyList<Vector2> trace;
        int shownCount = -1, shownPeak = -1;

        public DynoCurve()
        {
            AddToClassList("dyno-curve");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public void Set(IReadOnlyList<Vector2> points, int peak)
        {
            trace = points;
            int count = points?.Count ?? 0;
            if (count == shownCount && peak == shownPeak) return;
            shownCount = count;
            shownPeak = peak;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            var rect = contentRect;
            if (rect.width < 10f || rect.height < 10f) return;
            float top = Mathf.Max(300f, shownPeak * 1.15f);
            float Y(float hp) => rect.yMax - Mathf.Clamp01(hp / top) * rect.height;
            var painter = context.painter2D;
            if (shownPeak > 0)
            {
                float y = Y(shownPeak);
                painter.lineWidth = 3f;
                painter.strokeColor = Best;
                painter.BeginPath();
                for (float x = rect.xMin; x < rect.xMax; x += 30f)
                {
                    painter.MoveTo(new Vector2(x, y));
                    painter.LineTo(new Vector2(Mathf.Min(rect.xMax, x + 18f), y));
                }
                painter.Stroke();
            }
            if (trace == null || trace.Count < 2) return;
            painter.lineWidth = 5f;
            painter.strokeColor = Line;
            painter.lineJoin = LineJoin.Round;
            painter.BeginPath();
            for (int i = 0; i < trace.Count; i++)
            {
                var p = new Vector2(rect.xMin + trace[i].x * rect.width, Y(trace[i].y));
                if (i == 0) painter.MoveTo(p);
                else painter.LineTo(p);
            }
            painter.Stroke();
        }
    }
}
