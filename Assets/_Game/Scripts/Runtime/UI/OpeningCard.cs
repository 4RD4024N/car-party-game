using System;
using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Localization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>The card before the intro, a fender bender of its own: FENDER drives in from the left and BENDER from the right,
    /// they meet in the middle with a crunch, a flash, a shake and sparks, bounce off (BENDER stays a little bent), a skid
    /// mark is laid under them, then "a party game" and who made it. Any key skips to its fade. Once per launch, in the scene
    /// the game opened in; `done` runs as it ends (the intro follows)</summary>
    public class OpeningCard : MonoBehaviour
    {
        // the timeline (s)
        const float DriveFrom = 0.15f, Impact = 0.62f;
        const float SkidAt = 0.8f, SkidTime = 0.45f;
        const float GameAt = 0.95f, GameTime = 0.6f;
        const float CreditAt = 1.4f, CreditTime = 0.55f;
        const float FadeOutAt = 3.4f, FadeOut = 0.45f;
        // px each word starts off its place
        const float DriveDistance = 1300f;

        /// <summary>The two makers, equal shares of the work: which one is named first is drawn each launch</summary>
        public static readonly string[] Makers = { "Arda Özan", "Baran Koca" };

        static readonly Color Yellow = new(246f / 255f, 185f / 255f, 38f / 255f);

        static bool shown;
        static string launchScene;

        VisualElement layer, logo, credit, flash, skidLeft, skidRight, sparkBox;
        Label first, second, game;
        readonly List<VisualElement> streaks = new();
        readonly List<Spark> sparks = new();
        Action done;
        float time;
        bool ending, crashed, remeasured;

        sealed class Spark
        {
            public VisualElement view;
            public Vector2 position, velocity;
            public float life, age;
        }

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
            first = Text("FENDER", "opening-name-first");
            second = Text("BENDER", "opening-name-second");
            // speed lines trailing each word while it drives in
            AddStreaks(first, true);
            AddStreaks(second, false);
            name.Add(first);
            name.Add(second);
            logo.Add(name);
            // the skid mark, laid from the point of impact out both ways
            var skid = Element("opening-skid");
            skidLeft = Element("opening-skid-half", "opening-skid-half--left");
            skidRight = Element("opening-skid-half", "opening-skid-half--right");
            skid.Add(skidLeft);
            skid.Add(skidRight);
            logo.Add(skid);
            game = Text(Loc.T("ui.opening.game"), "opening-game");
            logo.Add(game);
            layer.Add(logo);

            sparkBox = Element("opening-sparks");
            layer.Add(sparkBox);

            credit = Element("opening-credit");
            credit.Add(Text(Loc.T("ui.opening.createdby"), "opening-credit-caption"));
            int lead = UnityEngine.Random.Range(0, Makers.Length);
            credit.Add(Text($"{Makers[lead]} & {Makers[1 - lead]}", "opening-credit-names"));
            layer.Add(credit);

            flash = Element("opening-flash");
            flash.pickingMode = PickingMode.Ignore;
            layer.Add(flash);

            first.style.opacity = second.style.opacity = 0f;
            game.style.opacity = credit.style.opacity = flash.style.opacity = 0f;
            SetSkid(0f);
            uiRoot.Add(layer);
            layer.BringToFront();
        }

        void AddStreaks(Label word, bool fromLeft)
        {
            for (int i = 0; i < 3; i++)
            {
                var line = Element("opening-streak");
                line.pickingMode = PickingMode.Ignore;
                line.style.top = Length.Percent(30f + i * 18f);
                // behind the word: off its trailing side
                if (fromLeft) line.style.right = Length.Percent(100f);
                else line.style.left = Length.Percent(100f);
                line.style.width = 160f + 90f * ((i * 7) % 3);
                word.Add(line);
                streaks.Add(line);
            }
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

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        static float EaseOut(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t) * (1f - t);
        }

        void Update()
        {
            // capped so the first long frames after loading don't eat the card
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            time += dt;
            if (!ending && time < FadeOutAt && SkipPressed())
            {
                // skipped: everything in place, straight to the fade
                time = FadeOutAt;
                crashed = true;
            }
            ending = time >= FadeOutAt;
            Pose(dt);
            // the navy stays: the intro fades up out of the same colour
            if (time >= FadeOutAt + FadeOut) Close();
        }

#if UNITY_EDITOR
        /// <summary>The UI gallery: the card held at its last moment, everything in place.</summary>
        internal static void Preview(GameObject host, VisualElement uiRoot)
        {
            var card = host.AddComponent<OpeningCard>();
            card.Build(uiRoot);
            card.time = FadeOutAt;
            card.crashed = card.remeasured = true;
            card.Pose(0f);
        }
#endif

        void Pose(float dt)
        {
            // a dynamic font's glyphs land in its atlas after the first layout, which can leave the words measured short in a build
            if (!remeasured && time >= DriveFrom)
            {
                remeasured = true;
                foreach (var word in new[] { first, second, game })
                {
                    string text = word.text;
                    word.text = string.Empty;
                    word.text = text;
                }
            }

            float content = 1f - Mathf.Clamp01((time - FadeOutAt) / FadeOut);

            // driving in: speeding up all the way, as cars do into each other
            float drive = Mathf.Clamp01((time - DriveFrom) / (Impact - DriveFrom));
            float closing = 1f - drive * drive;
            float offset = DriveDistance * closing;
            // after the hit: thrown back a little and settling, a damped bounce
            float since = time - Impact;
            float bounce = since > 0f ? 26f * Mathf.Exp(-since * 7f) * Mathf.Sin(since * 22f) : 0f;
            first.style.translate = new Translate(-offset - Mathf.Max(0f, bounce), 0f);
            second.style.translate = new Translate(offset + Mathf.Max(0f, bounce), 0f);
            float visible = Smooth((time - DriveFrom) / 0.12f) * content;
            first.style.opacity = second.style.opacity = visible;
            // a lean into the drive, and BENDER left bent by the hit
            float lean = since < 0f ? -4f * drive : 0f;
            float dent = since > 0f ? Mathf.Lerp(0f, -3.5f, Smooth(since / 0.15f)) + 2.5f * Mathf.Exp(-since * 6f) * Mathf.Sin(since * 30f) : 0f;
            first.style.rotate = new Rotate(new Angle(since < 0f ? lean : 1.5f * Mathf.Exp(-since * 8f) * Mathf.Sin(since * 26f), AngleUnit.Degree));
            second.style.rotate = new Rotate(new Angle(since < 0f ? -lean : dent, AngleUnit.Degree));
            float streak = since < 0f ? Smooth(drive * 3f) : Mathf.Clamp01(1f - since / 0.12f);
            foreach (var line in streaks) line.style.opacity = streak * 0.8f;

            if (!crashed && since >= 0f) Crash();

            // the flash and the shake of the hit
            flash.style.opacity = since >= 0f ? 0.55f * Mathf.Exp(-since * 14f) * content : 0f;
            float shake = since >= 0f ? 16f * Mathf.Exp(-since * 9f) : 0f;
            logo.style.translate = new Translate(Mathf.Sin(time * 91f) * shake, Mathf.Cos(time * 73f) * shake * 0.6f);
            // the whole card drifting a touch closer while it stays up, and on out as it goes
            float scale = 1f + 0.025f * Mathf.Clamp01(time / FadeOutAt) + 0.06f * (1f - content);
            logo.style.scale = new Scale(new Vector3(scale, scale, 1f));

            SetSkid(EaseOut((time - SkidAt) / SkidTime) * content);

            // "a party game": the letters closing in to their spacing
            float g = EaseOut((time - GameAt) / GameTime);
            game.style.opacity = g * content;
            game.style.letterSpacing = Mathf.Lerp(34f, 8f, g);

            // the makers rise in
            float c = EaseOut((time - CreditAt) / CreditTime);
            credit.style.opacity = c * content;
            credit.style.translate = new Translate(0f, (1f - c) * 24f);

            UpdateSparks(dt, content);
        }

        void SetSkid(float amount)
        {
            skidLeft.style.width = skidRight.style.width = Length.Percent(50f * Mathf.Clamp01(amount));
            skidLeft.style.opacity = skidRight.style.opacity = Mathf.Clamp01(amount * 3f);
        }

        void Crash()
        {
            crashed = true;
            SoundBank.Play2D(SoundBank.Crunch, 0.55f);
            SoundBank.Play2D(SoundBank.Thud, 0.6f);
            // sparks out of the point of impact, mostly up and to the sides
            for (int i = 0; i < 22; i++)
            {
                float angle = UnityEngine.Random.Range(-170f, -10f) * Mathf.Deg2Rad;
                float speed = UnityEngine.Random.Range(380f, 1100f);
                var view = Element("opening-spark");
                view.pickingMode = PickingMode.Ignore;
                view.style.backgroundColor = UnityEngine.Random.value < 0.35f ? Color.white : Yellow;
                sparkBox.Add(view);
                sparks.Add(new Spark
                {
                    view = view,
                    position = new Vector2(UnityEngine.Random.Range(-10f, 10f), UnityEngine.Random.Range(-30f, 30f)),
                    velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
                    life = UnityEngine.Random.Range(0.35f, 0.75f),
                });
            }
        }

        void UpdateSparks(float dt, float content)
        {
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i];
                s.age += dt;
                if (s.age >= s.life)
                {
                    s.view.RemoveFromHierarchy();
                    sparks.RemoveAt(i);
                    continue;
                }
                s.velocity += new Vector2(0f, 1900f) * dt;
                s.velocity *= Mathf.Exp(-dt * 1.5f);
                s.position += s.velocity * dt;
                float k = 1f - s.age / s.life;
                // drawn as a short streak along its path
                float angle = Mathf.Atan2(s.velocity.y, s.velocity.x) * Mathf.Rad2Deg;
                s.view.style.translate = new Translate(s.position.x, s.position.y);
                s.view.style.rotate = new Rotate(new Angle(angle, AngleUnit.Degree));
                s.view.style.width = Mathf.Lerp(6f, 30f, Mathf.Clamp01(s.velocity.magnitude / 1100f));
                s.view.style.opacity = k * content;
            }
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
