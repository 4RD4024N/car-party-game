using UnityEngine;

namespace CarParty.UI
{
    /// <summary>Shared IMGUI styling for the prototype screens (1080p reference, scaled to the window).</summary>
    public static class UiStyles
    {
        public const float ReferenceHeight = 1080f;

        public static GUIStyle Huge { get; private set; }
        public static GUIStyle Title { get; private set; }
        public static GUIStyle Header { get; private set; }
        public static GUIStyle Body { get; private set; }
        public static GUIStyle BodyLeft { get; private set; }
        public static GUIStyle Small { get; private set; }
        public static GUIStyle Button { get; private set; }
        public static GUIStyle TextField { get; private set; }
        public static GUIStyle Toggle { get; private set; }

        /// <summary>Call at the start of OnGUI; returns the virtual screen width.</summary>
        public static float Begin()
        {
            Ensure();
            float scale = Screen.height / ReferenceHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            return Screen.width / scale;
        }

        static void Ensure()
        {
            if (Huge != null) return;
            Huge = Label(140, TextAnchor.UpperCenter);
            Title = Label(56, TextAnchor.UpperCenter);
            Header = Label(34, TextAnchor.UpperLeft);
            Body = Label(26, TextAnchor.UpperCenter);
            BodyLeft = Label(26, TextAnchor.UpperLeft);
            BodyLeft.wordWrap = true;
            Small = Label(20, TextAnchor.UpperCenter);
            Button = new GUIStyle(GUI.skin.button) { fontSize = 26, fontStyle = FontStyle.Bold };
            TextField = new GUIStyle(GUI.skin.textField) { fontSize = 26, alignment = TextAnchor.MiddleLeft };
            Toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 24 };
        }

        static GUIStyle Label(int size, TextAnchor anchor) => new(GUI.skin.label)
        {
            fontSize = size,
            fontStyle = FontStyle.Bold,
            alignment = anchor,
            wordWrap = false,
            richText = true,
        };

        public static void Shadowed(Rect rect, string text, GUIStyle style, Color color)
        {
            var shadow = rect;
            shadow.position += new Vector2(2f, 2f);
            style.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
            GUI.Label(shadow, text, style);
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }

        public static void Centered(float width, float y, string text, GUIStyle style, Color color) =>
            Shadowed(new Rect(0f, y, width, style.fontSize * 1.6f), text, style, color);

        public static void Fill(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        public static void Panel(Rect rect) => Fill(rect, new Color(0.05f, 0.06f, 0.09f, 0.85f));
    }
}
