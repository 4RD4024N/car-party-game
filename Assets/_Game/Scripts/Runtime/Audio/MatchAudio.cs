using CarParty.Core;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>Announcer-style 2D sounds for the match flow: countdown beeps, "go", round and match end.</summary>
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
                if (second != lastCountdownSecond && second > 0) SoundBank.Play2D(SoundBank.Beep, 0.8f);
                lastCountdownSecond = second;
            }
            else
            {
                lastCountdownSecond = -1;
            }

            if (state == lastState) return;
            switch (state)
            {
                case GameState.Playing: SoundBank.Play2D(SoundBank.Go, 0.9f); break;
                case GameState.RoundEnd: SoundBank.Play2D(SoundBank.Whistle, 0.7f); break;
                case GameState.MatchEnd: SoundBank.Play2D(SoundBank.Horn, 0.8f); break;
            }
            lastState = state;
        }
    }
}
