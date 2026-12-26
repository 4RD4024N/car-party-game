using System.Collections.Generic;
using CarParty.Localization;
using CarParty.Modes;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>The dyno hall's big screen: a console drawn with the HUD's UI into a texture, showing this machine's own run.</summary>
    public sealed class DynoScreen : MonoBehaviour
    {
        const int Tiles = 4;
        // px of the texture, from the next key's place to the active one's
        const float SlideStep = 190f;
        static readonly Color ScreenBlack = new(0.03f, 0.045f, 0.08f, 1f);

        RenderTexture texture;
        PanelSettings settings;
        Material material;
        VisualElement console, strip, bar, barFill, barZone, heatBox;
        readonly VisualElement[] tiles = new VisualElement[Tiles];
        readonly Label[] letters = new Label[Tiles];
        readonly Label[] notes = new Label[Tiles];
        readonly List<VisualElement> heats = new();
        Label status, big, gear, streak, power;
        DynoCurve curve;

        /// <summary>Null when the game's UI is not there to borrow its look from (a test without it).</summary>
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
            // about 1536 px across at the usual shape, never too short for the strip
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

            // lit by itself, opaque, a touch past full so the bloom finds its brights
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
            // where the shift is perfect: the bar runs down from the right, so the band sits at 1 - the climb's green
            barZone = Make(new VisualElement(), "dyno-bar-zone");
            barZone.style.position = Position.Absolute;
            barZone.style.top = 0;
            barZone.style.bottom = 0;
            barZone.style.left = Length.Percent((1f - DynoMode.ShiftGreenTo) * 100f);
            barZone.style.width = Length.Percent((DynoMode.ShiftGreenTo - DynoMode.ShiftGreenFrom) * 100f);
            barZone.style.backgroundColor = new Color(0.35f, 1f, 0.45f, 0.35f);
            barZone.style.borderLeftWidth = barZone.style.borderRightWidth = 4f;
            barZone.style.borderLeftColor = barZone.style.borderRightColor = new Color(0.45f, 1f, 0.55f, 1f);
            bar.Add(barZone);
            power = NewLabel("dyno-power");
            bottom.Add(bar);
            bottom.Add(power);
            console.Add(bottom);
        }

        public void Refresh(in DynoMode.DynoConsole v)
        {
            if (console == null) return;
            var phase = v.Phase;
            console.EnableInClassList("dyno-console--ready", phase == DynoMode.DynoPhase.Ready);
            console.EnableInClassList("dyno-console--blown", phase == DynoMode.DynoPhase.Blown || LastTry(v) && Mathf.Repeat(Time.time * 1.6f, 1f) < 0.35f);
            console.EnableInClassList("dyno-console--done", phase == DynoMode.DynoPhase.Done);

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
                case DynoMode.DynoPhase.Blown: bigWord = "hud.dyno.blown"; word = "hud.dyno.out"; break;
                case DynoMode.DynoPhase.Done: bigWord = "hud.dyno.done"; break;
                default:
                    if (v.SinceShift < 0.7f)
                    {
                        // how the shift was timed
                        word = v.LastShift switch
                        {
                            DynoMode.ShiftGrade.Perfect => "hud.dyno.shift.perfect",
                            DynoMode.ShiftGrade.Early => "hud.dyno.shift.early",
                            DynoMode.ShiftGrade.Late => "hud.dyno.shift.late",
                            _ => "hud.dyno.shift",
                        };
                        green = v.LastShift == DynoMode.ShiftGrade.Perfect;
                    }
                    else if (shifting && (InGreen(v.ShiftAt) || Mathf.Repeat(Time.time * 4f, 1f) < 0.6f)) word = "hud.dyno.shift";
                    // nothing else to say: one more miss and the engine goes
                    else if (LastTry(v)) word = "hud.dyno.last";
                    break;
            }
            Set(status, word != null ? Loc.T(word) : string.Empty);
            status.EnableInClassList("dyno-status--good", green || shifting && InGreen(v.ShiftAt));
            Show(barZone, shifting);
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
                float eased = 1f - Mathf.Pow(1f - v.Slide, 3f);
                strip.style.translate = new Translate((1f - eased) * SlideStep, 0f);
                float shake = bad ? Mathf.Sin(Time.time * 70f) * 10f * (1f - v.SinceBad / 0.3f) : 0f;
                tiles[0].style.translate = new Translate(shake, 0f);
            }

            float left = phase switch
            {
                DynoMode.DynoPhase.Ready => 1f,
                DynoMode.DynoPhase.Done or DynoMode.DynoPhase.Blown => 0f,
                _ => v.Left,
            };
            barFill.style.width = Length.Percent(Mathf.Clamp01(left) * 100f);
            barFill.EnableInClassList("dyno-bar-fill--shift", shifting);
            barFill.EnableInClassList("dyno-bar-fill--low", running && !shifting && left < 0.3f);

            curve.Set(v.Trace, v.Peak);
        }

        static bool LastTry(in DynoMode.DynoConsole v) => v.Phase == DynoMode.DynoPhase.Running && v.HeatLeft == 1;

        static bool InGreen(float at) => at >= DynoMode.ShiftGreenFrom && at <= DynoMode.ShiftGreenTo;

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

    public sealed class DynoCurve : VisualElement
    {
        static readonly Color Line = new(1f, 1f, 1f, 0.45f);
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
