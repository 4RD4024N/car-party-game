using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI.Loading
{
    /// <summary>
    /// The match loading screen's picture: a little scene in the mode's own world where every player's car moves as far as
    /// that machine has loaded (cars close in on the sumo ring, find the maze's way out, run from the night hunt's creature...).
    /// A tick on a car when its player has pressed ENTER. The scene for each mode is in LoadingScenes.
    /// </summary>
    public sealed class LoadingStage : VisualElement
    {
        public struct Player
        {
            public string name;
            public Color color;
            public float progress;
            public bool ready, local;
        }

        /// <summary>One car in the scene: what it is, how far it has got (eased), and where the scene put it.</summary>
        public sealed class Token
        {
            public string name;
            public Color color;
            public float target, shown;
            public bool ready, local;
            public Vector2 at;
            public float angle, size = 1f, lift;
            public bool hidden;
            public Label label;
            public string labelText;
            public bool labelReady;
        }

        const float CatchUp = 5f;

        readonly List<Token> tokens = new();
        readonly VisualElement canvas;
        readonly VisualElement labels;
        LoadingScene scene;
        string sceneFor;
        float lastTime = -1f;
        int restartToken = -1, active;

        public IReadOnlyList<Token> Tokens => tokens;

        public LoadingStage()
        {
            AddToClassList("loading-stage");
            pickingMode = PickingMode.Ignore;
            canvas = new VisualElement { pickingMode = PickingMode.Ignore };
            canvas.AddToClassList("loading-stage-canvas");
            canvas.generateVisualContent += Draw;
            Add(canvas);
            labels = new VisualElement { pickingMode = PickingMode.Ignore };
            labels.AddToClassList("loading-stage-canvas");
            Add(labels);
        }

        /// <summary>Per frame while a match loads: the mode (its class name picks the scene), the map change it is for, everyone.</summary>
        public void Refresh(string mode, Color accent, int token, IReadOnlyList<Player> players)
        {
            if (sceneFor != mode || scene == null)
            {
                sceneFor = mode;
                scene = LoadingScenes.For(mode);
                scene.Accent = accent;
            }
            float now = Time.unscaledTime;
            if (token != restartToken)
            {
                restartToken = token;
                foreach (var t in tokens) t.shown = 0f;
                scene.Restart(token);
                lastTime = -1f;
            }
            float dt = lastTime < 0f ? 0f : Mathf.Min(now - lastTime, 0.05f);
            lastTime = now;

            active = players.Count;
            while (tokens.Count < players.Count)
            {
                var label = new Label { pickingMode = PickingMode.Ignore };
                label.AddToClassList("loading-stage-name");
                labels.Add(label);
                tokens.Add(new Token { label = label });
            }
            for (int i = 0; i < tokens.Count; i++)
            {
                var t = tokens[i];
                bool used = i < players.Count;
                t.label.style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
                if (!used) continue;
                var p = players[i];
                t.name = p.name;
                t.color = p.color;
                t.ready = p.ready;
                t.local = p.local;
                t.target = Mathf.Clamp01(p.progress);
                // quicker once loaded, so the car arrives cleanly
                float rate = t.target >= 1f ? CatchUp * 2.5f : CatchUp;
                t.shown = Mathf.Max(t.shown, Mathf.Lerp(t.shown, t.target, 1f - Mathf.Exp(-dt * rate)));
                if (t.target >= 1f && t.target - t.shown < 0.003f) t.shown = 1f;
            }

            var box = canvas.contentRect;
            if (box.width > 10f && box.height > 10f)
            {
                int count = players.Count;
                scene.Tick(box, now, dt, tokens, count);
                for (int i = 0; i < count; i++)
                {
                    var t = tokens[i];
                    scene.Place(box, now, i, count, t);
                    string text = t.ready ? "✓ " + t.name : t.name;
                    if (t.labelText != text)
                    {
                        t.labelText = text;
                        t.label.text = text;
                    }
                    if (t.labelReady != t.ready)
                    {
                        t.labelReady = t.ready;
                        t.label.EnableInClassList("loading-stage-name--ready", t.ready);
                    }
                    t.label.EnableInClassList("loading-stage-name--me", t.local);
                    t.label.style.display = t.hidden ? DisplayStyle.None : DisplayStyle.Flex;
                    // GPU translate, no layout pass per frame while a scene loads
                    float lift = LoadingArt.CarLength(box) * t.size * 0.75f + 14f + t.lift;
                    t.label.style.translate = new Translate(t.at.x - 90f, t.at.y - lift);
                }
            }
            canvas.MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            var box = canvas.contentRect;
            if (scene == null || box.width < 10f || box.height < 10f) return;
            var painter = context.painter2D;
            float now = Time.unscaledTime;
            scene.DrawBack(painter, box, now, tokens, active);
            for (int i = 0; i < active; i++)
                if (!tokens[i].hidden) scene.DrawCar(painter, box, now, tokens[i]);
            scene.DrawFront(painter, box, now, tokens, active);
        }
    }
}
