#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// Editor and development builds only: watches every UIDocument for buttons and fields that sit on top of each other
    /// (the back button under the garage's first tab) or run off the screen, and logs each case once with both elements' paths.
    /// An overlap has to hold for a while before it counts, so slide-ins and pops don't.
    /// </summary>
    public class UiOverlapGuard : MonoBehaviour
    {
        const float ScanEvery = 0.5f;
        // scans an overlap has to last (1.5 s)
        const int Persist = 3;
        // px each rect is shrunk by first: touching borders and shadows aren't overlaps
        const float Slack = 3f;
        // share of the smaller control that has to be covered
        const float Share = 0.15f;
        // px a control may run past the screen edge
        const float EdgeSlack = 4f;

        public static UiOverlapGuard Instance { get; private set; }

        /// <summary>Everything reported since the start, for a test or the console.</summary>
        public static readonly List<string> Reported = new();

        readonly List<(VisualElement element, Rect rect, int order)> controls = new();
        // opaque panels in draw order: a control drawn before one and under it is hidden, not overlapped (a dialog over the menu)
        readonly List<(VisualElement element, Rect rect, int order)> covers = new();
        int order;
        readonly Dictionary<string, int> seen = new();
        readonly Dictionary<string, int> next = new();
        readonly HashSet<string> told = new();
        float due;

        public static void Ensure(GameObject host)
        {
            if (!Instance) host.AddComponent<UiOverlapGuard>();
        }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (Time.unscaledTime < due) return;
            due = Time.unscaledTime + ScanEvery;
            next.Clear();
            foreach (var document in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                // world-space and render-texture panels (the garage's screens) have their own coordinates
                if (!document || !document.isActiveAndEnabled || document.panelSettings == null || document.panelSettings.targetTexture) continue;
                var root = document.rootVisualElement;
                if (root == null || root.panel == null) continue;
                Scan(root);
            }
            seen.Clear();
            foreach (var pair in next) seen[pair.Key] = pair.Value;
        }

        void Scan(VisualElement root)
        {
            controls.Clear();
            covers.Clear();
            order = 0;
            Rect screen = root.worldBound;
            if (screen.width < 10f || screen.height < 10f) return;
            Collect(root, screen, 1f, false);
            controls.RemoveAll(Hidden);

            for (int i = 0; i < controls.Count; i++)
            {
                var (a, ra, _) = controls[i];
                for (int j = i + 1; j < controls.Count; j++)
                {
                    var (b, rb, _) = controls[j];
                    if (a.Contains(b) || b.Contains(a)) continue;
                    var x = Shrink(ra);
                    var y = Shrink(rb);
                    if (!x.Overlaps(y)) continue;
                    float w = Mathf.Min(x.xMax, y.xMax) - Mathf.Max(x.xMin, y.xMin);
                    float h = Mathf.Min(x.yMax, y.yMax) - Mathf.Max(x.yMin, y.yMin);
                    float smaller = Mathf.Min(x.width * x.height, y.width * y.height);
                    if (smaller <= 0f || w * h < smaller * Share) continue;
                    string pa = Path(a), pb = Path(b);
                    Count(string.CompareOrdinal(pa, pb) < 0 ? $"{pa}  <->  {pb}" : $"{pb}  <->  {pa}", "overlap", screen);
                }
            }
        }

        // visible, clipped by every overflow:hidden ancestor; off-screen parts of a control not in a scroll view count too
        void Collect(VisualElement e, Rect clip, float opacity, bool scrolled)
        {
            var style = e.resolvedStyle;
            if (style.display == DisplayStyle.None || style.visibility == Visibility.Hidden) return;
            opacity *= style.opacity;
            if (opacity < 0.05f) return;
            Rect bounds = e.worldBound;
            if (float.IsNaN(bounds.x) || float.IsNaN(bounds.width)) return;
            if (e is ScrollView) scrolled = true;

            if (IsControl(e))
            {
                Rect shown = Intersect(bounds, clip);
                if (shown.width > 2f && shown.height > 2f) controls.Add((e, shown, order++));
                if (!scrolled)
                {
                    var screen = e.panel.visualTree.worldBound;
                    if (bounds.xMin < screen.xMin - EdgeSlack || bounds.yMin < screen.yMin - EdgeSlack
                        || bounds.xMax > screen.xMax + EdgeSlack || bounds.yMax > screen.yMax + EdgeSlack)
                        Count(Path(e), "off screen", screen);
                }
                // a button's own children (its icon, its label) are part of it
                return;
            }
            if (opacity > 0.85f && style.backgroundColor.a > 0.85f && bounds.width > 40f && bounds.height > 40f)
                covers.Add((e, Intersect(bounds, clip), order++));
            // resolvedStyle has no overflow: an inline one, or a scroll view's viewport (the clipping that matters)
            if (e.style.overflow.value == Overflow.Hidden || e.ClassListContains(ScrollView.viewportUssClassName))
                clip = Intersect(clip, bounds);
            if (clip.width <= 0f || clip.height <= 0f) return;
            for (int i = 0; i < e.hierarchy.childCount; i++) Collect(e.hierarchy[i], clip, opacity, scrolled);
        }

        bool Hidden((VisualElement element, Rect rect, int order) c)
        {
            float area = c.rect.width * c.rect.height;
            foreach (var (plate, rect, at) in covers)
            {
                if (at < c.order || plate.Contains(c.element)) continue;
                var over = Intersect(c.rect, rect);
                if (over.width * over.height >= area * 0.8f) return true;
            }
            return false;
        }

        static bool IsControl(VisualElement e) =>
            e is Button || e is Toggle || e is TextField || e is Slider || e is SliderInt || e is DropdownField;

        void Count(string key, string kind, Rect screen)
        {
            key = kind + ": " + key;
            int times = (seen.TryGetValue(key, out int before) ? before : 0) + 1;
            next[key] = times;
            if (times < Persist || !told.Add(key)) return;
            string line = $"[UI {kind}] {key.Substring(kind.Length + 2)}  (screen {screen.width:0}x{screen.height:0})";
            Reported.Add(line);
            Debug.LogWarning(line);
        }

        static Rect Shrink(Rect r) => Rect.MinMaxRect(r.xMin + Slack, r.yMin + Slack, r.xMax - Slack, r.yMax - Slack);

        static Rect Intersect(Rect a, Rect b)
        {
            float xMin = Mathf.Max(a.xMin, b.xMin), yMin = Mathf.Max(a.yMin, b.yMin);
            float xMax = Mathf.Min(a.xMax, b.xMax), yMax = Mathf.Min(a.yMax, b.yMax);
            return xMax <= xMin || yMax <= yMin ? Rect.zero : Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        // "garage-hints > Button(btn-small) 'Back'": the nearest named or classed ancestors, then the control and its text
        static string Path(VisualElement e)
        {
            var parts = new List<string>();
            int depth = 0;
            for (var p = e.hierarchy.parent; p != null && depth < 3; p = p.hierarchy.parent)
            {
                string tag = Tag(p);
                if (tag == null) continue;
                parts.Insert(0, tag);
                depth++;
            }
            var sb = new StringBuilder();
            foreach (var part in parts) sb.Append(part).Append(" > ");
            sb.Append(e.GetType().Name);
            string own = Tag(e);
            if (own != null) sb.Append('(').Append(own).Append(')');
            string text = e is TextElement t ? t.text : e is Toggle toggle ? toggle.label : null;
            if (!string.IsNullOrEmpty(text)) sb.Append(" '").Append(text.Length > 24 ? text.Substring(0, 24) + "…" : text).Append('\'');
            return sb.ToString();
        }

        static string Tag(VisualElement e)
        {
            if (!string.IsNullOrEmpty(e.name)) return e.name;
            foreach (var c in e.GetClasses())
                if (!c.StartsWith("unity-") && !c.StartsWith("anim-") && c != "grow") return c;
            return null;
        }
    }
}
#endif
