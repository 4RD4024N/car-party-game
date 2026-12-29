using System.Collections.Generic;
using CarParty.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI.Loading
{
    /// <summary>Everyone in the match and how far their machine has loaded: a little car in the player's colour drives along a road
    /// to its finish, the share in figures beside the name, then "loaded" and, once they have pressed the key, "ready".</summary>
    public sealed class LoadingRoster : VisualElement
    {
        const float CatchUp = 5f;

        sealed class Row
        {
            public VisualElement root, road;
            public Label name, state;
            public Color color;
            public float shown, drawn = -1f;
            public bool ready, local;
            public int said = -2;
        }

        readonly Label count;
        readonly List<Row> rows = new();
        int restartToken = -1, saidReady = -1, saidOf = -1;
        float lastTime = -1f;

        public LoadingRoster()
        {
            AddToClassList("load-roster");
            pickingMode = PickingMode.Ignore;
            var head = new VisualElement { pickingMode = PickingMode.Ignore };
            head.AddToClassList("load-roster-head");
            var title = new Label { pickingMode = PickingMode.Ignore };
            title.AddToClassList("load-roster-title");
            head.Add(Loc.Bind(title, "ui.load.players"));
            count = new Label { pickingMode = PickingMode.Ignore };
            count.AddToClassList("load-roster-count");
            head.Add(count);
            Add(head);
        }

        public void Refresh(int token, IReadOnlyList<LoadingStage.Player> players)
        {
            float now = UiClock.Now;
            if (token != restartToken)
            {
                restartToken = token;
                foreach (var row in rows) row.shown = 0f;
                lastTime = -1f;
            }
            float dt = lastTime < 0f ? 0f : Mathf.Min(now - lastTime, 0.05f);
            lastTime = now;

            while (rows.Count < players.Count) rows.Add(MakeRow());
            EnableInClassList("load-roster--full", players.Count > 6);
            int allReady = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                bool used = i < players.Count;
                row.root.style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
                if (!used) continue;
                var p = players[i];
                float target = Mathf.Clamp01(p.progress);
                float rate = target >= 1f ? CatchUp * 2.5f : CatchUp;
                row.shown = Mathf.Max(row.shown, Mathf.Lerp(row.shown, target, 1f - Mathf.Exp(-dt * rate)));
                if (target >= 1f && target - row.shown < 0.003f) row.shown = 1f;
                // a bot is always ready: it says so once its machine is there
                bool ready = p.ready && target >= 1f;
                if (ready) allReady++;

                if (row.name.text != p.name) row.name.text = p.name;
                int say = ready ? 101 : Mathf.Min(100, Mathf.FloorToInt(row.shown * 100f));
                if (say != row.said)
                {
                    row.said = say;
                    row.state.text = say > 100 ? Loc.T("ui.load.state.ready") : say == 100 ? Loc.T("ui.load.state.loaded") : Loc.T("unit.percent", ("v", say));
                    row.root.EnableInClassList("load-row--ready", ready);
                }
                if (row.local != p.local) row.root.EnableInClassList("load-row--me", row.local = p.local);
                if (row.color != p.color || row.ready != ready || Mathf.Abs(row.drawn - row.shown) > 0.001f)
                {
                    (row.color, row.ready, row.drawn) = (p.color, ready, row.shown);
                    row.road.MarkDirtyRepaint();
                }
            }
            if (allReady == saidReady && players.Count == saidOf) return;
            (saidReady, saidOf) = (allReady, players.Count);
            count.text = Loc.T("ui.load.players.ready", ("a", allReady), ("b", players.Count));
        }

        Row MakeRow()
        {
            var row = new Row
            {
                root = new VisualElement { pickingMode = PickingMode.Ignore }, road = new VisualElement { pickingMode = PickingMode.Ignore },
                name = new Label { pickingMode = PickingMode.Ignore }, state = new Label { pickingMode = PickingMode.Ignore },
            };
            // player-typed
            row.name.enableRichText = false;
            row.root.AddToClassList("load-row");
            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.AddToClassList("load-row-top");
            row.name.AddToClassList("load-row-name");
            row.state.AddToClassList("load-row-state");
            top.Add(row.name);
            top.Add(row.state);
            row.road.AddToClassList("load-row-road");
            row.road.generateVisualContent += context => Draw(context, row);
            row.root.Add(top);
            row.root.Add(row.road);
            Add(row.root);
            return row;
        }

        static void Draw(MeshGenerationContext context, Row row)
        {
            var box = row.road.contentRect;
            if (box.width < 40f || box.height < 6f) return;
            var painter = context.painter2D;
            float middle = box.center.y, length = box.height * 1.7f;
            float from = box.x + length * 0.5f, to = box.xMax - length * 0.5f - 12f;
            float at = Mathf.Lerp(from, to, row.shown);
            var lane = new Rect(box.x, middle - 5f, box.width, 10f);
            LoadingArt.Rect(painter, lane, new Color(1f, 1f, 1f, 0.14f), 5f);
            // the dark colours are lifted, or their bar is lost on the plate
            var done = row.ready ? LoadingArt.ReadyGreen : Players.NetworkPlayer.Readable(row.color);
            LoadingArt.Rect(painter, new Rect(lane.x, lane.y, Mathf.Max(10f, at - lane.x), lane.height), done, 5f);
            // the finish: two columns of squares
            const float square = 5f;
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 2; x++)
                    LoadingArt.Rect(painter, new Rect(box.xMax - 11f + x * square, middle - 10f + y * square, square, square),
                        (x + y) % 2 == 0 ? Color.white : LoadingArt.Ink);
            LoadingArt.Car(painter, new Vector2(at, middle), 0f, length, row.color, row.ready, false);
        }
    }
}
