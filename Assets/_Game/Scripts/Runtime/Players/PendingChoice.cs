using System;

namespace CarParty.Players
{
    /// <summary>Something the owner chose that the host has to put in force: their own choice is the one shown until the host's word is the same; said again when the host did not take it.</summary>
    public struct PendingChoice<T> where T : IEquatable<T>
    {
        /// <summary>Time for the host's answer (s). Equal before that is no answer yet: back to the old car quickly, the one in between is still on its way.</summary>
        public const float AnswerWithin = 1.2f;
        /// <summary>Said this often for nothing: the host will not have it, its own value is shown again.</summary>
        public const int Tries = 6;

        T value;
        float saidAt;
        int tries;

        public bool Waiting { get; private set; }

        public readonly T Shown(T host) => Waiting ? value : host;

        public void Choose(T chosen, float now)
        {
            value = chosen;
            saidAt = now;
            tries = 1;
            Waiting = true;
        }

        public void Drop() => Waiting = false;

        /// <summary>Now and then: true when the choice is to be sent once more.</summary>
        public bool SayAgain(T host, float now)
        {
            if (!Waiting || now - saidAt < AnswerWithin) return false;
            if (host.Equals(value) || tries >= Tries)
            {
                Waiting = false;
                return false;
            }
            tries++;
            saidAt = now;
            return true;
        }
    }
}
