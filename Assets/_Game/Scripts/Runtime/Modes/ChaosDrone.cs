using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Players;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Modes
{
    /// <summary>What an eliminated player's drone drops in a mode (<see cref="GameMode.Chaos"/>).</summary>
    public enum ChaosKind : byte
    {
        /// <summary>No drones in this mode.</summary>
        None,
        /// <summary>A tyre that knocks the cars it lands among.</summary>
        Tyre,
        /// <summary>An oil slick that spins out whoever crosses it.</summary>
        Oil,
        /// <summary>A charge that cracks the floor under it (<see cref="GameMode.ChaosCrack"/>).</summary>
        Crack,
    }

    /// <summary>
    /// Every machine: the eliminated player's own drone (flown with the driving keys, the camera behind it, a ring on
    /// the ground where the drop will land), everyone's drones in the air, and what they drop falling. Added by the
    /// GameManager at runtime; the rules are the host's (GameManager.Chaos). Nothing here has a collider.
    /// </summary>
    public sealed class ChaosDrone : MonoBehaviour
    {
        public static ChaosDrone Instance { get; private set; }

        /// <summary>Metres above the cars a drone flies, where the roof allows.</summary>
        public const float Hover = 13f;

        const float FlySpeed = 34f, MouseTurn = 0.12f, StickTurn = 130f, BoundsMargin = 30f;
        const float CameraBack = 9f, CameraUp = 3.5f, SendInterval = 0.12f, ViewTimeout = 1.2f, DropHeight = 14f;
        const float DroneScale = 1.6f, RoofClearance = 1.5f, RoofSearch = 40f, RotorSpeed = 1400f;
        // The mouse wheel's zoom: the drone's height and the camera's distance behind it, times this.
        const float MinZoom = 0.6f, MaxZoom = 2.2f, ZoomStep = 1.12f, ZoomEase = 10f;

        static readonly Color TyreColor = new(0.06f, 0.06f, 0.07f);
        static readonly Color BarrelColor = new(0.3f, 0.22f, 0.42f);
        static readonly Color ChargeColor = new(1f, 0.78f, 0.15f);

        sealed class View
        {
            public Transform root;
            public readonly List<Transform> rotors = new();
            public Vector3 target;
            public float seenAt;
        }

        sealed class Drop
        {
            public GameObject body, ring;
            public Vector3 from, at;
            public float startsAt, landsAt;
            public ChaosKind kind;
        }

        readonly Dictionary<ulong, View> views = new();
        readonly List<Drop> drops = new();
        readonly List<(GameObject slick, float until)> slicks = new();

        Transform root;
        Material warnMaterial, aimReadyMaterial, aimWaitMaterial, oilMaterial;
        GameObject aimRing;
        ChaseCamera chase;
        NetworkPlayer lastWatched;
        Vector3 focus;
        float yaw, readyAt, nextSend, floorY;
        bool worldShown;
        // Kept for the session: whoever zoomed out once wants it so in the next round too.
        static float zoomTarget = 1f;
        float zoom = 1f;

        /// <summary>This machine's player is flying now: the camera is the drone's.</summary>
        public bool Flying { get; private set; }
        public Vector3 CameraPosition { get; private set; }
        public Quaternion CameraRotation { get; private set; } = Quaternion.identity;
        public float CameraFieldOfView => 62f;
        /// <summary>Seconds until this machine's drone can drop again.</summary>
        public float ReadyIn => Mathf.Max(0f, readyAt - Time.time);
        /// <summary>The car this machine's drone rides along with (<see cref="GameMode.ChaosFollowsTarget"/>); null otherwise.</summary>
        public NetworkPlayer Target { get; private set; }
        /// <summary>What it drops, in a word for the HUD.</summary>
        public static string KindName(ChaosKind kind) => kind switch
        {
            ChaosKind.Oil => Localization.Loc.T("chaos.oil"),
            ChaosKind.Crack => Localization.Loc.T("chaos.crack"),
            _ => Localization.Loc.T("chaos.tyre"),
        };

        void Awake() => Instance = this;

        void OnDestroy()
        {
            ClearWorld();
            if (root) Destroy(root.gameObject);
            foreach (var material in new[] { warnMaterial, aimReadyMaterial, aimWaitMaterial, oilMaterial })
                if (material) Destroy(material);
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (!gm || !gm.IsSpawned || !gm.ChaosOpen)
            {
                Flying = false;
                if (worldShown) ClearWorld();
                return;
            }
            worldShown = true;
            StepViews();
            StepDrops();
            StepSlicks();

            var local = NetworkPlayer.Local;
            bool fly = local && !local.IsBot && gm.CanFlyDrone(local);
            if (!fly)
            {
                StopFlying();
                return;
            }
            if (!Flying) StartFlying(gm);
            Fly(gm, local);
        }

        // ================= Flying (this machine) =================

        void StartFlying(GameManager gm)
        {
            Flying = true;
            EnsureRoot();
            if (!chase && Camera.main) chase = Camera.main.GetComponent<ChaseCamera>();
            lastWatched = chase ? chase.SpectatedPlayer : null;
            var start = lastWatched ? lastWatched : FirstCar(gm);
            if (start)
            {
                focus = start.transform.position;
                yaw = start.transform.eulerAngles.y;
                floorY = focus.y;
            }
            if (!aimRing)
            {
                aimRing = ArenaKit.Cylinder(root, "DroneAim", Vector3.zero, 1f, 0.02f, Color.white);
                aimRing.GetComponent<Renderer>().sharedMaterial = aimReadyMaterial;
            }
            aimRing.SetActive(true);
        }

        void StopFlying()
        {
            Target = null;
            if (!Flying) return;
            Flying = false;
            if (aimRing) aimRing.SetActive(false);
        }

        void Fly(GameManager gm, NetworkPlayer local)
        {
            if (gm.Mode.ChaosFollowsTarget)
            {
                Follow(gm, local);
                return;
            }
            Target = null;
            if (!LivingBounds(gm, out var bounds, out float carsY)) return;
            float dt = Time.deltaTime;
            // A floor whose cells fall away (Spleef): its own level, not the cars falling through it.
            bool fixedAim = gm.Mode.ChaosAimHeight(out float aimY);
            floorY = Mathf.Lerp(floorY, fixedAim ? aimY : carsY, 1f - Mathf.Exp(-dt * 4f));

            // Q/E (the spectator keys) jump to the one now watched; a watched car going out moves nothing.
            var watched = chase ? chase.SpectatedPlayer : null;
            if (watched != lastWatched)
            {
                if (watched && lastWatched && lastWatched.IsInWorld) focus = watched.transform.position;
                lastWatched = watched;
            }

            var (move, turn, fire, scroll) = ReadControls(dt);
            if (scroll != 0) zoomTarget = Mathf.Clamp(zoomTarget * Mathf.Pow(ZoomStep, -scroll), MinZoom, MaxZoom);
            zoom = Mathf.Lerp(zoom, zoomTarget, 1f - Mathf.Exp(-dt * ZoomEase));
            yaw += turn;
            var heading = Quaternion.Euler(0f, yaw, 0f);
            focus += heading * new Vector3(move.x, 0f, move.y) * (FlySpeed * dt);
            bounds.Expand(BoundsMargin * 2f);
            focus.x = Mathf.Clamp(focus.x, bounds.min.x, bounds.max.x);
            focus.z = Mathf.Clamp(focus.z, bounds.min.z, bounds.max.z);

            float height = Mathf.Min(Hover * zoom, RoomAbove(focus, floorY));
            float ground = aimY;
            if (!fixedAim && !GroundAt(focus, floorY, out ground)) ground = floorY;
            var dronePosition = new Vector3(focus.x, floorY + height, focus.z);
            var aim = new Vector3(focus.x, ground, focus.z);

            var kind = gm.Mode.Chaos;
            float radius = GameManager.ChaosRadiusNow(kind);
            aimRing.transform.position = aim + Vector3.up * 0.14f;
            aimRing.transform.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);
            aimRing.GetComponent<Renderer>().sharedMaterial = ReadyIn > 0f ? aimWaitMaterial : aimReadyMaterial;

            ShowDrone(local.NetworkObjectId, dronePosition);
            if (Time.time >= nextSend)
            {
                nextSend = Time.time + SendInterval;
                gm.SendDronePosition(dronePosition);
            }
            if (fire && ReadyIn <= 0f)
            {
                readyAt = Time.time + gm.Mode.ChaosCooldown;
                gm.RequestChaosStrike(aim, kind);
            }

            Vector3 forward = heading * Vector3.forward;
            Vector3 eye = dronePosition - forward * (CameraBack * zoom) + Vector3.up * (CameraUp * zoom);
            if (Physics.Linecast(dronePosition, eye, out var hit, ~0, QueryTriggerInteraction.Ignore))
                eye = hit.point + (dronePosition - eye).normalized * 0.4f;
            CameraPosition = eye;
            CameraRotation = Quaternion.LookRotation(aim + forward * 2f - eye);
        }

        // Riding along: how fast the aim moves over the road (m/s, relative to the car), how far from the car it may go,
        // how long the camera stays where it was turned before swinging back behind the car, and how fast it swings.
        const float AimSpeed = 24f, AimReach = 34f, CameraHold = 2.5f, CameraReturn = 0.8f;
        Vector3 aimOffset;      // the aim, from the target car, in the world's axes (rides along with the car)
        float lastTurnAt;

        /// <summary>
        /// Riding along with a racer (the race: its cars outrun any free drone). Q / E (the spectator keys) pick the car;
        /// the drone rides along with it and the player aims by hand: {DroneMove} moves the ring on the road (it stays
        /// where it was put relative to the car), {Look} turns the camera round. Nothing is predicted - a drop takes
        /// GameManager.ChaosFallSeconds to fall, so the player has to put the ring where the car is going to be: an oil
        /// slick ({Drop}) or a tyre ({DropAlt}). The racer sees the red ring coming.
        /// </summary>
        void Follow(GameManager gm, NetworkPlayer local)
        {
            float dt = Time.deltaTime;
            var watched = chase ? chase.SpectatedPlayer : null;
            if (!watched || !watched.IsInWorld || watched == local) watched = Target && Target.IsInWorld ? Target : FirstCar(gm);
            if (watched != Target)
            {
                // A new car: straight over it, not a long glide across the track; the aim back on it, the camera behind it.
                if (watched) focus = watched.transform.position;
                if (watched) yaw = watched.transform.eulerAngles.y;
                aimOffset = Vector3.zero;
                lastTurnAt = float.NegativeInfinity;
                Target = watched;
            }
            var target = Target;
            if (!target)
            {
                if (aimRing) aimRing.SetActive(false);
                return;
            }
            if (aimRing) aimRing.SetActive(true);

            var (move, turn, dropOil, dropTyre, scroll) = ReadFollowControls(dt);
            if (scroll != 0) zoomTarget = Mathf.Clamp(zoomTarget * Mathf.Pow(ZoomStep, -scroll), MinZoom, MaxZoom);
            zoom = Mathf.Lerp(zoom, zoomTarget, 1f - Mathf.Exp(-dt * ZoomEase));

            Vector3 carAt = target.transform.position;
            Vector3 velocity = target.Car ? target.Car.Velocity : Vector3.zero;
            Vector3 flat = new(velocity.x, 0f, velocity.z);
            // The camera: the player's to turn; left alone a while, it swings slowly back behind the car's travel.
            if (Mathf.Abs(turn) > 0.001f)
            {
                yaw += turn;
                lastTurnAt = Time.time;
            }
            else if (Time.time - lastTurnAt > CameraHold)
            {
                float heading = flat.sqrMagnitude > 4f ? Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg : target.transform.eulerAngles.y;
                yaw = Mathf.LerpAngle(yaw, heading, 1f - Mathf.Exp(-dt * CameraReturn));
            }
            var rotation = Quaternion.Euler(0f, yaw, 0f);

            // The aim: moved by hand in the camera's axes, kept relative to the car, never further than AimReach from it.
            aimOffset += rotation * new Vector3(move.x, 0f, move.y) * (AimSpeed * zoom * dt);
            aimOffset = Vector3.ClampMagnitude(new Vector3(aimOffset.x, 0f, aimOffset.z), AimReach * zoom);
            Vector3 spot = carAt + aimOffset;
            float ground = carAt.y;
            if (GroundAt(spot, carAt.y, out float y)) ground = y;
            var aim = new Vector3(spot.x, ground, spot.z);

            // The drone over the aim (the camera behind it), easing after it.
            focus = Vector3.Lerp(focus, spot, 1f - Mathf.Exp(-dt * 10f));
            floorY = Mathf.Lerp(floorY, carAt.y, 1f - Mathf.Exp(-dt * 6f));
            float height = Mathf.Min(ChaosDrone.Hover * zoom, RoomAbove(focus, floorY));
            var dronePosition = new Vector3(focus.x, floorY + height, focus.z);
            float radius = Mathf.Max(GameManager.ChaosRadiusNow(ChaosKind.Oil), GameManager.ChaosRadiusNow(ChaosKind.Tyre));
            aimRing.transform.position = aim + Vector3.up * 0.14f;
            aimRing.transform.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);
            aimRing.GetComponent<Renderer>().sharedMaterial = ReadyIn > 0f ? aimWaitMaterial : aimReadyMaterial;

            ShowDrone(local.NetworkObjectId, dronePosition);
            if (Time.time >= nextSend)
            {
                nextSend = Time.time + SendInterval;
                gm.SendDronePosition(dronePosition);
            }
            var kind = dropOil ? ChaosKind.Oil : dropTyre ? ChaosKind.Tyre : ChaosKind.None;
            if (kind != ChaosKind.None && ReadyIn <= 0f && gm.Mode.ChaosAllows(kind))
            {
                readyAt = Time.time + gm.Mode.ChaosCooldown;
                gm.RequestChaosStrike(aim, kind);
            }

            Vector3 forward = rotation * Vector3.forward;
            Vector3 eye = dronePosition - forward * (CameraBack * zoom) + Vector3.up * (CameraUp * zoom);
            if (Physics.Linecast(dronePosition, eye, out var hit, ~0, QueryTriggerInteraction.Ignore))
                eye = hit.point + (dronePosition - eye).normalized * 0.4f;
            CameraPosition = eye;
            // Between the car and the ring: both stay in view however far the ring is led.
            CameraRotation = Quaternion.LookRotation(Vector3.Lerp(carAt, aim, 0.5f) + forward * 3f - eye);
        }

        // Riding along: {DroneMove} (WASD, the arrows, the left stick) moves the aim, {Look} (the mouse, the right stick)
        // turns the camera, the oil on {Drop} (as bound: F, the left button, X), the tyre on {DropAlt} (G or the right
        // button as FireBack is bound, the pad's Y: its LB picks the car while watching).
        static (Vector2 move, float turn, bool oil, bool tyre, int scroll) ReadFollowControls(float dt)
        {
            if (CarInput.Blocked) return (Vector2.zero, 0f, false, false, 0);
            bool oil = false, tyre = false;
            int scroll = 0;
            Vector2 move = Vector2.zero;
            float turn = 0f;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1f;
            }
            var pad = Gamepad.current;
            bool padLb = pad != null && pad.leftShoulder.wasPressedThisFrame;
            oil |= Controls.KeyBindings.WasPressed("Fire");
            tyre |= Controls.KeyBindings.WasPressed("FireBack") && !padLb;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                turn += mouse.delta.ReadValue().x * MouseTurn;
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f) scroll = wheel > 0f ? -1 : 1; // wheel up: closer
            }
            if (pad != null)
            {
                move += pad.leftStick.ReadValue();
                turn += pad.rightStick.ReadValue().x * StickTurn * dt;
                oil |= pad.buttonWest.wasPressedThisFrame;
                tyre |= pad.buttonNorth.wasPressedThisFrame;
                if (pad.rightTrigger.wasPressedThisFrame) scroll = -1;
                else if (pad.leftTrigger.wasPressedThisFrame) scroll = 1;
            }
            return (Vector2.ClampMagnitude(move, 1f), turn, oil, tyre, scroll);
        }

        // scroll: wheel notches this frame, out positive (-1, 0 or 1).
        static (Vector2 move, float turn, bool fire, int scroll) ReadControls(float dt)
        {
            if (CarInput.Blocked) return (Vector2.zero, 0f, false, 0);
            int scroll = 0;
            Vector2 move = Vector2.zero;
            float turn = 0f;
            bool fire = false;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1f;
                fire |= Controls.KeyBindings.WasPressed("Fire"); // as bound (F by default)
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                turn += mouse.delta.ReadValue().x * MouseTurn;
                fire |= mouse.leftButton.wasPressedThisFrame;
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f) scroll = wheel > 0f ? -1 : 1; // wheel up: closer
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                move += pad.leftStick.ReadValue();
                turn += pad.rightStick.ReadValue().x * StickTurn * dt;
                fire |= pad.buttonWest.wasPressedThisFrame;
                // The zoom on the triggers (G-02): RT closer, LT further.
                if (pad.rightTrigger.wasPressedThisFrame) scroll = -1;
                else if (pad.leftTrigger.wasPressedThisFrame) scroll = 1;
            }
            return (Vector2.ClampMagnitude(move, 1f), turn, fire, scroll);
        }

        static NetworkPlayer FirstCar(GameManager gm)
        {
            foreach (var p in gm.Players)
                if (p && p.IsInWorld) return p;
            return null;
        }

        static bool LivingBounds(GameManager gm, out Bounds bounds, out float meanY)
        {
            bounds = default;
            meanY = 0f;
            int count = 0;
            foreach (var p in gm.Players)
            {
                if (!p || !p.IsInWorld) continue;
                Vector3 at = p.transform.position;
                if (count == 0) bounds = new Bounds(at, Vector3.zero);
                else bounds.Encapsulate(at);
                meanY += at.y;
                count++;
            }
            if (count > 0) meanY /= count;
            return count > 0;
        }

        // ================= The ground and the roof =================

        // Clear metres above the floor at this spot (a tunnel's roof, the metro's), at most the search height.
        static float RoomAbove(Vector3 at, float floorHeight)
        {
            var from = new Vector3(at.x, floorHeight + 2f, at.z);
            return Physics.Raycast(from, Vector3.up, out var hit, RoofSearch, ~0, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(3f, hit.distance + 2f - RoofClearance) : RoofSearch;
        }

        /// <summary>The ground's height at <paramref name="at"/>, looking down from under any roof above the cars' level; false over a drop.</summary>
        public static bool GroundAt(Vector3 at, float floorHeight, out float y)
        {
            y = floorHeight;
            float top = floorHeight + RoomAbove(at, floorHeight);
            var from = new Vector3(at.x, top, at.z);
            // Through the cars to what they are standing on.
            for (int tries = 0; tries < 4; tries++)
            {
                if (!Physics.Raycast(from, Vector3.down, out var hit, top - floorHeight + 30f, ~0, QueryTriggerInteraction.Ignore)) return false;
                if (!hit.collider.GetComponentInParent<CarController>())
                {
                    y = hit.point.y;
                    return true;
                }
                from = hit.point + Vector3.down * 0.05f;
            }
            return false;
        }

        // ================= What everyone sees =================

        /// <summary>Every machine: drone <paramref name="id"/> (a player's object id) is now at <paramref name="position"/>.</summary>
        public void ShowDrone(ulong id, Vector3 position)
        {
            if (!views.TryGetValue(id, out var view))
            {
                view = MakeDrone(id);
                view.root.position = position;
                views[id] = view;
            }
            view.target = position;
            view.seenAt = Time.time;
        }

        View MakeDrone(ulong id)
        {
            EnsureRoot();
            var player = GameManager.FindPlayer(id);
            Color color = player ? player.Color : Color.white;
            var view = new View { root = new GameObject("Drone").transform };
            view.root.SetParent(root, false);
            ArenaKit.Box(view.root, "Body", new Vector3(0f, 0f, 0f), new Vector3(0.9f, 0.28f, 0.9f), color, collider: false);
            foreach (var (x, z) in new[] { (-0.8f, -0.8f), (0.8f, -0.8f), (-0.8f, 0.8f), (0.8f, 0.8f) })
            {
                ArenaKit.Box(view.root, "Arm", new Vector3(x * 0.5f, 0f, z * 0.5f), new Vector3(1.2f, 0.08f, 0.14f), TyreColor,
                    Quaternion.Euler(0f, Mathf.Atan2(x, z) * Mathf.Rad2Deg + 90f, 0f), collider: false);
                var rotor = ArenaKit.Box(view.root, "Rotor", new Vector3(x, 0.22f, z), new Vector3(1.1f, 0.03f, 0.12f), new Color(0.75f, 0.75f, 0.8f), collider: false);
                view.rotors.Add(rotor.transform);
            }
            view.root.localScale = Vector3.one * DroneScale;
            return view;
        }

        void StepViews()
        {
            float now = Time.time, dt = Time.deltaTime;
            foreach (var view in views.Values)
            {
                bool alive = now - view.seenAt < ViewTimeout;
                if (view.root.gameObject.activeSelf != alive) view.root.gameObject.SetActive(alive);
                if (!alive) continue;
                view.root.position = Vector3.Lerp(view.root.position, view.target, 1f - Mathf.Exp(-dt * 10f))
                    + Vector3.up * (Mathf.Sin(now * 3f) * 0.002f);
                foreach (var rotor in view.rotors) rotor.Rotate(0f, RotorSpeed * dt, 0f, Space.Self);
            }
        }

        /// <summary>Every machine: something falls from drone <paramref name="by"/> to <paramref name="at"/>.</summary>
        public void ShowDrop(Vector3 at, ChaosKind kind, ulong by)
        {
            EnsureRoot();
            Vector3 from = views.TryGetValue(by, out var view) && view.root.gameObject.activeSelf
                ? view.root.position : at + Vector3.up * DropHeight;
            GameObject body = kind switch
            {
                ChaosKind.Oil => ArenaKit.Cylinder(root, "OilBarrel", from, 1f, 1.4f, BarrelColor),
                ChaosKind.Crack => ArenaKit.Box(root, "Charge", from, Vector3.one * 1.1f, ChargeColor, collider: false),
                _ => ArenaKit.Cylinder(root, "Tyre", from, 1.5f, 0.55f, TyreColor),
            };
            float radius = GameManager.ChaosRadiusNow(kind);
            var ring = ArenaKit.Cylinder(root, "DropRing", at + Vector3.up * 0.12f, radius * 2f, 0.02f, Color.white);
            ring.GetComponent<Renderer>().sharedMaterial = warnMaterial;
            drops.Add(new Drop { body = body, ring = ring, from = from, at = at, startsAt = Time.time, landsAt = Time.time + GameManager.ChaosFallSeconds, kind = kind });
        }

        void StepDrops()
        {
            float now = Time.time;
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var drop = drops[i];
                float t = Mathf.Clamp01((now - drop.startsAt) / Mathf.Max(0.01f, drop.landsAt - drop.startsAt));
                if (drop.body)
                {
                    drop.body.transform.position = Vector3.Lerp(drop.from, drop.at + Vector3.up * 0.5f, t * t);
                    drop.body.transform.Rotate(240f * Time.deltaTime, 90f * Time.deltaTime, 0f, Space.Self);
                }
                if (now < drop.landsAt) continue;
                drops.RemoveAt(i);
                if (drop.body) Destroy(drop.body);
                if (drop.ring) Destroy(drop.ring);
                Land(drop);
            }
        }

        void Land(Drop drop)
        {
            float radius = GameManager.ChaosRadiusNow(drop.kind);
            switch (drop.kind)
            {
                case ChaosKind.Oil:
                    var slick = ArenaKit.Cylinder(root, "OilSlick", drop.at + Vector3.up * 0.1f, radius * 2f, 0.02f, Color.white);
                    slick.GetComponent<Renderer>().sharedMaterial = oilMaterial;
                    slicks.Add((slick, Time.time + GameManager.ChaosOilSeconds));
                    SoundBank.PlayAt(SoundBank.Splat, drop.at, 0.9f);
                    break;
                case ChaosKind.Crack:
                    FxBursts.Zap(drop.at + Vector3.up * 0.4f, 4f, ChargeColor);
                    SoundBank.PlayImpact(drop.at, 16f);
                    break;
                default:
                    FxBursts.Impact(drop.at + Vector3.up * 0.4f, 16f);
                    SoundBank.PlayImpact(drop.at, 16f);
                    break;
            }
        }

        void StepSlicks()
        {
            for (int i = slicks.Count - 1; i >= 0; i--)
            {
                if (Time.time < slicks[i].until) continue;
                if (slicks[i].slick) Destroy(slicks[i].slick);
                slicks.RemoveAt(i);
            }
        }

        void EnsureRoot()
        {
            if (root) return;
            root = new GameObject("ChaosDrones").transform;
            warnMaterial = ArenaKit.Fade(new Color(1f, 0.2f, 0.1f, 0.42f));
            aimReadyMaterial = ArenaKit.Fade(new Color(1f, 0.72f, 0.1f, 0.34f));
            aimWaitMaterial = ArenaKit.Fade(new Color(0.65f, 0.68f, 0.75f, 0.2f));
            oilMaterial = ArenaKit.Fade(new Color(0.05f, 0.03f, 0.1f, 0.85f));
        }

        // The round is over (or never had drones): nothing of it stays in the air.
        void ClearWorld()
        {
            worldShown = false;
            foreach (var drop in drops)
            {
                if (drop.body) Destroy(drop.body);
                if (drop.ring) Destroy(drop.ring);
            }
            drops.Clear();
            foreach (var (slick, _) in slicks)
                if (slick) Destroy(slick);
            slicks.Clear();
            foreach (var view in views.Values)
                if (view.root) Destroy(view.root.gameObject);
            views.Clear();
            if (aimRing) Destroy(aimRing);
            aimRing = null;
            readyAt = 0f;
        }
    }
}
