using System.Linq;
using CarParty.Core;
using UnityEngine;

namespace CarParty.UI
{
    /// <summary>
    /// Temporary IMGUI overlay for the prototype (state, scores, join hints).
    /// Replace with a proper UI Toolkit / uGUI layer later.
    /// </summary>
    public class DebugHud : MonoBehaviour
    {
        const float ReferenceHeight = 1080f;

        GUIStyle huge;
        GUIStyle large;
        GUIStyle medium;
        GUIStyle score;
        GUIStyle small;

        void OnGUI()
        {
            var gm = GameManager.Instance;
            if (!gm) return;
            EnsureStyles();

            float scale = Screen.height / ReferenceHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;

            DrawScoreboard(gm);

            switch (gm.State)
            {
                case GameState.Lobby:
                    Centered(40, "LOBİ", large, Color.white);
                    Centered(110, "Katıl:  Space (WASD)   ·   Enter (Ok tuşları)   ·   Gamepad A", medium, Color.white);
                    Centered(150, gm.CanStartMatch ? "Başlat:  F1  /  Gamepad Start" : "Oyuncu bekleniyor...", medium,
                        new Color(1f, 0.85f, 0.3f));
                    Centered(ReferenceHeight - 60, "Gaz/Fren: W-S · ↑-↓ · RT-LT     Direksiyon: A-D · ←-→ · Sol çubuk     " +
                                                   "El freni: Space · Sağ Ctrl · B     Boost: Sol Shift · Sağ Shift · A", small, Color.white);
                    break;

                case GameState.Countdown:
                    Centered(40, gm.Mode.DisplayName, large, Color.white);
                    Centered(110, gm.Mode.Instructions, medium, Color.white);
                    Centered(ReferenceHeight * 0.5f - 90, Mathf.CeilToInt(gm.StateTimeRemaining).ToString(), huge, Color.white);
                    break;

                case GameState.Playing:
                    int t = Mathf.CeilToInt(gm.Mode.TimeRemaining);
                    Centered(40, $"{gm.Mode.DisplayName}   {t / 60}:{t % 60:00}", large, Color.white);
                    break;

                case GameState.RoundEnd:
                    if (gm.RoundWinners.Count == 0)
                        Centered(ReferenceHeight * 0.5f - 60, "BERABERE!", huge, Color.white);
                    else
                        Centered(ReferenceHeight * 0.5f - 60,
                            string.Join(" & ", gm.RoundWinners.Select(p => p.Name)) + " turu kazandı!",
                            large, gm.RoundWinners[0].Color);
                    break;

                case GameState.MatchEnd:
                    Centered(ReferenceHeight * 0.5f - 90, $"{gm.MatchWinner.Name} ŞAMPİYON!", huge, gm.MatchWinner.Color);
                    break;
            }

            void Centered(float y, string text, GUIStyle style, Color color)
            {
                var rect = new Rect(0f, y, width, style.fontSize * 1.6f);
                Shadowed(rect, text, style, color);
            }
        }

        void DrawScoreboard(GameManager gm)
        {
            float y = 30f;
            foreach (var p in gm.Players)
            {
                Shadowed(new Rect(30f, y, 400f, 40f), $"{p.Name}   {p.Score} / {gm.PointsToWin}", score, p.Color);

                var bar = new Rect(30f, y + 38f, 160f, 6f);
                DrawRect(bar, new Color(0f, 0f, 0f, 0.5f));
                bar.width *= p.Car.BoostNormalized;
                DrawRect(bar, p.Car.IsBoosting ? Color.white : p.Color);
                y += 60f;
            }
        }

        static void Shadowed(Rect rect, string text, GUIStyle style, Color color)
        {
            var shadow = rect;
            shadow.position += new Vector2(2f, 2f);
            style.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
            GUI.Label(shadow, text, style);
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }

        static void DrawRect(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        void EnsureStyles()
        {
            if (huge != null) return;
            huge = MakeStyle(140, TextAnchor.UpperCenter);
            large = MakeStyle(56, TextAnchor.UpperCenter);
            medium = MakeStyle(28, TextAnchor.UpperCenter);
            score = MakeStyle(28, TextAnchor.UpperLeft);
            small = MakeStyle(20, TextAnchor.UpperCenter);
        }

        static GUIStyle MakeStyle(int size, TextAnchor anchor) => new(GUI.skin.label)
        {
            fontSize = size,
            fontStyle = FontStyle.Bold,
            alignment = anchor,
            wordWrap = false,
        };
    }
}
