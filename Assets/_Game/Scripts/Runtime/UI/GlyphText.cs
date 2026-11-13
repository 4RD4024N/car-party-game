using System;
using System.Collections.Generic;
using System.Text;
using CarParty.Localization;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// A line of key hints (or any text) whose <c>{Action}</c> placeholders are drawn as the device in use has them:
    /// key caps on the keyboard, button glyphs on a pad (<see cref="InputGlyphs"/>). Lines break at <c>\n</c>; text
    /// between the placeholders is plain labels that take the element's own text style (colour, size, shadow are
    /// inherited). Redraws itself when the device, a binding or the language changes.
    /// <code>new GlyphText("{Boost}: Boost   ·   {Reset}: Başa dön")</code>
    /// A template may also be a language key's text: <c>GlyphText.FromKey("hud.hint.reset")</c>.
    /// </summary>
    public class GlyphText : VisualElement
    {
        string template;
        string key;
        readonly List<InputGlyphs.Part> parts = new();

        static readonly List<WeakReference<GlyphText>> live = new();
        static bool hooked;

        public GlyphText(string template = null)
        {
            AddToClassList("glyph-text");
            pickingMode = PickingMode.Ignore;
            Track(this);
            Template = template;
        }

        /// <summary>A hint whose text is a key of the language tables (follows the language too).</summary>
        public static GlyphText FromKey(string key)
        {
            var text = new GlyphText();
            text.Key = key;
            return text;
        }

        /// <summary>The text with its <c>{Action}</c> placeholders; set again only rebuilds when it differs.</summary>
        public string Template
        {
            get => template;
            set
            {
                if (key == null && template == value) return;
                key = null;
                template = value;
                Rebuild();
            }
        }

        /// <summary>The language key the text comes from (null: <see cref="Template"/> as given).</summary>
        public string Key
        {
            get => key;
            set
            {
                if (key == value) return;
                key = value;
                Rebuild();
            }
        }

        public bool IsEmpty => string.IsNullOrEmpty(key == null ? template : key);

        void Rebuild()
        {
            Clear();
            // From a key: the language's text, its placeholders left for us (Loc fills only what it knows).
            string text = key != null ? LocTemplate(key) : template;
            if (string.IsNullOrEmpty(text)) return;
            foreach (var line in text.Split('\n'))
            {
                var row = new VisualElement();
                row.AddToClassList("glyph-row");
                row.pickingMode = PickingMode.Ignore;
                AddLine(row, line);
                Add(row);
            }
        }

        static string LocTemplate(string key)
        {
            // Loc would turn {Boost} into its plain-text label; here it must stay a placeholder to become a glyph.
            var hook = Loc.ActionText;
            Loc.ActionText = null;
            try
            {
                return Loc.T(key);
            }
            finally
            {
                Loc.ActionText = hook;
            }
        }

        void AddLine(VisualElement row, string line)
        {
            var run = new StringBuilder();
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '{')
                {
                    int end = line.IndexOf('}', i + 1);
                    if (end > i + 1)
                    {
                        string action = line.Substring(i + 1, end - i - 1);
                        if (InputGlyphs.Knows(action))
                        {
                            Flush(row, run);
                            AddAction(row, action);
                            i = end;
                            continue;
                        }
                    }
                }
                run.Append(c);
            }
            Flush(row, run);
        }

        static void Flush(VisualElement row, StringBuilder run)
        {
            string text = run.ToString().Trim();
            run.Clear();
            if (text.Length == 0) return;
            var label = new Label(text);
            label.AddToClassList("glyph-label");
            label.pickingMode = PickingMode.Ignore;
            row.Add(label);
        }

        void AddAction(VisualElement row, string action)
        {
            parts.Clear();
            InputGlyphs.For(action, parts);
            var group = new VisualElement();
            group.AddToClassList("glyph-group");
            group.pickingMode = PickingMode.Ignore;
            foreach (var part in parts)
            {
                if (part.Separator)
                {
                    var slash = new Label(part.Text);
                    slash.AddToClassList("glyph-separator");
                    slash.pickingMode = PickingMode.Ignore;
                    group.Add(slash);
                }
                else if (part.Image)
                {
                    var glyph = new VisualElement();
                    glyph.AddToClassList("glyph");
                    glyph.pickingMode = PickingMode.Ignore;
                    glyph.style.backgroundImage = new StyleBackground(part.Image);
                    glyph.tooltip = part.Text;
                    group.Add(glyph);
                }
                else
                {
                    var cap = new Label(part.Text);
                    cap.AddToClassList("key-cap");
                    cap.pickingMode = PickingMode.Ignore;
                    group.Add(cap);
                }
            }
            row.Add(group);
        }

        // ================= Every hint follows the device and the language =================

        static void Track(GlyphText text)
        {
            if (!hooked)
            {
                hooked = true;
                InputGlyphs.Changed += RebuildAll;
                Loc.Changed += RebuildAll;
            }
            live.Add(new WeakReference<GlyphText>(text));
        }

        static void RebuildAll()
        {
            for (int i = live.Count - 1; i >= 0; i--)
            {
                if (!live[i].TryGetTarget(out var text))
                {
                    live.RemoveAt(i);
                    continue;
                }
                text.Rebuild();
            }
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            live.Clear();
            hooked = false; // the events were cleared with their owners' statics
        }
    }
}
