using System.Collections.Generic;
using CarParty.Localization;
using CarParty.Modes;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI.Loading
{
    /// <summary>
    /// The match loading screen: the map's own picture behind (<see cref="MapPicture"/>; the mode's drawn scene where a map has none),
    /// which mode and map it is, the round in three short lines, and at the right how far every player has loaded and who is ready.
    /// </summary>
    public sealed class MatchLoading : VisualElement
    {
        const float FadeIn = 0.35f, DriftSeconds = 24f, Drift = 0.06f;

        readonly VisualElement picture, badge;
        readonly LoadingStage drawn;
        readonly Label mode, map;
        readonly Line goal, how, watch;
        readonly GlyphText keys, modeKeys;
        readonly LoadingRoster roster;
        readonly GlyphText ready;
        readonly Label wait;
        string mapKey, readyKey;
        GameMode shownMode;
        float cameAt = -1f;

        /// <summary>The button under the list was clicked (the key does the same).</summary>
        public event System.Action ReadyClicked;

        public MatchLoading()
        {
            AddToClassList("load");
            picture = Part(this, "load-picture");
            picture.usageHints = UsageHints.DynamicTransform;
            drawn = new LoadingStage();
            Add(drawn);
            Part(this, "load-shade load-shade--left").style.backgroundImage = Ramp(0);
            Part(this, "load-shade load-shade--right").style.backgroundImage = Ramp(1);
            Part(this, "load-shade load-shade--foot").style.backgroundImage = Ramp(2);

            var head = Part(this, "load-head");
            badge = Part(head, "load-badge");
            var names = Part(head, "load-names");
            mode = Words(names, "load-mode");
            map = Words(names, "load-map");

            var brief = Part(this, "load-brief");
            goal = new Line(brief, "ui.load.goal", "load-line--goal");
            how = new Line(brief, "ui.load.how", null);
            watch = new Line(brief, "ui.load.watch", null);
            var row = Part(brief, "load-keys");
            row.Add(keys = GlyphText.FromKey("ui.load.keys"));
            row.Add(modeKeys = new GlyphText());

            var side = Part(this, "load-side");
            side.Add(roster = new LoadingRoster());
            ready = new GlyphText { pickingMode = PickingMode.Position };
            ready.AddToClassList("load-ready");
            ready.RegisterCallback<ClickEvent>(_ => ReadyClicked?.Invoke());
            side.Add(ready);
            wait = Words(side, "load-wait");
        }

        /// <summary>Per frame while a match loads.</summary>
        /// <param name="mapNameKey">The map's name key, which is also its picture's.</param>
        /// <param name="left">Seconds until it starts without the rest; negative while someone is still loading.</param>
        public void Refresh(GameMode now, string mapNameKey, int token, IReadOnlyList<LoadingStage.Player> players, bool meReady, float left)
        {
            if (now != shownMode || mapKey != mapNameKey)
            {
                shownMode = now;
                mapKey = mapNameKey;
                cameAt = -1f;
                Describe(now);
            }
            ShowPicture(now, token, players);
            roster.Refresh(token, players);

            int waiting = 0;
            foreach (var p in players) if (!p.ready || p.progress < 1f) waiting++;
            string key = meReady ? "ui.load.ready.done" : "ui.load.ready.press";
            if (readyKey != key)
            {
                readyKey = key;
                ready.Key = key;
                ready.EnableInClassList("load-ready--done", meReady);
            }
            // a slow pulse while it waits for this player
            ready.style.scale = new Scale(Vector2.one * (meReady ? 1f : 1f + 0.02f * Mathf.Sin(UiClock.Now * 4f)));

            string text = waiting == 0 ? Loc.T("ui.load.wait.none")
                : left >= 0f ? Loc.T("ui.load.wait.left", ("n", waiting), ("s", Mathf.CeilToInt(left))) : Loc.T("ui.load.wait", ("n", waiting));
            if (wait.text != text) wait.text = text;
        }

        /// <summary>The screen is gone: the picture leaves memory.</summary>
        public void Leave()
        {
            if (mapKey == null) return;
            (mapKey, shownMode, cameAt) = (null, null, -1f);
            picture.style.backgroundImage = new StyleBackground(StyleKeyword.None);
            MapPicture.Release();
        }

        void Describe(GameMode now)
        {
            var (icon, accent) = now ? ModeCard.LookOf(now) : (null, new Color(1f, 0.78f, 0.17f));
            badge.style.backgroundImage = icon ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.None);
            mode.text = now ? now.DisplayName : string.Empty;
            bool named = !string.IsNullOrEmpty(mapKey) && Loc.Has(mapKey);
            map.text = named ? Loc.T(mapKey) : string.Empty;
            map.style.display = named ? DisplayStyle.Flex : DisplayStyle.None;
            map.style.color = Color.Lerp(accent, Color.white, 0.5f);

            var brief = ModeIntro.BriefOf(now);
            goal.Say(brief.goal);
            how.Say(brief.how);
            watch.Say(brief.watch);
            modeKeys.Key = ModeIntro.KeysKey(now);
            modeKeys.style.display = modeKeys.IsEmpty || Told(ModeIntro.KeysKey(now), brief.how + brief.watch) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // the lines already name every key of the row: once is enough
        static bool Told(string keysKey, string lines)
        {
            var words = Loc.ActionText;
            Loc.ActionText = null;
            string row = Loc.T(keysKey);
            Loc.ActionText = words;
            var found = System.Text.RegularExpressions.Regex.Matches(row, @"\{\w+\}");
            foreach (System.Text.RegularExpressions.Match key in found)
                if (!lines.Contains(key.Value)) return false;
            return found.Count > 0;
        }

        void ShowPicture(GameMode now, int token, IReadOnlyList<LoadingStage.Player> players)
        {
            var image = MapPicture.For(mapKey);
            bool none = !image && MapPicture.Missing;
            drawn.style.display = none ? DisplayStyle.Flex : DisplayStyle.None;
            if (none) drawn.Refresh(now ? now.GetType().Name : string.Empty, now ? ModeCard.LookOf(now).color : Color.white, token, players);
            if (!image)
            {
                picture.style.opacity = 0f;
                return;
            }
            if (cameAt < 0f)
            {
                cameAt = UiClock.Now;
                picture.style.backgroundImage = new StyleBackground(image);
            }
            float age = UiClock.Now - cameAt;
            picture.style.opacity = Mathf.Clamp01(age / FadeIn);
            float along = Mathf.Clamp01(age / DriftSeconds);
            picture.style.scale = new Scale(Vector2.one * (1f + Drift * along));
        }

        /// <summary>One of the three lines: a small heading and a sentence with key pictures.</summary>
        readonly struct Line
        {
            readonly VisualElement row;
            readonly GlyphText text;

            public Line(VisualElement parent, string heading, string extra)
            {
                row = Part(parent, "load-line");
                if (extra != null) row.AddToClassList(extra);
                Loc.Bind(Words(row, "load-line-head"), heading);
                text = new GlyphText();
                text.AddToClassList("load-line-text");
                row.Add(text);
            }

            public void Say(string template)
            {
                text.Template = template;
                row.style.display = string.IsNullOrEmpty(template) ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        static VisualElement Part(VisualElement parent, string classes)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (string name in classes.Split(' ')) e.AddToClassList(name);
            parent.Add(e);
            return e;
        }

        static Label Words(VisualElement parent, string name)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList(name);
            parent.Add(label);
            return label;
        }

        static readonly Texture2D[] ramps = new Texture2D[3];

        // the style sheets have no gradients: dark at the left (0), the right (1) or the foot (2), clear at the other end
        static StyleBackground Ramp(int side)
        {
            ref var ramp = ref ramps[side];
            if (!ramp)
            {
                const int steps = 64;
                ramp = new Texture2D(side == 2 ? 1 : steps, side == 2 ? steps : 1, TextureFormat.RGBA32, false) { name = "Load shade", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int i = 0; i < steps; i++)
                {
                    float dark = side == 1 ? i / (steps - 1f) : 1f - i / (steps - 1f);
                    ramp.SetPixel(side == 2 ? 0 : i, side == 2 ? i : 0, new Color(0.05f, 0.055f, 0.065f, dark * dark * (3f - 2f * dark)));
                }
                ramp.Apply(false, true);
            }
            return new StyleBackground(ramp);
        }
    }
}
