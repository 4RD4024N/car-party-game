using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Players;
using CarParty.Localization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// The vote at the end of a round, under the winner's banner: three modes to vote on with 1-2-3 (the gamepad's
    /// X-Y-B) and how many votes each has; for the one furthest behind, three twists to put on the next round instead.
    /// </summary>
    public sealed class VotePanel : VisualElement
    {
        readonly Label title, sub, timer;
        readonly VisualElement cardsRow;
        readonly VisualElement[] cards = new VisualElement[RoundVote.Choices];
        readonly VisualElement[] icons = new VisualElement[RoundVote.Choices];
        readonly Label[] names = new Label[RoundVote.Choices];
        readonly Label[] hints = new Label[RoundVote.Choices];
        readonly Label[] counts = new Label[RoundVote.Choices];
        int shownRound = -1, myChoice = -1, shownSeconds = -1, shownSignature;

        public VotePanel()
        {
            AddToClassList("vote-panel");
            pickingMode = PickingMode.Ignore;
            title = Make<Label>("vote-title");
            sub = Make<Label>("vote-sub");
            sub.enableRichText = false;
            timer = Make<Label>("vote-timer");
            Add(title);
            Add(sub);
            cardsRow = Make<VisualElement>("vote-cards");
            for (int i = 0; i < RoundVote.Choices; i++)
            {
                var card = Make<VisualElement>("vote-card");
                var key = Make<Label>("vote-key");
                key.text = (i + 1).ToString();
                icons[i] = Make<VisualElement>("vote-icon");
                names[i] = Make<Label>("vote-name");
                hints[i] = Make<Label>("vote-hint");
                counts[i] = Make<Label>("vote-count");
                card.Add(key);
                card.Add(icons[i]);
                card.Add(names[i]);
                card.Add(hints[i]);
                card.Add(counts[i]);
                cards[i] = card;
                cardsRow.Add(card);
            }
            Add(cardsRow);
            Add(timer);
            style.display = DisplayStyle.None;
        }

        static T Make<T>(string className) where T : VisualElement, new()
        {
            var e = new T { pickingMode = PickingMode.Ignore };
            e.AddToClassList(className);
            return e;
        }

        /// <summary>Every frame.</summary>
        public void Refresh(GameManager gm, bool inMatch)
        {
            bool open = inMatch && gm && gm.VoteOpen;
            style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (!open) return;

            var vote = gm.Vote;
            if (vote.Round != shownRound)
            {
                shownRound = vote.Round;
                myChoice = -1;
                SoundBank.Play2D(SoundBank.UiSwoosh, 0.6f);
            }

            var local = NetworkPlayer.Local;
            bool picking = local && vote.Picker == local.NetworkObjectId;
            if (picking && vote.Picked > 0) myChoice = vote.Picked - 1; // the host's word on it
            ReadKeys(gm, vote, picking);

            int seconds = Mathf.CeilToInt(gm.StateTimeRemaining);
            if (seconds != shownSeconds)
            {
                shownSeconds = seconds;
                timer.text = Loc.Seconds(seconds);
            }

            // The cards only when something on them changed.
            int signature = System.HashCode.Combine(vote.GetHashCode(), vote.ModeB, vote.ModeC, vote.TwistA, picking, myChoice);
            if (signature == shownSignature) return;
            shownSignature = signature;

            var picker = GameManager.FindPlayer(vote.Picker);
            title.text = Loc.T(picking ? "ui.vote.revenge" : vote.HasModes ? "ui.vote.mode" : "ui.vote.revenge.wait");
            sub.text = picking ? Loc.T("ui.vote.revenge.sub")
                : picker ? Loc.T("ui.vote.revenge.picker", ("player", picker.DisplayName)) : string.Empty;
            sub.style.display = string.IsNullOrEmpty(sub.text) ? DisplayStyle.None : DisplayStyle.Flex;

            for (int i = 0; i < RoundVote.Choices; i++)
            {
                bool shown = picking ? vote.TwistAt(i) != RoundMutator.None : vote.ModeAt(i) >= 0;
                cards[i].style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (!shown) continue;
                cards[i].EnableInClassList("vote-card--mine", myChoice == i);
                if (picking)
                {
                    names[i].text = GameManager.MutatorTitle(vote.TwistAt(i));
                    hints[i].text = GameManager.MutatorHint(vote.TwistAt(i));
                    icons[i].style.display = DisplayStyle.None;
                    counts[i].style.display = DisplayStyle.None;
                }
                else
                {
                    var mode = gm.Modes[vote.ModeAt(i)];
                    names[i].text = mode.DisplayName;
                    hints[i].text = string.Empty;
                    icons[i].style.display = DisplayStyle.Flex;
                    var icon = Resources.Load<Texture2D>($"ModeIcons/{mode.GetType().Name}");
                    icons[i].style.backgroundImage = icon ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.None);
                    counts[i].style.display = DisplayStyle.Flex;
                    counts[i].text = vote.VotesAt(i) > 0 ? Loc.Plural("ui.vote.count", vote.VotesAt(i)) : " ";
                }
            }
        }

        void ReadKeys(GameManager gm, RoundVote vote, bool picking)
        {
            if (CarInput.Blocked) return;
            for (int i = 0; i < RoundVote.Choices; i++)
            {
                if (!Pressed(i)) continue;
                bool valid = picking ? vote.TwistAt(i) != RoundMutator.None : vote.ModeAt(i) >= 0;
                if (!valid) continue;
                myChoice = i;
                gm.CastVote(i);
                SoundBank.Play2D(SoundBank.UiClick, 0.7f);
            }
        }

        static bool Pressed(int i)
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[Key.Digit1 + i].wasPressedThisFrame) return true;
            var pad = Gamepad.current;
            if (pad == null) return false;
            return i switch
            {
                0 => pad.buttonWest.wasPressedThisFrame,
                1 => pad.buttonNorth.wasPressedThisFrame,
                _ => pad.buttonEast.wasPressedThisFrame,
            };
        }
    }
}
