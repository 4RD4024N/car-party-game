using System;
using CarParty.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    public partial class GameUI
    {
        /// <summary>A button that asks once more on itself before it does what can't be taken back.</summary>
        sealed class AskTwice
        {
            const long CalmAfter = 4000;
            // a double click must not answer the question it has just raised
            const float TooSoon = 0.35f;

            readonly Button button;
            readonly Action act;
            string words, question;
            bool needed = true, asking;
            float askedAt;
            IVisualElementScheduledItem calm;

            public AskTwice(Button button, string words, string question, Action act)
            {
                this.button = button;
                this.act = act;
                button.clicked += Press;
                Say(words, question);
            }

            /// <summary>What the button says and asks; <paramref name="ask"/> false: one press is enough.</summary>
            public void Say(string wordsKey, string questionKey, bool ask = true)
            {
                needed = ask;
                if (wordsKey == words && questionKey == question) return;
                words = wordsKey;
                question = questionKey;
                Mark(false);
            }

            public void Calm()
            {
                if (asking) Mark(false);
            }

            void Press()
            {
                if (needed && !asking)
                {
                    Mark(true);
                    askedAt = Time.unscaledTime;
                    calm = button.schedule.Execute(Calm);
                    calm.ExecuteLater(CalmAfter);
                    return;
                }
                if (asking && Time.unscaledTime - askedAt < TooSoon) return;
                Mark(false);
                act();
            }

            void Mark(bool on)
            {
                calm?.Pause();
                asking = on;
                Loc.Bind(button, on ? question : words);
                button.EnableInClassList("btn-sure", on);
            }
        }
    }
}
