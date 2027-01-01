using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>TRON's arenas, each a <see cref="PartyMap"/> (ArtSource/Maps/_build/PartyTron.py). Positions are (x, z) from the middle.</summary>
    public partial class TronMode
    {
        static readonly System.Func<Map>[] Maps =
        {
            () => new Map("tron_sky", 4)
            {
                EdgeColor = new Color(0.25f, 0.85f, 1f), TipKey = "mode.tron.tip.sky",
                Grade = new ScreenGrade
                {
                    Temperature = -8f, Tint = 2f, Saturation = 6f, Contrast = 8f, Exposure = 0f, Vignette = 0.12f, Filter = new Color(0.96f, 0.99f, 1.03f),
                },
            },
            () => new StreetMap("tron_city", 4)
            {
                EdgeColor = new Color(1f, 0.22f, 0.75f), TipKey = "mode.tron.tip.city",
                Grade = new ScreenGrade
                {
                    Temperature = -6f, Tint = 5f, Saturation = 6f, Contrast = 8f, Exposure = 0f, Vignette = 0.14f, Filter = new Color(0.99f, 0.97f, 1.03f),
                },
            },
            () => new CalderaMap("tron_caldera", 0)
            {
                EdgeColor = new Color(1f, 0.5f, 0.1f), TipKey = "mode.tron.tip.caldera",
                Grade = new ScreenGrade
                {
                    Temperature = 6f, Tint = 3f, Saturation = 5f, Contrast = 8f, Exposure = 0f, Vignette = 0.14f, Filter = new Color(1.02f, 0.99f, 0.96f),
                },
            },
            () => new Map("tron_orbit", 6)
            {
                EdgeColor = new Color(0.45f, 0.75f, 1f), TipKey = "mode.tron.tip.orbit", Turns = new[] { 70f }, SpawnRing = 55f,
                Grade = new ScreenGrade
                {
                    Temperature = -4f, Tint = 2f, Saturation = 5f, Contrast = 10f, Exposure = 0f, Vignette = 0.14f, Filter = new Color(0.99f, 0.99f, 1.02f),
                },
            },
        };

        static int Arenas => Maps.Length;
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.tron." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        int lastArena = -1;
        [Tooltip("Always this arena (0 Gökyüzü Arenası, 1 Neon Şehir, 2 Volkan Kalderası, 3 Yörünge), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        Map map;
        int mapFor = -1;

        /// <summary>The arena of the current map choice, made once per choice</summary>
        Map Current
        {
            get
            {
                if (map == null || mapFor != Arena)
                {
                    map?.Dispose();
                    map = Maps[Arena]();
                    map.Mode = this;
                    mapFor = Arena;
                }
                return map;
            }
        }

        /// <summary>Host, before a round: another arena than last time</summary>
        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        /// <summary>
        /// One arena. Its prefab brings floor, things, light, and by the names of its points what the rules need (so the model and the maths are
        /// one table): <c>hit_r_&lt;radius&gt;</c> and <c>hit_b_&lt;half x&gt;_&lt;half z&gt;</c> are deadly shapes,
        /// <c>pod_&lt;ring&gt;_&lt;m/s&gt;_&lt;radius&gt;_&lt;degrees&gt;</c> deadly things that go round the middle (moved as <c>pod0, pod1..</c>),
        /// <c>way_&lt;name&gt;_&lt;m/s&gt;</c> the two ends of the run of something that only passes by.
        /// Hits are judged on the host from the cars' paths. The edge closes from <see cref="half"/> to <see cref="minHalf"/> on the shared clock.
        /// </summary>
        class Map
        {
            public TronMode Mode;
            /// <summary>Colour of the glowing deadly edge (it pulses to red while closing)</summary>
            public Color EdgeColor = Color.cyan;
            public ScreenGrade Grade;
            /// <summary>Loc key of a one-line hint added to the rules, or null</summary>
            public string TipKey;
            /// <summary>Starts: metres from the middle, and how far a car may be turned aside from facing in, the best first</summary>
            public float SpawnRing = 56f;
            public float[] Turns = { 35f, 30f, 40f, 25f, 45f, 50f, 55f, 20f, 15f };

            /// <summary>A nose this far off a thing has touched it; a car's middle; what bots keep clear</summary>
            const float NosePad = 0.6f, BodyPad = 0.9f, BotPad = 1.7f;
            const float SpawnLook = 60f, SpawnClear = 45f;
            const int SpawnPhases = 8;

            readonly string id;
            readonly int sides;
            readonly Vector2[] axes;
            protected PartyMap place;
            List<Shape> shapes;
            readonly List<Pod> pods = new();
            readonly List<Way> ways = new();
            readonly Dictionary<int, (float turn, float phase)> starts = new();
            int placedFrame = -1;

            /// <summary>sides: 4 or 6 for a straight-walled arena, 0 for a round one that shows its own edge</summary>
            public Map(string id, int sides)
            {
                this.id = id;
                this.sides = sides;
                axes = new Vector2[sides / 2];
                for (int i = 0; i < axes.Length; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    axes[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                }
            }

            public int Sides => sides;

            struct Shape
            {
                public bool round;
                public Vector2 at, half, right, ahead;

                public bool Holds(Vector2 p, float pad)
                {
                    Vector2 d = p - at;
                    if (round) return d.sqrMagnitude < (half.x + pad) * (half.x + pad);
                    return Mathf.Abs(Vector2.Dot(d, right)) < half.x + pad && Mathf.Abs(Vector2.Dot(d, ahead)) < half.y + pad;
                }

                public float Ray(Vector2 p, Vector2 d, float best)
                {
                    // already inside the bots' margin: only the ways further in are shut
                    float pad = Holds(p, BotPad) ? NosePad : BotPad;
                    Vector2 rel = p - at;
                    if (round)
                    {
                        float along = -Vector2.Dot(rel, d), reach = half.x + pad, off = rel.sqrMagnitude - along * along;
                        return along <= 0f || off >= reach * reach ? best : Mathf.Min(best, Mathf.Max(0f, along - Mathf.Sqrt(reach * reach - off)));
                    }
                    float near = 0f, far = best;
                    if (!Slab(Vector2.Dot(rel, right), Vector2.Dot(d, right), half.x + pad, ref near, ref far) ||
                        !Slab(Vector2.Dot(rel, ahead), Vector2.Dot(d, ahead), half.y + pad, ref near, ref far)) return best;
                    return Mathf.Min(best, near);
                }

                static bool Slab(float p, float d, float half, ref float near, ref float far)
                {
                    if (Mathf.Abs(d) < 1e-5f) return Mathf.Abs(p) <= half;
                    float a = (-half - p) / d, b = (half - p) / d;
                    near = Mathf.Max(near, Mathf.Min(a, b));
                    far = Mathf.Min(far, Mathf.Max(a, b));
                    return near <= far;
                }
            }

            sealed class Pod
            {
                public float ring, turn, size, phase;
                public Vector2 at;
                public Transform body;
            }

            sealed class Way
            {
                public Transform body;
                public Vector3 from, to;
                public float speed;
            }

            static float Number(string word) => float.Parse(word, CultureInfo.InvariantCulture);

            // from the prefab itself, so the starts and the rules are there whether the map stands or not
            void Read()
            {
                if (shapes != null) return;
                shapes = new List<Shape>();
                var prefab = Resources.Load<PartyMap>("PartyMaps/" + id);
                if (!prefab) return;
                foreach (var (name, at, yaw) in prefab.Named("hit_"))
                {
                    var word = name.Split('_');
                    float r = yaw * Mathf.Deg2Rad;
                    bool round = word[1] == "r";
                    shapes.Add(new Shape
                    {
                        round = round, at = new Vector2(at.x, at.z), half = new Vector2(Number(word[2]), round ? 0f : Number(word[3])),
                        right = new Vector2(Mathf.Cos(r), -Mathf.Sin(r)), ahead = new Vector2(Mathf.Sin(r), Mathf.Cos(r)),
                    });
                }
                foreach (var (name, _, _) in prefab.Named("pod_"))
                {
                    var word = name.Split('_');
                    float ring = Number(word[1]);
                    pods.Add(new Pod { ring = ring, turn = Number(word[2]) / ring, size = Number(word[3]), phase = Number(word[4]) * Mathf.Deg2Rad });
                }
            }

            public virtual void Build()
            {
                Read();
                Shader.SetGlobalVector(MiddleId, Mode.center);
                place = PartyMap.Load(id, Mode.root, Mode.center);
                placedFrame = -1;
                ways.Clear();
                if (!place) return;
                for (int i = 0; i < pods.Count; i++) pods[i].body = place.Moving("pod" + i);
                foreach (var ends in place.Named("way_").GroupBy(p => p.name))
                {
                    var word = ends.Key.Split('_');
                    ways.Add(new Way { body = place.Moving(word[1]), speed = Number(word[2]), from = ends.First().at, to = ends.Last().at });
                }
                Frame();
            }

            /// <summary>Every frame with the edge's half size now and how red it is: only for a round arena, the others get straight walls</summary>
            public virtual void ShowEdge(float edge, float warn) { }

            float Reach(Vector2 p)
            {
                if (sides == 0) return p.magnitude;
                float most = 0f;
                foreach (var axis in axes) most = Mathf.Max(most, Mathf.Abs(Vector2.Dot(p, axis)));
                return most;
            }

            /// <summary>Past the deadly edge of half size <paramref name="edge"/></summary>
            public bool PastEdge(Vector2 p, float edge) => Reach(p) > edge;
            /// <summary>Metres from p in to the edge (negative: past it)</summary>
            public float RoomToEdge(Vector2 p, float edge) => edge - Reach(p);

            /// <summary>Free distance along a ray (d normalised) to the edge, up to best</summary>
            public float RayToEdge(Vector2 p, Vector2 d, float edge, float best)
            {
                if (sides == 0)
                {
                    // where the ray leaves the circle; from past the edge it is the way back in, or 0 heading out
                    float along = Vector2.Dot(p, d), root = along * along - p.sqrMagnitude + edge * edge;
                    return Mathf.Min(best, root > 0f ? Mathf.Max(0f, Mathf.Sqrt(root) - along) : 0f);
                }
                foreach (var axis in axes)
                {
                    float at = Vector2.Dot(p, axis), along = Vector2.Dot(d, axis);
                    if (along > 1e-4f) best = Mathf.Min(best, (edge - at) / along);
                    else if (along < -1e-4f) best = Mathf.Min(best, (-edge - at) / along);
                }
                return best;
            }

            // the pods' places are worked out once a frame from the shared clock, for the models and the maths alike
            void PlacePods()
            {
                if (pods.Count == 0 || placedFrame == Time.frameCount) return;
                placedFrame = Time.frameCount;
                double now = Mode.Now;
                foreach (var pod in pods)
                {
                    float a = (float)((pod.phase + pod.turn * now) % (2.0 * System.Math.PI));
                    pod.at = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * pod.ring;
                }
            }

            static Shape Round(Pod pod) => new() { round = true, at = pod.at, half = new Vector2(pod.size, 0f) };

            /// <summary>The car's nose (or middle) in something deadly</summary>
            public bool HitsObstacle(Vector2 nose, Vector2 middle)
            {
                Read();
                foreach (var shape in shapes)
                    if (shape.Holds(nose, NosePad) || shape.Holds(middle, BodyPad)) return true;
                PlacePods();
                foreach (var pod in pods)
                    if (Round(pod) is var shape && (shape.Holds(nose, NosePad) || shape.Holds(middle, BodyPad))) return true;
                return false;
            }

            /// <summary>Free distance along a ray to the nearest deadly thing, up to best</summary>
            public float RayToObstacle(Vector2 p, Vector2 d, float best)
            {
                best = RayToShapes(p, d, best);
                PlacePods();
                foreach (var pod in pods) best = Round(pod).Ray(p, d, best);
                return best;
            }

            float RayToShapes(Vector2 p, Vector2 d, float best)
            {
                Read();
                foreach (var shape in shapes) best = shape.Ray(p, d, best);
                return best;
            }

            /// <summary>A ring of starts facing in, turned so that every car has the same aside and a long run clear of what stands on the floor</summary>
            public Pose SpawnPose(int rank, int count)
            {
                count = Mathf.Max(1, count);
                float ring = count == 1 ? 0f : SpawnRing;
                if (!starts.TryGetValue(count, out var start)) starts[count] = start = ClearStart(count, ring);
                Vector3 outward = Outward(rank, count, start.phase);
                return new Pose(Mode.center + outward * ring + Vector3.up * 0.6f, ArenaKit.Flat(Quaternion.Euler(0f, start.turn, 0f) * -outward));
            }

            (float turn, float phase) ClearStart(int count, float ring)
            {
                (float turn, float phase) pick = (Turns[0], 0f);
                float longest = -1f;
                foreach (float turn in Turns)
                    for (int step = 0; step < SpawnPhases; step++)
                    {
                        float phase = step / (float)SpawnPhases / count * Mathf.PI * 2f;
                        float run = SpawnLook;
                        for (int r = 0; r < count; r++)
                        {
                            Vector3 from = Outward(r, count, phase);
                            Vector3 heading = Quaternion.Euler(0f, turn, 0f) * -from;
                            run = Mathf.Min(run, RayToShapes(new Vector2(from.x, from.z) * ring, new Vector2(heading.x, heading.z), SpawnLook));
                        }
                        if (run <= longest + 0.01f) continue;
                        longest = run;
                        pick = (turn, phase);
                        if (longest >= SpawnClear) return pick;
                    }
                return pick;
            }

            static Vector3 Outward(int rank, int count, float phase)
            {
                float angle = rank / (float)count * Mathf.PI * 2f + phase;
                return new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            }

            /// <summary>Every frame while the map is shown</summary>
            public virtual void Frame()
            {
                PlacePods();
                foreach (var pod in pods)
                {
                    if (!pod.body) continue;
                    // its nose along its way
                    float heading = -Mathf.Atan2(pod.at.y, pod.at.x) * Mathf.Rad2Deg + (pod.turn > 0f ? 0f : 180f);
                    pod.body.SetLocalPositionAndRotation(new Vector3(pod.at.x, pod.body.localPosition.y, pod.at.y), Quaternion.Euler(0f, heading, 0f));
                }
                double now = Mode.Now;
                foreach (var way in ways)
                {
                    if (!way.body) continue;
                    float length = Vector3.Distance(way.from, way.to);
                    way.body.localPosition = Vector3.MoveTowards(way.from, way.to, (float)(now * way.speed % length));
                }
            }

            /// <summary>Frees what the map made outside <see cref="root"/></summary>
            public virtual void Dispose() { }
        }

        /// <summary>The street: rain over the camera</summary>
        sealed class StreetMap : Map
        {
            const float RainAbove = 16f, RainSpeed = 26f, RainAcross = 64f, RainRate = 900f;
            static Material look;
            Transform rain;

            public StreetMap(string id, int sides) : base(id, sides) { }

            public override void Build()
            {
                base.Build();
                if (!look) look = ArenaKit.Fade(new Color(0.72f, 0.82f, 1f, 0.16f));
                var go = new GameObject("Rain");
                go.transform.SetParent(Mode.root, false);
                go.transform.SetPositionAndRotation(Mode.center + Vector3.up * RainAbove, Quaternion.Euler(90f, 0f, 0f));
                var system = go.AddComponent<ParticleSystem>();
                var main = system.main;
                main.startLifetime = RainAbove / RainSpeed;
                main.startSpeed = new ParticleSystem.MinMaxCurve(RainSpeed - 2f, RainSpeed + 2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.03f);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = Mathf.CeilToInt(RainRate * RainAbove / RainSpeed * 1.5f);
                var emission = system.emission;
                emission.rateOverTime = RainRate;
                var shape = system.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(RainAcross, RainAcross, 1f);
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.03f;
                renderer.lengthScale = 1f;
                renderer.sharedMaterial = look;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                rain = go.transform;
            }

            public override void Frame()
            {
                base.Frame();
                var cam = Camera.main;
                if (!rain || !cam) return;
                Vector3 ahead = cam.transform.position + cam.transform.forward * 12f;
                rain.position = new Vector3(ahead.x, Mode.center.y + RainAbove, ahead.z);
            }
        }

        bool PastEdge(Vector2 p, float edge) => Current.PastEdge(p, edge);
        bool HitsObstacle(Vector2 nose, Vector2 middle) => Current.HitsObstacle(nose, middle);
        float RoomToEdge(Vector2 p, float edge) => Current.RoomToEdge(p, edge);
        float RayFree(Vector2 p, Vector2 d, float edge, float best) => Current.RayToObstacle(p, d, Current.RayToEdge(p, d, edge, best));
    }
}
