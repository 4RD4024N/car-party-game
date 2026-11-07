using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The sliding stone doors of the labyrinth's temple (<see cref="LabyrinthMode"/>, "Antik Tapınak") and the small
    /// things that move with them: the needles of the chambers' floor clocks, the braziers' flames.
    /// <para>
    /// Everything runs from the round's clock (the time the host set the round to end, replicated), so all eight regions
    /// and all machines show the same door set shut at the same moment with nothing else synced. There are two sets, and
    /// they are never shut together: a door is shut for <see cref="ShutTime"/> of every <see cref="Period"/> seconds, so
    /// no way is ever closed for long and no region is ever cut off.
    /// </para>
    /// <para>
    /// A closing slab never presses on a car: before each step it looks at the strip it is about to cover, and if a car
    /// (its footprint, on this machine, where its owner's physics runs) is in it, the slab waits there until the car has
    /// gone or the door's time to open comes. A slab whose pocket wall has been smashed with the horn is gone for good.
    /// </para>
    /// </summary>
    public class MazeTempleDoorRig : MonoBehaviour
    {
        /// <summary>
        /// The door cycle (s). The dial model's arcs (ArtSource/Maps/_build/MazeTempleDoor.py) are these same numbers at
        /// 20 degrees a second: change them together.
        /// </summary>
        public const float Period = 18f, ShutTime = 6f, WarnTime = 2f, SlideTime = 1.4f, FirstShut = 10f, SetStep = 9f;

        // The slab's half length, how far ahead of its edge it looks for a car, its half thickness with some air, and a
        // generous car's half footprint (across, along).
        const float SlabHalfLength = 3.6f, Guard = 0.7f, SlabHalfThickness = 0.45f, CarHalfWidth = 1.3f, CarHalfLength = 2.8f;
        const float NearCar = 12f, SoundReach = 32f, LightReach = 30f;
        const int MaxLights = 4;
        const float FlameLight = 26f;

        const int Open = 0, Warning = 1, Shutting = 2;

        class Door
        {
            public GameObject slab;
            public Rigidbody body;
            public Vector3 gate, toPocket;
            public int set, pocketWall;
            public float closed;
            public Renderer[] glows;
        }

        class Flame
        {
            public Transform model;
            public Light light;
            public Vector3 size, foot;
            public float seed;
        }

        readonly List<Door> doors = new();
        readonly List<Transform> needles = new();
        readonly List<Flame> flames = new();
        readonly int[] setState = new int[2];
        readonly bool[] setLanded = new bool[2];
        readonly Material[] glowMaterials = new Material[2];
        readonly Color[] glowColours = { new(1f, 0.32f, 0.08f), new(0.15f, 0.55f, 1f) };
        static readonly Color WarnColour = new(1f, 0.78f, 0.1f);

        LabyrinthMode mode;
        HashSet<int> brokenWalls;
        float travel = 7f;

        public void Configure(LabyrinthMode mode, HashSet<int> brokenWalls, float travel)
        {
            this.mode = mode;
            this.brokenWalls = brokenWalls;
            this.travel = travel;
            for (int i = 0; i < glowMaterials.Length; i++) glowMaterials[i] = ArenaKit.Glow(glowColours[i], 3f);
        }

        /// <summary>The glow material of a door set (shared by its strips; this rig animates it).</summary>
        public Material GlowOf(int set) => glowMaterials[set];

        /// <summary>
        /// A door: <paramref name="slab"/> stands open in its pocket (the wall <paramref name="pocketWall"/>), one cell
        /// along <paramref name="toPocket"/> from <paramref name="gate"/>, the slab's place when it has closed the doorway.
        /// </summary>
        public void AddDoor(GameObject slab, Vector3 gate, Vector3 toPocket, int set, int pocketWall, Renderer[] glows)
        {
            var body = slab.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            Fx.SurfaceLibrary.AttachToObject(slab); // its surfaces slide with it
            foreach (var glow in glows)
            {
                glow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                glow.enabled = false;
            }
            doors.Add(new Door { slab = slab, body = body, gate = gate, toPocket = toPocket.normalized, set = set, pocketWall = pocketWall, glows = glows });
        }

        public void AddNeedle(Transform needle)
        {
            Fx.SurfaceLibrary.AttachToObject(needle.gameObject);
            needles.Add(needle);
        }

        /// <summary>A flame standing on <paramref name="foot"/>, its light beside it (lit only near the camera).</summary>
        public void AddFlame(Transform model, Vector3 foot, Light light)
        {
            Fx.SurfaceLibrary.AttachToObject(model.gameObject);
            flames.Add(new Flame { model = model, foot = foot, size = model.localScale, light = light, seed = flames.Count * 7.31f });
        }

        /// <summary>A door set's place in its cycle (s since it began to close) at <paramref name="elapsed"/> into the round.</summary>
        static float Phase(int set, float elapsed)
        {
            float first = FirstShut + set * SetStep;
            if (elapsed < first) return Mathf.Max(Period - (first - elapsed), ShutTime + SlideTime + 0.01f); // nothing yet
            return Mathf.Repeat(elapsed - first, Period);
        }

        /// <summary>For the bots: this door set is shut, or about to be, or not open again yet: wait, do not drive at it.</summary>
        public bool SetBlocks(int set)
        {
            if (!mode || !mode.MazeTempleDoorClock(out float elapsed)) return false;
            float v = Phase(set, elapsed);
            return v < ShutTime + SlideTime * 0.7f || v >= Period - 1f;
        }

        void FixedUpdate()
        {
            if (!mode) return;
            bool running = mode.MazeTempleDoorClock(out float elapsed);
            float step = Time.fixedDeltaTime / SlideTime;
            for (int i = doors.Count - 1; i >= 0; i--)
            {
                var door = doors[i];
                if (!door.slab)
                {
                    doors.RemoveAt(i);
                    continue;
                }
                if (brokenWalls != null && brokenWalls.Contains(door.pocketWall))
                {
                    // Its pocket smashed open: the door has nowhere to hide, so it is gone, in every region alike.
                    foreach (var glow in door.glows)
                        if (glow) glow.gameObject.SetActive(false);
                    door.slab.SetActive(false);
                    Destroy(door.slab);
                    doors.RemoveAt(i);
                    continue;
                }
                float target = running && Phase(door.set, elapsed) < ShutTime ? 1f : 0f;
                if (Mathf.Approximately(door.closed, target)) continue;
                float next = Mathf.MoveTowards(door.closed, target, step);
                if (next > door.closed && CarInTheWay(door, next)) continue;
                door.closed = next;
                door.body.MovePosition(door.gate + door.toPocket * ((1f - next) * travel));
            }
        }

        // Is a car's footprint in the strip the slab's leading edge would sweep going to closed = next (and a guard ahead)?
        bool CarInTheWay(Door door, float next)
        {
            float edgeNow = (1f - door.closed) * travel - SlabHalfLength;
            float edgeNext = (1f - next) * travel - SlabHalfLength - Guard;
            float middle = (edgeNow + edgeNext) * 0.5f, halfAlong = (edgeNow - edgeNext) * 0.5f;
            var along = new Vector2(door.toPocket.x, door.toPocket.z);
            var across = new Vector2(-along.y, along.x);
            var strip = new Vector2(door.gate.x, door.gate.z) + along * middle;
            foreach (var player in NetworkPlayer.All)
            {
                if (!player || !player.IsInWorld) continue;
                Vector3 p = player.transform.position;
                var car = new Vector2(p.x, p.z);
                if ((car - strip).sqrMagnitude > NearCar * NearCar) continue;
                Vector3 f = player.transform.forward;
                var forward = new Vector2(f.x, f.z);
                forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector2.up;
                var side = new Vector2(forward.y, -forward.x);
                if (BoxesOverlap(strip, along, across, halfAlong, SlabHalfThickness, car, forward, side, CarHalfLength, CarHalfWidth)) return true;
            }
            return false;
        }

        // Two rectangles on the floor (centre, unit axes, half sizes), by the separating axes.
        static bool BoxesOverlap(Vector2 ca, Vector2 ax, Vector2 ay, float ahx, float ahy, Vector2 cb, Vector2 bx, Vector2 by, float bhx, float bhy)
        {
            Vector2 d = cb - ca;
            bool Apart(Vector2 axis)
            {
                float ra = ahx * Mathf.Abs(Vector2.Dot(ax, axis)) + ahy * Mathf.Abs(Vector2.Dot(ay, axis));
                float rb = bhx * Mathf.Abs(Vector2.Dot(bx, axis)) + bhy * Mathf.Abs(Vector2.Dot(by, axis));
                return Mathf.Abs(Vector2.Dot(d, axis)) > ra + rb;
            }
            return !(Apart(ax) || Apart(ay) || Apart(bx) || Apart(by));
        }

        void Update()
        {
            if (!mode) return;
            bool running = mode.MazeTempleDoorClock(out float elapsed);
            var cam = Camera.main;
            Vector3 eye = cam ? cam.transform.position : transform.position;

            for (int set = 0; set < setState.Length; set++)
            {
                float v = running ? Phase(set, elapsed) : ShutTime + SlideTime + 1f;
                int state = v < ShutTime + SlideTime ? Shutting : v >= Period - WarnTime ? Warning : Open;
                if (state != setState[set]) ChangeState(set, state, eye);
                if (state == Shutting && !setLanded[set] && v >= SlideTime && v < ShutTime)
                {
                    setLanded[set] = true;
                    PlayNear(set, eye, SoundBank.Bump, 0.9f);
                }
                // The glow: pulsing yellow in the warning, the set's own colour while it is shut, fading as it opens.
                if (state == Warning)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(elapsed * 16f);
                    ArenaKit.SetGlow(glowMaterials[set], WarnColour, 1.2f + 2.6f * pulse);
                }
                else if (state == Shutting)
                {
                    float fade = v >= ShutTime ? 1f - (v - ShutTime) / SlideTime : 1f;
                    ArenaKit.SetGlow(glowMaterials[set], glowColours[set], 3f * fade);
                }
            }

            // The clocks' needles: one turn is one door cycle, clockwise from north.
            var pose = Quaternion.Euler(0f, running ? Mathf.Repeat(elapsed, Period) / Period * 360f : 0f, 0f);
            foreach (var needle in needles)
                if (needle) needle.rotation = pose;

            UpdateFlames(eye);
        }

        void ChangeState(int set, int state, Vector3 eye)
        {
            setState[set] = state;
            setLanded[set] = false;
            bool show = state != Open;
            foreach (var door in doors)
            {
                if (door.set != set) continue;
                foreach (var glow in door.glows)
                    if (glow) glow.enabled = show;
            }
            if (state == Warning) PlayNear(set, eye, SoundBank.Ding, 0.45f);
            else if (state == Shutting) PlayNear(set, eye, SoundBank.Thunder, 0.3f);
        }

        // One sound for a whole door set: at its door nearest the camera, if any is near enough to hear.
        void PlayNear(int set, Vector3 eye, AudioClip clip, float volume)
        {
            Door best = null;
            float bestDistance = SoundReach * SoundReach;
            foreach (var door in doors)
            {
                if (door.set != set) continue;
                float d = (door.gate - eye).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = door;
                }
            }
            if (best != null) SoundBank.PlayAt(clip, best.gate + Vector3.up, volume);
        }

        void UpdateFlames(Vector3 eye)
        {
            float t = Time.time;
            int lit = 0;
            foreach (var flame in flames)
            {
                if (!flame.model) continue;
                float near = (flame.foot - eye).sqrMagnitude;
                if (near < LightReach * LightReach * 2f)
                {
                    float tall = 0.82f + 0.36f * Mathf.PerlinNoise(t * 4.2f + flame.seed, flame.seed);
                    float wide = 0.92f + 0.16f * Mathf.PerlinNoise(flame.seed, t * 3.1f + flame.seed);
                    Vector3 size = Vector3.Scale(flame.size, new Vector3(wide, tall, wide));
                    flame.model.localScale = size;
                    flame.model.position = flame.foot + Vector3.up * (size.y * 0.5f);
                    flame.model.rotation = Quaternion.Euler(0f, t * 55f + flame.seed * 40f, 0f);
                }
                if (!flame.light) continue;
                bool on = lit < MaxLights && near < LightReach * LightReach;
                if (flame.light.enabled != on) flame.light.enabled = on;
                if (!on) continue;
                lit++;
                flame.light.intensity = FlameLight * (0.8f + 0.4f * Mathf.PerlinNoise(t * 5.3f, flame.seed));
            }
        }

        void OnDestroy()
        {
            foreach (var material in glowMaterials)
                if (material) Destroy(material);
        }
    }
}
