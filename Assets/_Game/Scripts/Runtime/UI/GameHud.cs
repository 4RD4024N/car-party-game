using System.Linq;
using CarParty.Core;
using UnityEngine;

namespace CarParty.UI
{
    /// <summary>
    /// Temporary IMGUI overlay for the match itself (countdown, timer, scores, winners).
    /// The room / menu screens are drawn by <see cref="MenuUI"/>.
    /// </summary>
    public class GameHud : MonoBehaviour
    {
        void OnGUI()
        {
            var gm = GameManager.Instance;
            if (!gm || !gm.IsSpawned || gm.State == GameState.Lobby) return;

            float width = UiStyles.Begin();
            float middle = UiStyles.ReferenceHeight * 0.5f;
            DrawScoreboard(gm);

            switch (gm.State)
            {
                case GameState.Countdown:
                    UiStyles.Centered(width, 40, gm.Mode.DisplayName, UiStyles.Title, Color.white);
                    UiStyles.Centered(width, 110, gm.Mode.Instructions, UiStyles.Body, Color.white);
                    UiStyles.Centered(width, middle - 90, Mathf.CeilToInt(gm.StateTimeRemaining).ToString(),
                        UiStyles.Huge, Color.white);
                    break;

                case GameState.Playing:
                    int t = Mathf.CeilToInt(gm.RoundTimeRemaining);
                    UiStyles.Centered(width, 40, $"{gm.Mode.DisplayName}   {t / 60}:{t % 60:00}", UiStyles.Title, Color.white);
                    UiStyles.Centered(width, 110, gm.ModeStatus, UiStyles.Body, Color.white);
                    if (Players.NetworkPlayer.Local)
                        UiStyles.Centered(width, UiStyles.ReferenceHeight - 90, gm.Mode.DescribeForPlayer(Players.NetworkPlayer.Local),
                            UiStyles.Body, Color.white);
                    break;

                case GameState.RoundEnd:
                    var winners = gm.RoundWinners.ToList();
                    if (winners.Count == 0)
                        UiStyles.Centered(width, middle - 60, "BERABERE!", UiStyles.Huge, Color.white);
                    else
                        UiStyles.Centered(width, middle - 60,
                            string.Join(" & ", winners.Select(p => p.DisplayName)) + " turu kazandı!",
                            UiStyles.Title, winners[0].Color);
                    break;

                case GameState.MatchEnd:
                    var champion = gm.MatchWinner;
                    if (champion)
                        UiStyles.Centered(width, middle - 90, $"{champion.DisplayName} ŞAMPİYON!", UiStyles.Huge, champion.Color);
                    UiStyles.Centered(width, middle + 80, "Odaya dönülüyor...", UiStyles.Body, Color.white);
                    break;
            }
        }

        static void DrawScoreboard(GameManager gm)
        {
            float y = 30f;
            foreach (var p in gm.Players)
            {
                string alive = p.IsInWorld ? "" : "  ✗";
                UiStyles.Shadowed(new Rect(30f, y, 500f, 40f), $"{p.DisplayName}   {p.Score} / {gm.PointsToWin}{alive}",
                    UiStyles.BodyLeft, p.Color);

                var bar = new Rect(30f, y + 36f, 160f, 6f);
                UiStyles.Fill(bar, new Color(0f, 0f, 0f, 0.5f));
                bar.width *= p.BoostNormalized;
                UiStyles.Fill(bar, p.IsBoosting ? Color.white : p.Color);
                y += 56f;
            }
        }
    }
}
