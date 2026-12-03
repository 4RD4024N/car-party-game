using CarParty.Core;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>2D announcer sounds for the match flow: countdown, go, round whistle, end crowd</summary>
    public class MatchAudio : MonoBehaviour
    {
        GameState lastState = GameState.Lobby;
        int lastCountdownSecond = -1;

        void Update()
        {
            var gm = GameManager.Instance;
            if (!gm || !gm.IsSpawned) return;

            var state = gm.State;
            if (state == GameState.Countdown)
            {
                int second = Mathf.CeilToInt(gm.StateTimeRemaining);
                // before 3-2-1 the mode's card is up with its own sound
                if (second != lastCountdownSecond && second > 0 && second <= Mathf.CeilToInt(gm.CountdownSeconds))
                {
                    var (pitch, volume) = SoundBank.CountdownStep(second);
                    SoundBank.Play2D(SoundBank.Count, volume, pitch);
                }
                lastCountdownSecond = second;
            }
            else
            {
                lastCountdownSecond = -1;
            }

            if (state == lastState) return;
            switch (state)
            {
                case GameState.Playing:
                    SoundBank.Play2D(SoundBank.Go, 0.9f);
                    SoundBank.Play2D(SoundBank.GoBoom, 0.45f);
                    break;
                case GameState.RoundEnd: SoundBank.Play2D(SoundBank.Whistle, 0.7f); break;
                case GameState.MatchEnd: SoundBank.Play2D(SoundBank.Stadium, 0.75f); break;
            }
            lastState = state;
        }
    }
}
