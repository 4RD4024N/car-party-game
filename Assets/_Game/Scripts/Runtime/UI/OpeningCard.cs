using System;
using CarParty.Localization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>The card before the intro: the game's name, "game" under it and who made it, on the intro's navy; any key
    /// skips to its fade. Once per launch, in the scene the game opened in; `done` runs as it ends (the intro follows)</summary>
    public class OpeningCard : MonoBehaviour
    {
        const float FadeIn = 0.45f;
        const float CreditAt = 0.7f;
        const float CreditFade = 0.5f;
        const float FadeOutAt = 2.9f;
        const float FadeOut = 0.4f;
        /// <summary>The two makers, equal shares of the work: which one is named first is drawn each launch</summary>
        public static readonly string[] Makers = { "Arda Özan", "Baran Koca" };

        static bool shown;
        static string launchScene;

        VisualElement layer, logo, credit;
        Action done;
        float time;
        bool ending;

        public bool IsPlaying => this && enabled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            shown = false;
            launchScene = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void RememberLaunchScene() => launchScene = SceneManager.GetActiveScene().name;

        public static OpeningCard TryShow(GameObject host, VisualElement uiRoot, Action done)
        {
            if (shown || Application.isBatchMode || SceneManager.GetActiveScene().name != launchScene) return null;
            shown = true;
            var card = host.AddComponent<OpeningCard>();
            card.done = done;
            card.Build(uiRoot);
            return card;
        }

        void Build(VisualElement uiRoot)
        {
            layer = Element("opening-layer");
            logo = Element("opening-logo");
            // the name in the wordmark's letters and colours (Textures/logo.png still reads the working title)
            var name = Element("opening-name");
            name.Add(Text("FENDER", "opening-name-first"));
            name.Add(Text("BENDER", "opening-name-second"));
            logo.Add(name);
            logo.Add(Text(Loc.T("ui.opening.game"), "opening-game"));
            logo.style.opacity = 0f;
            layer.Add(logo);
            credit = Element("opening-credit");
            credit.Add(Text(Loc.T("ui.opening.createdby"), "opening-credit-caption"));
            int first = UnityEngine.Random.Range(0, Makers.Length);
            credit.Add(Text($"{Makers[first]} & {Makers[1 - first]}", "opening-credit-names"));
            credit.style.opacity = 0f;
            layer.Add(credit);
            uiRoot.Add(layer);
            layer.BringToFront();
        }

        static VisualElement Element(params string[] classes)
        {
            // the card swallows clicks: nothing under it is live yet
            var element = new VisualElement();
            foreach (var c in classes) element.AddToClassList(c);
            return element;
        }

        static Label Text(string text, string cls)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(cls);
            return label;
        }

        void Update()
        {
            // capped so the first long frames after loading don't eat the card
            time += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            if (!ending && time < FadeOutAt && SkipPressed()) time = FadeOutAt;
            ending = time >= FadeOutAt;

            float rise = Mathf.Clamp01(time / FadeIn);
            float appear = rise * rise * (3f - 2f * rise);
            float content = 1f - Mathf.Clamp01((time - FadeOutAt) / FadeOut);
            logo.style.opacity = appear * content;
            float scale = Mathf.Lerp(0.94f, 1f, appear) + 0.02f * Mathf.Clamp01(time / FadeOutAt);
            logo.style.scale = new Scale(new Vector3(scale, scale, 1f));
            float c = Mathf.Clamp01((time - CreditAt) / CreditFade);
            credit.style.opacity = c * c * (3f - 2f * c) * content;

            // the navy stays: the intro fades up out of the same colour
            if (time >= FadeOutAt + FadeOut) Close();
        }

        static bool SkipPressed()
        {
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true;
            if (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame)) return true;
            foreach (var pad in Gamepad.all)
                if (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame) return true;
            return false;
        }

        void Close()
        {
            enabled = false;
            var then = done;
            done = null;
            then?.Invoke();
            layer?.RemoveFromHierarchy();
            Destroy(this);
        }

        void OnDestroy() => layer?.RemoveFromHierarchy();
    }
}
