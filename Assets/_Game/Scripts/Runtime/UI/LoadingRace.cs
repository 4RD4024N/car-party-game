using System.Collections.Generic;
using CarParty.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// The loading screen of a map change: a road with a lane for each player, their own car in it (a low-poly picture,
    /// <see cref="LoadingCarPortraits"/>) driving to the right as far as that player's machine has come with the
    /// loading. Every machine shows every player's progress (NetworkPlayer.LoadProgress), so whoever's computer is slow
    /// is the car left behind, on every screen. Name on the left of the lane, percent on the right.
    /// </summary>
    public class LoadingRace : VisualElement
    {
        public struct Racer
        {
            public string name;
            public Color color;
            public Texture car;
            public float progress; // 0 .. 1
            public bool local;
        }

        const float MaxLaneHeight = 70f;
        const float NameWidth = 190f, PercentWidth = 70f;
        const float CatchUp = 6f;    // how fast a car closes in on its reported progress (share of the gap per second)

        static readonly Color Asphalt = new(0.17f, 0.18f, 0.2f);
        static readonly Color Verge = new(0.24f, 0.42f, 0.2f);
        static readonly Color LineWhite = new(0.92f, 0.92f, 0.9f);
        static readonly Color LaneDash = new(0.92f, 0.92f, 0.9f, 0.55f);

        sealed class Lane
        {
            public VisualElement car;
            public Label name, percent;
            public float shown;
            public Texture image;
        }

        readonly List<Lane> lanes = new();
        readonly VisualElement road;
        float lastTime = -1f;

        public LoadingRace()
        {
            pickingMode = PickingMode.Ignore;
            road = new VisualElement { pickingMode = PickingMode.Ignore };
            road.style.position = Position.Absolute;
            road.generateVisualContent += DrawRoad;
            Add(road);
        }

        /// <summary>Starts every car from the line again (a new map change).</summary>
        public void Restart()
        {
            foreach (var lane in lanes) lane.shown = 0f;
            lastTime = -1f;
        }

        public void Refresh(IReadOnlyList<Racer> racers)
        {
            float now = Time.unscaledTime;
            float dt = lastTime < 0f ? 0f : Mathf.Min(now - lastTime, 0.1f);
            lastTime = now;

            while (lanes.Count < racers.Count) lanes.Add(NewLane());
            for (int i = 0; i < lanes.Count; i++)
            {
                bool used = i < racers.Count;
                lanes[i].car.style.display = lanes[i].name.style.display = lanes[i].percent.style.display =
                    used ? DisplayStyle.Flex : DisplayStyle.None;
            }

            var box = contentRect;
            int count = Mathf.Max(1, racers.Count);
            float laneHeight = Mathf.Min(MaxLaneHeight, box.height / count);
            float top = box.y + (box.height - laneHeight * count) * 0.5f;
            float roadLeft = box.x + NameWidth, roadRight = box.xMax - PercentWidth;
            road.style.left = roadLeft;
            road.style.top = top;
            road.style.width = Mathf.Max(0f, roadRight - roadLeft);
            road.style.height = laneHeight * count;
            road.userData = count;
            road.MarkDirtyRepaint();

            float carHeight = laneHeight * 0.86f, carWidth = carHeight * 2f;
            for (int i = 0; i < racers.Count; i++)
            {
                var racer = racers[i];
                var lane = lanes[i];
                float target = Mathf.Clamp01(racer.progress);
                // Smooth, never backwards (a new map change starts it over: Restart).
                // Quicker once loaded: in the half second the screen stays up, the car gets to the line.
                float rate = target >= 1f ? CatchUp * 2.5f : CatchUp;
                lane.shown = Mathf.Max(lane.shown, Mathf.Lerp(lane.shown, target, 1f - Mathf.Exp(-dt * rate)));
                if (target >= 1f && target - lane.shown < 0.004f) lane.shown = 1f;

                float laneTop = top + laneHeight * i;
                bool moving = lane.shown < 0.999f;
                float bob = moving ? Mathf.Sin(now * 14f + i * 1.7f) * laneHeight * 0.015f : 0f;
                float travel = Mathf.Max(0f, roadRight - roadLeft - carWidth);
                lane.car.style.left = roadLeft + travel * lane.shown;
                lane.car.style.top = laneTop + (laneHeight - carHeight) * 0.5f + bob;
                lane.car.style.width = carWidth;
                lane.car.style.height = carHeight;
                if (lane.image != racer.car)
                {
                    lane.image = racer.car;
                    lane.car.style.backgroundImage = racer.car is RenderTexture rt ? new StyleBackground(Background.FromRenderTexture(rt))
                        : racer.car is Texture2D t2 ? new StyleBackground(t2) : new StyleBackground(StyleKeyword.None);
                }

                lane.name.text = racer.name;
                lane.name.style.color = racer.color;
                lane.name.style.unityFontStyleAndWeight = racer.local ? FontStyle.Bold : FontStyle.Normal;
                lane.name.style.left = box.x;
                lane.name.style.top = laneTop;
                lane.name.style.width = NameWidth - 12f;
                lane.name.style.height = laneHeight;

                lane.percent.text = lane.shown >= 1f ? Loc.T("room.tag.ready") : Loc.T("unit.percent", ("v", Mathf.FloorToInt(lane.shown * 100f)));
                lane.percent.style.left = roadRight + 8f;
                lane.percent.style.top = laneTop;
                lane.percent.style.width = PercentWidth - 8f;
                lane.percent.style.height = laneHeight;
            }
        }

        Lane NewLane()
        {
            var lane = new Lane
            {
                car = new VisualElement { pickingMode = PickingMode.Ignore },
                name = new Label { pickingMode = PickingMode.Ignore },
                percent = new Label { pickingMode = PickingMode.Ignore },
            };
            lane.car.style.position = lane.name.style.position = lane.percent.style.position = Position.Absolute;
            lane.car.AddToClassList("loading-race-car");
            lane.name.AddToClassList("loading-race-name");
            lane.percent.AddToClassList("loading-race-percent");
            Add(lane.name);
            Add(lane.percent);
            Add(lane.car); // over the road
            return lane;
        }

        // Asphalt between two strips of verge, white edge lines, dashed lines between the lanes, the start line on the
        // left and a chequered finish on the right.
        void DrawRoad(MeshGenerationContext context)
        {
            var r = road.contentRect;
            if (r.width < 4f || r.height < 4f) return;
            int count = road.userData is int n ? Mathf.Max(1, n) : 1;
            var p = context.painter2D;
            float verge = Mathf.Min(10f, r.height * 0.08f);
            Rect(p, new Rect(r.x, r.y - verge, r.width, verge), Verge);
            Rect(p, new Rect(r.x, r.yMax, r.width, verge), Verge);
            Rect(p, r, Asphalt);
            Rect(p, new Rect(r.x, r.y, r.width, 3f), LineWhite);
            Rect(p, new Rect(r.x, r.yMax - 3f, r.width, 3f), LineWhite);

            float laneHeight = r.height / count;
            for (int i = 1; i < count; i++)
            {
                float y = r.y + laneHeight * i - 1f;
                for (float x = r.x + 10f; x < r.xMax - 30f; x += 46f) Rect(p, new Rect(x, y, 24f, 2f), LaneDash);
            }

            Rect(p, new Rect(r.x + 4f, r.y, 4f, r.height), LineWhite);
            float square = Mathf.Max(5f, Mathf.Min(10f, laneHeight / 4f));
            int rows = Mathf.CeilToInt(r.height / square);
            for (int row = 0; row < rows; row++)
            for (int col = 0; col < 2; col++)
            {
                float y = r.y + row * square;
                Rect(p, new Rect(r.xMax - square * (2 - col), y, square, Mathf.Min(square, r.yMax - y)),
                    (row + col) % 2 == 0 ? Color.white : new Color(0.08f, 0.08f, 0.09f));
            }
        }

        static void Rect(Painter2D p, Rect rect, Color colour)
        {
            if (rect.width <= 0f || rect.height <= 0f) return;
            p.fillColor = colour;
            p.BeginPath();
            p.MoveTo(new Vector2(rect.xMin, rect.yMin));
            p.LineTo(new Vector2(rect.xMax, rect.yMin));
            p.LineTo(new Vector2(rect.xMax, rect.yMax));
            p.LineTo(new Vector2(rect.xMin, rect.yMax));
            p.ClosePath();
            p.Fill();
        }
    }
}
