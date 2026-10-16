using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// The loading screen's spinner, in place of a ring: a round dirt track seen from above, grass in its middle, and
    /// ten cars running round it clockwise, kicking up a little dust. They go as the dots of an old Windows loader do:
    /// slowing as they climb to the top, speeding up on the way down - all by the same rule, each a fixed time behind
    /// the one ahead, so they bunch up at the top and spread out at the bottom without ever touching. Each breathes a
    /// little faster or slower around that rule (evening out over a lap), kept off the car ahead by a minimum gap.
    /// The track and the cars are pictures rendered from above (Resources/Loading, made by
    /// ArtSource/UI/_build/build_loading.py): each car a white paint layer tinted to its colour, its glass, tyres and
    /// lamps over it. No scene, camera or models, so it shows over anything, loading or not.
    /// Layers, bottom up: the track (this element), the dust, the cars (with their shadows).
    /// </summary>
    public class LoadingTrack : VisualElement
    {
        const int CarCount = 10;
        /// <summary>Angular speed (rad/s) at the top and at the bottom of the track.</summary>
        const float TopSpeed = 1.2f, BottomSpeed = 3.2f;
        /// <summary>Closest a car's centre comes to the one ahead's (rad along the track; a car is ~0.3 long).</summary>
        const float MinGap = 0.36f;

        // The pictures' measures, in metres (see the art brief, ArtSource/UI/LOADING_SCREEN_BLENDER_PROMPT.md).
        /// <summary>The track picture's side, and the radius of the line the cars run on.</summary>
        const float TrackImageMetres = 24.6f, TrackRadiusMetres = 10f;
        /// <summary>A car picture's long side (its short side is half that).</summary>
        const float CarImageMetres = 5f;
        /// <summary>The cars a little under the track's scale, so ten of them have room to bunch up at the top.</summary>
        const float CarScale = 0.7f;

        struct CarType
        {
            public string name;
            public float length, width; // metres
        }

        static readonly CarType[] Types =
        {
            new() { name = "sedan", length = 4.4f, width = 1.8f },
            new() { name = "hatch", length = 3.9f, width = 1.75f },
            new() { name = "pickup", length = 4.6f, width = 1.85f },
        };
        /// <summary>Which type each car is: a mix, no two alike side by side.</summary>
        static readonly int[] CarTypes = { 0, 1, 2, 1, 0, 2, 0, 1, 2, 0 };

        static readonly Color DustColor = new(0.78f, 0.66f, 0.48f);
        static readonly Color ShadowColor = new(0f, 0f, 0f, 0.38f);
        /// <summary>Cast down-right (the light comes from the top left), in track radii.</summary>
        static readonly Vector2 ShadowOffset = new(0.016f, 0.022f);
        static readonly Color[] Paints =
        {
            new(0.93f, 0.22f, 0.2f), new(0.2f, 0.52f, 0.95f), new(1f, 0.8f, 0.18f), new(0.25f, 0.8f, 0.4f), new(0.95f, 0.5f, 0.12f),
            new(0.62f, 0.32f, 0.9f), new(0.95f, 0.95f, 0.97f), new(0.15f, 0.8f, 0.85f), new(0.95f, 0.4f, 0.7f), new(0.3f, 0.32f, 0.36f),
        };

        static Texture2D trackImage;
        static Texture2D[] paintImages, detailImages;

        struct Car
        {
            public float angle;       // from the top, clockwise (rad), unwrapped
            public int type;
            public float breathRate, breathPhase;
            public float dustDue;
        }

        struct Dust
        {
            public Vector2 position, velocity; // in track radii, from the centre
            public float age, life, size;
        }

        readonly Car[] cars = new Car[CarCount];
        readonly List<Dust> dust = new();
        readonly VisualElement dustLayer, carLayer;
        IVisualElementScheduledItem tick;
        float lastTime = -1f, clock;
        System.Random random = new(1979);

        public LoadingTrack()
        {
            pickingMode = PickingMode.Ignore;
            LoadImages();
            generateVisualContent += DrawTrack;
            dustLayer = Layer(DrawDust);
            carLayer = Layer(DrawCars);
            Place();
            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                lastTime = -1f;
                tick ??= schedule.Execute(Step).Every(16);
                tick.Resume();
            });
            RegisterCallback<DetachFromPanelEvent>(_ => tick?.Pause());
        }

        VisualElement Layer(System.Action<MeshGenerationContext> draw)
        {
            var layer = new VisualElement { pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            layer.style.left = layer.style.top = layer.style.right = layer.style.bottom = 0f;
            layer.generateVisualContent += draw;
            Add(layer);
            return layer;
        }

        static void LoadImages()
        {
            if (trackImage) return;
            trackImage = Resources.Load<Texture2D>("Loading/loading_track");
            paintImages = new Texture2D[Types.Length];
            detailImages = new Texture2D[Types.Length];
            for (int t = 0; t < Types.Length; t++)
            {
                paintImages[t] = Resources.Load<Texture2D>($"Loading/loading_car_{Types[t].name}_paint");
                detailImages[t] = Resources.Load<Texture2D>($"Loading/loading_car_{Types[t].name}_detail");
            }
        }

        float Next() => (float)random.NextDouble();

        static float SpeedAt(float angle) => TopSpeed + (BottomSpeed - TopSpeed) * (1f - Mathf.Cos(angle)) * 0.5f;

        /// <summary>A car's length along the track, in track radii.</summary>
        static float Length(in Car car) => Types[car.type].length / TrackRadiusMetres * CarScale;

        /// <summary>The cars a lap's tenth apart in time: car 0 at the top, each one behind it where it was then.</summary>
        void Place()
        {
            // One lap's time by the speed rule, then each car stepped back along it by its share.
            const int Steps = 2000;
            float lap = 0f, step = Mathf.PI * 2f / Steps;
            for (int i = 0; i < Steps; i++) lap += step / SpeedAt((i + 0.5f) * step);
            for (int c = 0; c < CarCount; c++)
            {
                float behind = lap * c / CarCount, angle = 0f;
                for (float t = 0f; t < behind; t += 0.002f) angle -= SpeedAt(angle) * 0.002f;
                cars[c] = new Car
                {
                    angle = angle, type = CarTypes[c % CarTypes.Length],
                    breathRate = 0.35f + 0.5f * Next(), breathPhase = Next() * 6.3f,
                };
            }
        }

        void Step()
        {
            // Only while it is seen (a hidden panel lays it out to nothing).
            if (contentRect.width < 2f || contentRect.height < 2f)
            {
                lastTime = -1f;
                return;
            }
            float now = Time.realtimeSinceStartup;
            float dt = lastTime < 0f ? 0f : Mathf.Min(now - lastTime, 0.05f);
            lastTime = now;
            clock += dt;

            for (int c = 0; c < CarCount; c++)
            {
                ref var car = ref cars[c];
                // A touch quicker or slower now and then; it evens out over a lap (a sine's mean is nothing).
                float breath = 1f + 0.06f * Mathf.Sin(clock * car.breathRate + car.breathPhase);
                float speed = SpeedAt(car.angle) * breath;
                float next = car.angle + speed * dt;
                // Never into the car ahead (car c - 1, or the last one a lap on for the first).
                float ahead = c > 0 ? cars[c - 1].angle : cars[CarCount - 1].angle + Mathf.PI * 2f;
                car.angle = Mathf.Min(next, ahead - MinGap);
                EmitDust(ref car, speed, dt);
            }
            // Keep the numbers small: the whole field a lap back once the first car has done one.
            if (cars[0].angle > Mathf.PI * 2f)
                for (int c = 0; c < CarCount; c++) cars[c].angle -= Mathf.PI * 2f;

            for (int i = dust.Count - 1; i >= 0; i--)
            {
                var d = dust[i];
                d.age += dt;
                if (d.age >= d.life) { dust.RemoveAt(i); continue; }
                d.position += d.velocity * dt;
                d.velocity *= Mathf.Exp(-dt * 2.5f);
                dust[i] = d;
            }
            dustLayer.MarkDirtyRepaint();
            carLayer.MarkDirtyRepaint();
        }

        /// <summary>A little dust off the rear tyres: more the faster the car goes.</summary>
        void EmitDust(ref Car car, float speed, float dt)
        {
            car.dustDue += dt * (2f + speed * 5f);
            if (dust.Count > 320) car.dustDue = 0f;
            float length = Length(car), width = Types[car.type].width / TrackRadiusMetres * CarScale;
            while (car.dustDue >= 1f)
            {
                car.dustDue -= 1f;
                Frame(car.angle, out Vector2 at, out Vector2 forward, out Vector2 right);
                float side = Next() < 0.5f ? -1f : 1f;
                Vector2 rear = at - forward * (length * 0.42f) + right * (side * width * 0.4f);
                dust.Add(new Dust
                {
                    position = rear,
                    velocity = -forward * (0.04f + 0.05f * speed * Next()) + new Vector2(Next() - 0.5f, Next() - 0.5f) * 0.08f,
                    life = 0.55f + 0.6f * Next(),
                    size = 0.04f + 0.03f * Next(),
                });
            }
        }

        /// <summary>A point on the track's centre line and its directions (clockwise on screen; y down), in radii.</summary>
        static void Frame(float angle, out Vector2 at, out Vector2 forward, out Vector2 right)
        {
            at = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
            forward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            right = new Vector2(-forward.y, forward.x);
        }

        // ================= Drawing =================

        /// <summary>The track picture as big as the box allows, centred; its centre line's radius in pixels.</summary>
        float Scale(out Vector2 centre)
        {
            var rect = contentRect;
            centre = rect.center;
            return Mathf.Min(rect.width, rect.height) * TrackRadiusMetres / TrackImageMetres;
        }

        void DrawTrack(MeshGenerationContext context)
        {
            float r = Scale(out Vector2 centre);
            if (r < 1f || !trackImage) return;
            float half = r * TrackImageMetres / TrackRadiusMetres * 0.5f;
            Quad(context, trackImage, Color.white, centre, new Vector2(half, 0f), new Vector2(0f, half));
        }

        void DrawDust(MeshGenerationContext context)
        {
            float r = Scale(out Vector2 centre);
            if (r < 1f) return;
            var p = context.painter2D;
            // Puffs growing and fading.
            foreach (var d in dust)
            {
                float k = d.age / d.life;
                float alpha = 0.28f * (k < 0.15f ? k / 0.15f : 1f - (k - 0.15f) / 0.85f);
                Disc(p, centre + d.position * r, d.size * (1f + 2.2f * k) * r, new Color(DustColor.r, DustColor.g, DustColor.b, alpha));
            }
        }

        void DrawCars(MeshGenerationContext context)
        {
            float r = Scale(out Vector2 centre);
            if (r < 1f) return;
            // Every shadow first, so none falls on a car.
            for (int c = CarCount - 1; c >= 0; c--) DrawCar(context, cars[c], centre, r, -1, ShadowOffset * r);
            for (int c = CarCount - 1; c >= 0; c--) DrawCar(context, cars[c], centre, r, c, Vector2.zero);
        }

        /// <summary>
        /// A car's two pictures on the track, its nose (the pictures' right) along the way it goes. Its shadow when
        /// <paramref name="paint"/> is negative: both pictures in see-through black, shifted by <paramref name="offset"/>.
        /// </summary>
        static void DrawCar(MeshGenerationContext context, in Car car, Vector2 centre, float r, int paint, Vector2 offset)
        {
            Frame(car.angle, out Vector2 at, out Vector2 forward, out Vector2 right);
            float halfLength = CarImageMetres / TrackRadiusMetres * CarScale * 0.5f * r;
            Vector2 middle = centre + at * r + offset;
            // The picture's top is the car's left.
            Vector2 across = right * (halfLength * 0.5f), along = forward * halfLength;
            Color tint = paint < 0 ? ShadowColor : Paints[paint % Paints.Length];
            Quad(context, paintImages[car.type], tint, middle, along, across);
            Quad(context, detailImages[car.type], paint < 0 ? ShadowColor : Color.white, middle, along, across);
        }

        /// <summary>
        /// A picture drawn as a quad round <paramref name="middle"/>: its right edge <paramref name="halfRight"/> out,
        /// its bottom edge <paramref name="halfDown"/> out, tinted (multiplied) by <paramref name="tint"/>.
        /// </summary>
        static void Quad(MeshGenerationContext context, Texture2D image, Color tint, Vector2 middle, Vector2 halfRight, Vector2 halfDown)
        {
            if (!image) return;
            var mesh = context.Allocate(4, 6, image);
            Color32 tint32 = tint;
            void Corner(float x, float y) => mesh.SetNextVertex(new Vertex
            {
                position = (Vector3)(middle + halfRight * x + halfDown * y) + Vector3.forward * Vertex.nearZ,
                tint = tint32,
                uv = new Vector2((x + 1f) * 0.5f, (1f - y) * 0.5f),
            });
            // Top left, top right, bottom right, bottom left: clockwise on screen.
            Corner(-1f, -1f); Corner(1f, -1f); Corner(1f, 1f); Corner(-1f, 1f);
            mesh.SetAllIndices(new ushort[] { 0, 1, 2, 0, 2, 3 });
        }

        static void Disc(Painter2D p, Vector2 centre, float radius, Color colour)
        {
            if (radius <= 0.1f || colour.a <= 0.003f) return;
            p.fillColor = colour;
            p.BeginPath();
            p.Arc(centre, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
            p.Fill();
        }
    }
}
