using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>Car bowling's alley (built in code on every machine), its loose pins, the let-go glide and the lane camera</summary>
    public partial class BowlingMode
    {
        static readonly Color LaneWood = new(0.86f, 0.62f, 0.36f);
        static readonly Color ApproachWood = new(0.93f, 0.74f, 0.48f);
        static readonly Color DotWood = new(0.42f, 0.24f, 0.12f);
        static readonly Color Gutter = new(0.36f, 0.4f, 0.48f);
        static readonly Color Divider = new(0.16f, 0.26f, 0.72f);
        static readonly Color Cap = new(0.95f, 0.95f, 0.93f);
        static readonly Color PitBlack = new(0.1f, 0.1f, 0.13f);
        static readonly Color Masking = new(0.2f, 0.12f, 0.42f);
        static readonly Color Apron = new(0.62f, 0.6f, 0.68f);
        static readonly Color FoulYellow = new(1f, 0.8f, 0.1f);
        static readonly Color PinWhite = new(0.96f, 0.95f, 0.91f);
        static readonly Color PinRed = new(0.86f, 0.12f, 0.16f);
        static readonly Color BallBlue = new(0.12f, 0.3f, 0.86f);
        static readonly Color NeonPink = new(1f, 0.3f, 0.75f);
        static readonly Color NeonCyan = new(0.25f, 0.9f, 1f);

        const float PinHeight = 2.63f, PinMass = 25f, DividerHeight = 1.2f, DeckWallHeight = 3.2f;
        const float AlleyHalf = Lanes * LanePitch * 0.5f;

        Transform root;
        readonly List<Mesh> made = new();
        readonly List<Material> glows = new();
        Material foulGlow;
        readonly Rigidbody[] pins = new Rigidbody[Lanes * PinCount];
        Mesh pinMesh, pinMeshFar;
        int rackedKey = -1;

        protected override bool BuildsMap => true;

        protected override void BuildMap()
        {
            root = ArenaKit.Root("BowlingAlley");
            var registry = Surfaces.DriveSurfaces.Registry;
            void Ground(GameObject go, string surface)
            {
                var found = registry ? registry.Find(surface) : null;
                if (found) Surfaces.DriveSurfaceTag.Set(go, found);
                else Debug.LogError($"[Bowling] No drive surface named {surface}.");
            }

            const float slab = 3f;
            float laneLength = LaneEnd;
            // the approach: one wooden floor across every lane, run-up to the foul line
            Ground(ArenaKit.Box(root, "Approach", W(0f, -slab * 0.5f, ApproachStart * 0.5f), new Vector3(AlleyHalf * 2f, slab, -ApproachStart), ApproachWood), "Wood");
            for (int lane = 0; lane < Lanes; lane++)
            {
                float x = LaneX(lane);
                Ground(ArenaKit.Box(root, "Lane", W(x, -slab * 0.5f, laneLength * 0.5f), new Vector3(LaneHalf * 2f, slab, laneLength), LaneWood), "Wood");
                foreach (float side in new[] { -1f, 1f })
                {
                    float gx = x + side * (LaneHalf + GutterWidth * 0.5f);
                    float top = -GutterDepth;
                    Ground(ArenaKit.Box(root, "Gutter", W(gx, top - (slab - GutterDepth) * 0.5f, laneLength * 0.5f), new Vector3(GutterWidth, slab - GutterDepth, laneLength), Gutter), "Metal");
                }
            }
            // the pit behind the pins, its cushion and the walls between lanes (tall round the pins, so they stay in their own lane)
            Ground(ArenaKit.Box(root, "Pit", W(0f, -PitDepth - 1f, (LaneEnd + PitEnd) * 0.5f), new Vector3(AlleyHalf * 2f, 2f, PitEnd - LaneEnd), PitBlack), "Concrete");
            ArenaKit.Box(root, "PitFront", W(0f, -(PitDepth + slab) * 0.5f, LaneEnd + 0.25f), new Vector3(AlleyHalf * 2f, PitDepth - slab, 0.5f), PitBlack);
            ArenaKit.Box(root, "Cushion", W(0f, (DeckWallHeight * 2f - PitDepth) * 0.5f, PitEnd + 1f), new Vector3(AlleyHalf * 2f + 2.2f, DeckWallHeight * 2f + PitDepth, 2f), PitBlack);
            for (int k = 0; k <= Lanes; k++)
            {
                float x = (k - Lanes * 0.5f) * LanePitch;
                bool outer = k == 0 || k == Lanes;
                float width = LanePitch - 2f * (LaneHalf + GutterWidth);
                float low = outer ? DeckWallHeight : DividerHeight;
                Wall(W(x, -slab, (ApproachStart + 28f) * 0.5f), new Vector3(width, slab + low, 28f - ApproachStart));
                Wall(W(x, -PitDepth, (28f + PitEnd) * 0.5f), new Vector3(width, PitDepth + DeckWallHeight, PitEnd - 28f));
            }
            Wall(W(0f, -slab, ApproachStart - 0.5f), new Vector3(AlleyHalf * 2f + 1.1f, slab + DividerHeight, 1f));

            // apron round the alley, so it stands on something
            foreach (float side in new[] { -1f, 1f })
                Ground(ArenaKit.Box(root, "Apron", W(side * (AlleyHalf + 14f), -slab * 0.5f - 0.05f, (ApproachStart + PitEnd) * 0.5f - 4f),
                    new Vector3(26f, slab, PitEnd - ApproachStart + 22f), Apron), "Concrete");
            Ground(ArenaKit.Box(root, "ApronBack", W(0f, -slab * 0.5f - 0.05f, ApproachStart - 8.5f), new Vector3(AlleyHalf * 2f + 2.2f, slab, 15f), Apron), "Concrete");
            ArenaKit.Box(root, "Skirt", W(0f, -slab - 3f, (ApproachStart + PitEnd) * 0.5f - 4f), new Vector3(AlleyHalf * 2f + 54f, 6f, PitEnd - ApproachStart + 20f), Masking, collider: false);

            // the masking unit over the pit, a lane number over every lane
            float maskZ = LaneEnd + (PitEnd - LaneEnd) * 0.5f + 1f;
            ArenaKit.Box(root, "MaskingUnit", W(0f, 9f, maskZ), new Vector3(AlleyHalf * 2f + 2.2f, 5f, PitEnd - LaneEnd + 2f), Masking, collider: false);
            for (int lane = 0; lane < Lanes; lane++)
            {
                var label = ArenaKit.Label(root, "LaneNumber", W(LaneX(lane), 9.2f, LaneEnd - 0.06f), Quaternion.identity, (lane + 1).ToString(), 0.42f, Cap);
                label.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            Neon(W(0f, 6.4f, LaneEnd - 0.1f), new Vector3(AlleyHalf * 2f, 0.25f, 0.2f), NeonPink);
            Neon(W(0f, 11.6f, LaneEnd - 0.1f), new Vector3(AlleyHalf * 2f, 0.25f, 0.2f), NeonCyan);

            // markings: foul line, the approach dots, the arrows, a spot under every pin
            var flat = new FlatMarks();
            flat.Add(FoulYellow, W(0f, 0.02f, 0f), AlleyHalf * 2f, 0.5f);
            for (int lane = 0; lane < Lanes; lane++)
            {
                float x = LaneX(lane);
                for (int j = -2; j <= 2; j++)
                {
                    flat.Add(DotWood, W(x + j * 1.2f, 0.02f, -4f), 0.35f, 0.35f, 45f);
                    flat.Add(DotWood, W(x + j * 1.2f, 0.02f, -14f), 0.35f, 0.35f, 45f);
                }
                for (int j = -3; j <= 3; j++)
                {
                    float ax = x + j * 0.9f, az = 14f + Mathf.Abs(j) * 1.1f;
                    flat.Add(DotWood, W(ax - 0.12f, 0.02f, az), 0.22f, 0.9f, 25f);
                    flat.Add(DotWood, W(ax + 0.12f, 0.02f, az), 0.22f, 0.9f, -25f);
                }
                for (int i = 0; i < PinCount; i++)
                {
                    var spot = PinSpot(i);
                    flat.Add(DotWood, W(x + spot.x, 0.02f, spot.y), 0.5f, 0.5f, 45f);
                }
            }
            flat.Build(root);

            foulGlow = ArenaKit.Glow(new Color(FoulYellow.r, FoulYellow.g, FoulYellow.b, 0.5f), 2f);
            glows.Add(foulGlow);
            var foul = ArenaKit.Box(root, "FoulGlow", W(0f, 0.05f, 0f), new Vector3(AlleyHalf * 2f, 0.06f, 0.8f), FoulYellow, collider: false);
            Quiet(foul).sharedMaterial = foulGlow;

            BuildPinMeshes();
            // landmarks: a giant pin and a giant ball either side
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (AlleyHalf + 14f);
                ArenaKit.Box(root, "Plinth", W(x, 1f, 34f), new Vector3(12f, 2f, 12f), Divider, collider: true);
                var giant = new GameObject("GiantPin");
                giant.transform.SetParent(root, false);
                giant.transform.SetPositionAndRotation(W(x, 2f, 34f), Quaternion.identity);
                giant.transform.localScale = Vector3.one * 5f;
                giant.AddComponent<MeshFilter>().sharedMesh = pinMesh;
                giant.AddComponent<MeshRenderer>().sharedMaterials = new[] { ArenaKit.Lit(PinWhite), ArenaKit.Lit(PinRed) };

                ArenaKit.Box(root, "Plinth", W(x, 1f, -30f), new Vector3(12f, 2f, 12f), Divider, collider: true);
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ball.name = "GiantBall";
                ball.transform.SetParent(root, false);
                ball.transform.SetPositionAndRotation(W(x, 6.5f, -30f), Quaternion.Euler(0f, side * 30f, 20f));
                ball.transform.localScale = Vector3.one * 9f;
                ball.GetComponent<Renderer>().sharedMaterial = ArenaKit.Lit(BallBlue);
                Destroy(ball.GetComponent<Collider>());
                foreach (var hole in new[] { new Vector2(-0.9f, 0.6f), new Vector2(0.9f, 0.6f), new Vector2(0f, -1f) })
                {
                    Vector3 normal = ball.transform.rotation * new Vector3(hole.x, hole.y + 1.5f, -4f).normalized;
                    var h = ArenaKit.Cylinder(root, "FingerHole", ball.transform.position + normal * 4.42f, 0.9f, 0.3f, PitBlack);
                    h.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal);
                }
            }

            ArenaMerge.Shapes(root, made, r => r.name is "FoulGlow" or "FlatMarks" or "LaneNumber" or "Neon" or "GiantPin", "BowlingMerged");
            BuildPins();
            rackedKey = -1;
        }

        void Wall(Vector3 foot, Vector3 size)
        {
            ArenaKit.Box(root, "Divider", foot + Vector3.up * size.y * 0.5f, size, Divider);
            ArenaKit.Box(root, "DividerCap", foot + Vector3.up * (size.y + 0.06f), new Vector3(size.x + 0.1f, 0.12f, size.z + 0.1f), Cap, collider: false);
        }

        void Neon(Vector3 middle, Vector3 size, Color color)
        {
            var glow = ArenaKit.Glow(new Color(color.r, color.g, color.b, 0.9f), 2.2f);
            glows.Add(glow);
            Quiet(ArenaKit.Box(root, "Neon", middle, size, color, collider: false)).sharedMaterial = glow;
        }

        static Renderer Quiet(GameObject shape)
        {
            var renderer = shape.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        // the pin: a turned shape, white with two red neck bands; a plainer one for far away

        void BuildPinMeshes()
        {
            var profile = new List<Vector2>
            {
                new(0.3f, 0f), new(0.42f, 0.12f), new(0.55f, 0.45f), new(0.6f, 0.75f), new(0.55f, 1.05f), new(0.42f, 1.3f),
                new(0.31f, 1.5f), new(0.28f, 1.6f), new(0.27f, 1.7f), new(0.28f, 1.8f), new(0.31f, 1.95f), new(0.33f, 2.15f),
                new(0.3f, 2.35f), new(0.22f, 2.52f), new(0.1f, 2.61f), new(0f, PinHeight),
            };
            var stripes = new List<Vector2> { new(1.52f, 1.58f), new(1.72f, 1.78f) };
            pinMesh = ArenaMerge.Lathe(profile, 18, stripes, "BowlingPin");
            pinMeshFar = ArenaMerge.Lathe(profile, 8, stripes, "BowlingPinFar");
            made.Add(pinMesh);
            made.Add(pinMeshFar);
        }

        void BuildPins()
        {
            var materials = new[] { ArenaKit.Lit(PinWhite), ArenaKit.Lit(PinRed) };
            for (int lane = 0; lane < Lanes; lane++)
                for (int i = 0; i < PinCount; i++)
                {
                    var go = new GameObject("Pin");
                    go.transform.SetParent(root, false);
                    go.transform.SetPositionAndRotation(PinHome(lane, i), Quaternion.identity);
                    var near = Part(go.transform, "Near", pinMesh, materials, ShadowCastingMode.On);
                    var far = Part(go.transform, "Far", pinMeshFar, materials, ShadowCastingMode.Off);
                    var lods = go.AddComponent<LODGroup>();
                    lods.SetLODs(new[] { new LOD(0.06f, new[] { near }), new LOD(0.012f, new[] { far }) });
                    lods.RecalculateBounds();

                    var capsule = go.AddComponent<CapsuleCollider>();
                    capsule.radius = 0.5f;
                    capsule.height = PinHeight;
                    capsule.center = new Vector3(0f, PinHeight * 0.5f, 0f);
                    var foot = go.AddComponent<BoxCollider>();
                    foot.size = new Vector3(0.6f, 0.2f, 0.6f);
                    foot.center = new Vector3(0f, 0.1f, 0f);
                    var body = go.AddComponent<Rigidbody>();
                    body.mass = PinMass;
                    body.linearDamping = 0.15f;
                    body.angularDamping = 0.6f;
                    body.interpolation = RigidbodyInterpolation.Interpolate;
                    body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                    body.centerOfMass = new Vector3(0f, 0.95f, 0f);
                    body.sleepThreshold = 0.05f;
                    Impact.ImpactSurfaceTag.Set(go, Impact.ImpactSurface.Wood);
                    go.AddComponent<PinClatter>();
                    pins[lane * PinCount + i] = body;
                    body.Sleep();
                }
        }

        static Renderer Part(Transform parent, string name, Mesh mesh, Material[] materials, ShadowCastingMode shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = shadows;
            return renderer;
        }

        Vector3 PinHome(int lane, int i)
        {
            var spot = PinSpot(i);
            return W(LaneX(lane) + spot.x, 0f, spot.y);
        }

        protected override void ClearMap()
        {
            foreach (var m in made)
                if (m) Destroy(m);
            made.Clear();
            foreach (var g in glows)
                if (g) Destroy(g);
            glows.Clear();
            foulGlow = null;
            for (int i = 0; i < pins.Length; i++) pins[i] = null;
            pinMesh = pinMeshFar = null;
            if (root) Destroy(root.gameObject);
            root = null;
            rackedKey = -1;
        }

        /// <summary>Every lane's pins put back as the cells say: the standing ones upright on their spots, the knocked ones swept away</summary>
        void Rack(PartyModeNet net)
        {
            for (int lane = 0; lane < Lanes; lane++)
            {
                int slot = net.Cell(LaneCell + lane) - 1;
                int mask = slot >= 0 ? RackOf(net, slot) : AllPins;
                for (int i = 0; i < PinCount; i++)
                {
                    var body = pins[lane * PinCount + i];
                    if (!body) continue;
                    bool stands = (mask & (1 << i)) != 0;
                    body.gameObject.SetActive(stands);
                    if (!stands) continue;
                    var home = PinHome(lane, i);
                    body.transform.SetPositionAndRotation(home, Quaternion.identity);
                    body.position = home;
                    body.rotation = Quaternion.identity;
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                    body.Sleep();
                }
            }
        }

        bool PinStanding(int lane, int i)
        {
            var body = pins[lane * PinCount + i];
            if (!body || !body.gameObject.activeSelf) return false;
            var home = PinHome(lane, i);
            Vector3 at = body.position;
            Vector2 moved = new(at.x - home.x, at.z - home.z);
            return Vector3.Dot(body.transform.up, Vector3.up) > 0.75f && moved.magnitude < 1.2f && at.y > home.y - 0.5f;
        }

        /// <summary>The lane's pins still standing as this machine sees them</summary>
        int StandingMask(int lane)
        {
            if (lane < 0 || lane >= Lanes) return 0;
            int mask = 0;
            for (int i = 0; i < PinCount; i++)
                if (PinStanding(lane, i)) mask |= 1 << i;
            return mask;
        }

        bool PinsMoving()
        {
            var net = PartyModeNet.Instance;
            foreach (var p in rollers)
            {
                int lane = p ? LaneOf(net, p.Slot) : -1;
                if (lane < 0) continue;
                for (int i = 0; i < PinCount; i++)
                {
                    var body = pins[lane * PinCount + i];
                    if (body && body.gameObject.activeSelf && !body.IsSleeping() && body.linearVelocity.sqrMagnitude > 0.3f * 0.3f) return true;
                }
            }
            return false;
        }

        readonly Dictionary<NetworkPlayer, int> sentMask = new();
        readonly Dictionary<NetworkPlayer, float> sentAt = new();

        void Update()
        {
            if (!root) return;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool live = net && gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd
                        && net.CellCount == CellTotal;
            if (foulGlow)
            {
                bool running = live && net.Phase == RunUp;
                float pulse = running ? 0.55f + 0.45f * Mathf.Sin(Time.time * 7f) : 0.15f;
                ArenaKit.SetGlow(foulGlow, new Color(FoulYellow.r, FoulYellow.g, FoulYellow.b, 0.5f * pulse), 2f);
            }
            if (!live) return;

            // the pinsetter: fresh pins for every new roll
            if (net.Phase is Ready or RunUp)
            {
                int key = RollKey(net) * 8 + net.Phase;
                if (key != rackedKey)
                {
                    rackedKey = key;
                    Rack(net);
                    sentMask.Clear();
                }
            }

            // each lane's own machine tells the host what still stands
            if (net.Phase is RunUp or Roll)
            {
                int rollKey = RollKey(net);
                foreach (var p in NetworkPlayer.All)
                {
                    if (!p || !p.IsOwner || !p.IsSpawned) continue;
                    int lane = LaneOf(net, p.Slot);
                    if (lane < 0) continue;
                    int mask = StandingMask(lane) & RackOf(net, p.Slot);
                    bool changed = !sentMask.TryGetValue(p, out int had) || had != mask;
                    if (!changed && Time.time - sentAt.GetValueOrDefault(p) < 0.5f) continue;
                    sentMask[p] = mask;
                    sentAt[p] = Time.time;
                    p.ReportToMode(mask, rollKey);
                }
            }
        }

        // where each car is simulated: let go on the foul line, then roll on down the oiled lane

        readonly Dictionary<NetworkPlayer, Vector3> glides = new();
        readonly Dictionary<NetworkPlayer, float> lastZ = new();
        readonly HashSet<NetworkPlayer> letGo = new();

        void FixedUpdate()
        {
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool live = net && gm && gm.IsSpawned && gm.Mode == this && gm.State == GameState.Playing && net.CellCount == CellTotal && MapShown;
            if (!live)
            {
                if (glides.Count > 0 || letGo.Count > 0 || lastZ.Count > 0)
                {
                    glides.Clear();
                    letGo.Clear();
                    lastZ.Clear();
                }
                return;
            }
            float dt = Time.fixedDeltaTime;
            int phase = net.Phase;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || !p.IsOwner || !p.Car || !p.Car.Simulate || !p.IsInWorld) continue;
                Vector3 l = Local(p.transform.position);
                float before = lastZ.TryGetValue(p, out float z) ? z : l.z;
                lastZ[p] = l.z;
                // back at the start for a new roll: nothing let go any more
                if (phase == Ready || (phase == RunUp && l.z < -2f) || phase == Sweep) letGo.Remove(p);
                // the foul line: throttle and brake cut here, not when the host sees it
                if (phase == RunUp && before < 0f && l.z >= 0f) letGo.Add(p);
                if ((phase is RunUp or Roll) && letGo.Contains(p)) p.Car.InputEnabled = false;
                bool onLane = l.z >= 0f && l.z <= LaneEnd && Mathf.Abs(l.y) < 1.5f;
                if (letGo.Contains(p) && onLane) Glide(p, dt);
                else glides.Remove(p);
            }
        }

        /// <summary>Every step on the lane: the car keeps its roll less a steady friction, whatever its tyres would do; a knock (a pin,
        /// the gutter's edge) takes over as the new roll</summary>
        void Glide(NetworkPlayer p, float dt)
        {
            var body = p.Car.Body;
            if (!body || body.isKinematic) return;
            Vector3 v = body.linearVelocity;
            Vector3 flat = new(v.x, 0f, v.z);
            if (!glides.TryGetValue(p, out var slide)) slide = flat;
            else if (slide == Vector3.zero)
            {
                if (flat.magnitude < 0.6f) return;
                slide = flat;
            }
            else if ((flat - slide).magnitude > 0.5f || Time.time - p.Car.LastHitTime < 0.2f) slide = flat;

            float speed = slide.magnitude;
            if (speed < 0.25f)
            {
                glides[p] = Vector3.zero;
                body.linearVelocity = new Vector3(0f, v.y, 0f);
                return;
            }
            slide *= Mathf.Max(0f, speed - laneFriction * dt) / speed;
            glides[p] = slide;
            body.linearVelocity = new Vector3(slide.x, v.y, slide.z);
        }

        // the camera: square behind the car down its lane, then up over the pins as it gets there and while the result is up

        Vector3 camPosition, camLook, camPositionSpeed, camLookSpeed;
        int camFrame = -1;
        float camAt;

        public override bool CameraPose(Transform target, out Vector3 position, out Quaternion rotation, out float fieldOfView)
        {
            position = default;
            rotation = Quaternion.identity;
            fieldOfView = 58f;
            var net = PartyModeNet.Instance;
            if (!root || !net || net.CellCount != CellTotal || !target) return false;
            var player = target.GetComponentInParent<NetworkPlayer>();
            int lane = player ? LaneOf(net, player.Slot) : -1;
            if (lane < 0) return false;

            if (camFrame != Time.frameCount)
            {
                float laneX = LaneX(lane);
                Vector3 l = Local(target.position);
                float x = Mathf.Clamp(l.x, laneX - LaneHalf - GutterWidth, laneX + LaneHalf + GutterWidth);
                Vector3 behind = W(laneX + (x - laneX) * 0.6f, 4.2f, l.z - 11f), ahead = W(laneX + (x - laneX) * 0.8f, 1f, l.z + 14f);
                Vector3 overPins = W(laneX, 6.5f, HeadPinZ - 16f), pinsLook = W(laneX, 0.6f, HeadPinZ + 2.5f);
                float toPins = net.Phase == Sweep ? 1f : Mathf.InverseLerp(10f, 26f, l.z);
                toPins = toPins * toPins * (3f - 2f * toPins);
                Vector3 wantPosition = Vector3.Lerp(behind, overPins, toPins), wantLook = Vector3.Lerp(ahead, pinsLook, toPins);
                float dt = Mathf.Clamp(Time.time - camAt, 0f, 0.1f);
                bool snap = camFrame < 0 || Time.frameCount - camFrame > 5 || (camPosition - wantPosition).sqrMagnitude > 40f * 40f;
                if (snap)
                {
                    camPosition = wantPosition;
                    camLook = wantLook;
                    camPositionSpeed = camLookSpeed = Vector3.zero;
                }
                else if (dt > 0f)
                {
                    camPosition = Vector3.SmoothDamp(camPosition, wantPosition, ref camPositionSpeed, 0.3f, Mathf.Infinity, dt);
                    camLook = Vector3.SmoothDamp(camLook, wantLook, ref camLookSpeed, 0.22f, Mathf.Infinity, dt);
                }
                camFrame = Time.frameCount;
                camAt = Time.time;
            }
            position = camPosition;
            Vector3 view = camLook - camPosition;
            rotation = view.sqrMagnitude > 0.01f ? Quaternion.LookRotation(view) : Quaternion.identity;
            return true;
        }
    }

    /// <summary>A giant pin's knock on whatever it hits: a wooden clack, louder the harder, a few at most at once</summary>
    sealed class PinClatter : MonoBehaviour
    {
        static float windowStart;
        static int inWindow;
        float last;

        void OnCollisionEnter(Collision collision)
        {
            float speed = collision.relativeVelocity.magnitude;
            if (speed < 1.5f || Time.time - last < 0.12f) return;
            if (Time.time - windowStart > 0.08f)
            {
                windowStart = Time.time;
                inWindow = 0;
            }
            if (++inWindow > 4) return;
            last = Time.time;
            var clip = SoundBank.ImpactClip(ImpactSound.Wood, Random.Range(0, SoundBank.ImpactVariants));
            SoundBank.PlayAt(clip, transform.position + Vector3.up, Mathf.Clamp01(0.25f + speed * 0.08f));
        }
    }
}
