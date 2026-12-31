using CarParty.Audio;
using CarParty.Players;
using UnityEngine.InputSystem;

namespace CarParty.UI
{
    public partial class GameUI
    {
        const int TypedLength = 8;
        const ulong TypedHash = 0x50A1FDAFACFA93CE;

        Keyboard typedOn;
        string typed = "";

        void ListenTo(Keyboard keyboard)
        {
            if (typedOn == keyboard) return;
            if (typedOn != null) typedOn.onTextInput -= OnTyped;
            typedOn = keyboard;
            if (typedOn != null) typedOn.onTextInput += OnTyped;
        }

        // letters typed in the lobby outside every text field
        void OnTyped(char c)
        {
            if (Progression.ExtraCar || view != View.Room || IntroPlaying || ChatFocused || PlateFocused || ModeSearchFocused
                || Controls.KeyBindings.Busy || Cameras.Studio.StudioCam.Active)
            {
                typed = "";
                return;
            }
            typed += char.ToLowerInvariant(c);
            if (typed.Length > TypedLength) typed = typed[^TypedLength..];
            if (typed.Length < TypedLength || Hash(typed) != TypedHash) return;
            typed = "";
            Progression.ExtraCar = true;
            SoundBank.PlayUi(SoundBank.LiftThunk, 0.8f);
            RefreshEditor();
        }

        static ulong Hash(string text)
        {
            ulong hash = 14695981039346656037;
            foreach (char c in text) hash = unchecked((hash ^ c) * 1099511628211);
            return hash;
        }
    }
}
