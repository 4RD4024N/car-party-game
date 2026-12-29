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
        None,
        /// <summary>A tyre that knocks the cars it lands among.</summary>
        Tyre,
        /// <summary>An oil slick that spins out whoever crosses it.</summary>
        Oil,
        /// <summary>A charge that cracks the floor under it (<see cref="GameMode.ChaosCrack"/>).</summary>
        Crack,
    }

    /// <summary>All drones and their drops; added by GameManager at runtime, rules are the host's, no colliders.</summary>
    public sealed class ChaosDrone : MonoBehaviour
    {
        public static ChaosDrone Instance { get; private set; }

        /// <summary>Metres above the cars a drone flies, where the roof allows.</summary>
        public const float Hover = 16f;

        const float FlySpeed = 42f, MouseTurn = 0.22f, StickTurn = 130f, KeyTurn = 110f, BoundsMargin = 30f;
        const float SendInterval = 0.12f, ViewTimeout = 1.2f, DropHeight = 14f;
        const float DroneScale = 1.6f, RoofClearance = 1.5f, RoofSearch = 40f, RotorSpeed = 1400f;
        // mouse wheel zoom of the drone height and camera distance, times this
        const float MinZoom = 0.6f, MaxZoom = 2.2f, ZoomStep = 1.12f, ZoomEase = 10f;

        static readonly Color TyreColor = new(0.06f, 0.06f, 0.07f);
        static readonly Color BarrelColor = new(0.3f, 0.22f, 0.42f);
        static readonly Color ChargeColor = new(1f, 0.78f, 0.15f);

        // Resources/Models/ChaosDrone.fbx: "DronePaint" is tinted, the "Rotor_*" nodes spin
        const string DroneModelPath = "Models/ChaosDrone", DronePaintName = "DronePaint", DroneRotorPrefix = "Rotor_";
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static MaterialPropertyBlock paintBlock;

        sealed class View
        {
            public Transform root;
            public readonly List<Transform> rotors = new();
            public Vector3 target;
            public float seenAt;
            public Renderer[] drawn;
            public bool hidden;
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
        bool litOil;
        GameObject aimRing;
        ChaseCamera chase;
        NetworkPlayer lastWatched;
        Vector3 focus, smoothVelocity;
        bool hasCamera;
        float yaw, readyAt, nextSend, floorY;
        bool worldShown;
        // kept for the session, so a zoom-out sticks into the next round
        static float zoomTarget = 1f;
        float zoom = 1f;

        public bool Flying { get; private set; }
        public Vector3 CameraPosition { get; private set; }
        public Quaternion CameraRotation { get; private set; } = Quaternion.identity;
        public float CameraFieldOfView { get; private set; } = 60f;
        public float ReadyIn => Mathf.Max(0f, readyAt - Time.time);
        /// <summary>The car this drone rides along with (<see cref="GameMode.ChaosFollowsTarget"/>); null otherwise.</summary>
        public NetworkPlayer Target { get; private set; }
        public static string KindName(ChaosKind kind) => kind switch
        {
            ChaosKind.Oil => Localization.Loc.T("chaos.oil"),
            ChaosKind.Crack => Localization.Loc.T("chaos.crack"),
            _ => Localization.Loc.T("chaos.tyre"),
        };

        void Awake()
        {
            Instance = this;
            // read in while nobody waits for it: the first drone of an evening used to stop the picture
            Resources.LoadAsync<GameObject>(DroneModelPath).completed += loading => droneModel = ((ResourceRequest)loading).asset as GameObject;
        }

        static GameObject droneModel;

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
            hasCamera = false;
            smoothVelocity = Vector3.zero;
            aimLocal = Vector2.zero;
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
            // flying by hand was hard: the drone rides with the car being watched, free flight only with no car to ride with
            if (Follow(gm, local)) return;
            Target = null;
            if (!LivingBounds(gm, out var bounds, out float carsY)) return;
            float dt = Time.deltaTime;
            // a floor whose cells fall away (Spleef): its own level, not the cars falling through
            bool fixedAim = gm.Mode.ChaosAimHeight(out float aimY);
            floorY = Mathf.Lerp(floorY, fixedAim ? aimY : carsY, 1f - Mathf.Exp(-dt * 4f));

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

            Frame(new Vector3(focus.x, floorY, focus.z), Vector3.zero, 0f, dt);
            KeepClear(local.NetworkObjectId, aim);
        }

        const float AimSpeed = 32f, AimReach = 34f, CameraHold = 1.8f, CameraReturn = 2.4f;
        // most of the way to where the car is going: a car that brakes or turns is still near the ring
        const float LeadShare = 0.85f;
        // aim nudge in the camera's own right/forward plane so turning a corner never swings the ring sideways
        Vector2 aimLocal;
        float lastTurnAt;

        // behind and above the car, low enough to read the road ahead: metres out and degrees up at zoom 1
        const float ViewDistance = 19f, ViewPitch = 40f, SpeedDistance = 0.22f;
        // how far towards the ring the camera looks, so that the car and the ring are both in the picture
        const float LookShare = 0.35f, LookReach = 12f;
        const float FullSpeed = 60f, RestFov = 60f, SpeedFov = 5f;
        // a wall or a bridge in the way: the camera looks from steeper up, and comes back once it has been clear a while
        static readonly float[] Pitches = { ViewPitch, 54f, 68f, 82f };
        const float ClearShare = 0.88f, PitchHold = 0.7f;

        // from the car itself, not from the drone: only the offsets are smoothed, so the car stays still in the picture at any speed
        float viewPitch, pitchVelocity, wantPitch, pitchUntil, viewDistance, heightY, heightVelocity, viewYaw, yawVelocity, viewSpeed;
        Vector3 lookOffset, lookVelocity;

        void Frame(Vector3 at, Vector3 lookTo, float speed, float dt)
        {
            if (dt <= 0f && hasCamera) return;
            float distance = ViewDistance * zoom * (1f + SpeedDistance * viewSpeed);
            if (!hasCamera)
            {
                viewPitch = wantPitch = ViewPitch;
                viewYaw = yaw;
                heightY = at.y;
                lookOffset = lookTo;
                viewDistance = distance;
                viewSpeed = Mathf.Clamp01(speed / FullSpeed);
                pitchVelocity = yawVelocity = heightVelocity = pitchUntil = 0f;
                lookVelocity = Vector3.zero;
            }
            else
            {
                viewSpeed = Mathf.Lerp(viewSpeed, Mathf.Clamp01(speed / FullSpeed), 1f - Mathf.Exp(-dt * 1.5f));
                viewYaw = Mathf.SmoothDampAngle(viewYaw, yaw, ref yawVelocity, 0.12f, Mathf.Infinity, dt);
                // kerbs and small jumps do not shake it; a drop is followed
                heightY = Mathf.Abs(at.y - heightY) > 12f ? at.y : Mathf.SmoothDamp(heightY, at.y, ref heightVelocity, 0.22f, Mathf.Infinity, dt);
                lookOffset = Vector3.SmoothDamp(lookOffset, lookTo, ref lookVelocity, 0.3f, Mathf.Infinity, dt);
            }

            var pivot = new Vector3(at.x, heightY + 1.2f, at.z);
            float pitch = OpenPitch(pivot, distance);
            if (pitch >= wantPitch - 0.01f)
            {
                wantPitch = pitch;
                pitchUntil = Time.time + PitchHold;
            }
            else if (Time.time > pitchUntil) wantPitch = pitch;
            viewPitch = hasCamera ? Mathf.SmoothDamp(viewPitch, wantPitch, ref pitchVelocity, 0.28f, Mathf.Infinity, dt) : wantPitch;

            Vector3 back = Back(viewPitch);
            float clear = CameraOcclusion.ClearDistance(pivot, back, distance, 4f);
            viewDistance = clear < viewDistance ? Mathf.Lerp(viewDistance, clear, 1f - Mathf.Exp(-dt * 14f)) : Mathf.Lerp(viewDistance, clear, 1f - Mathf.Exp(-dt * 2.5f));
            hasCamera = true;

            CameraPosition = pivot + back * viewDistance;
            Vector3 dir = pivot + lookOffset - CameraPosition;
            if (dir.sqrMagnitude > 0.001f) CameraRotation = Quaternion.LookRotation(dir, Quaternion.Euler(0f, viewYaw, 0f) * new Vector3(0f, 1f, 0.05f));
            CameraFieldOfView = RestFov + SpeedFov * viewSpeed;
        }

        Vector3 Back(float pitch) => Quaternion.Euler(pitch, viewYaw, 0f) * Vector3.back;

        // the lowest view with a clear line to the car, else the one that sees most of the way
        float OpenPitch(Vector3 pivot, float distance)
        {
            float best = ViewPitch, most = 0f;
            foreach (float pitch in Pitches)
            {
                float clear = CameraOcclusion.ClearDistance(pivot, Back(pitch), distance, 0f);
                if (clear >= distance * ClearShare) return pitch;
                if (clear <= most + 0.5f) continue;
                most = clear;
                best = pitch;
            }
            return best;
        }

        // the player's own drone is not drawn while it hangs between the camera and the car
        void KeepClear(ulong id, Vector3 at)
        {
            if (!views.TryGetValue(id, out var view) || !view.root) return;
            Vector3 line = at - CameraPosition, to = view.root.position - CameraPosition;
            float along = Mathf.Clamp01(Vector3.Dot(to, line) / Mathf.Max(0.01f, line.sqrMagnitude));
            bool hide = (to - line * along).sqrMagnitude < 4f * 4f;
            if (hide == view.hidden) return;
            view.hidden = hide;
            view.drawn ??= view.root.GetComponentsInChildren<Renderer>(true);
            foreach (var r in view.drawn) if (r) r.enabled = !hide;
        }

        // riding along with the watched car: the ring sits where the car will be when a drop lands (ChaosFallSeconds), the keys only nudge it
        bool Follow(GameManager gm, NetworkPlayer local)
        {
            float dt = Time.deltaTime;
            var watched = chase ? chase.SpectatedPlayer : null;
            if (!watched || !watched.IsInWorld || watched == local) watched = Target && Target.IsInWorld ? Target : FirstCar(gm);
            if (watched != Target)
            {
                // a new car: straight over it, no long glide
                if (watched) focus = watched.transform.position;
                if (watched) yaw = watched.transform.eulerAngles.y;
                aimLocal = Vector2.zero;
                smoothVelocity = Vector3.zero;
                hasCamera = false;
                lastTurnAt = float.NegativeInfinity;
                Target = watched;
            }
            var target = Target;
            if (!target) return false;
            if (aimRing) aimRing.SetActive(true);

            var (move, turn, dropOil, dropTyre, scroll) = ReadFollowControls(dt);
            if (scroll != 0) zoomTarget = Mathf.Clamp(zoomTarget * Mathf.Pow(ZoomStep, -scroll), MinZoom, MaxZoom);
            zoom = Mathf.Lerp(zoom, zoomTarget, 1f - Mathf.Exp(-dt * ZoomEase));

            Vector3 carAt = target.transform.position;
            Vector3 velocity = target.Car ? target.Car.Velocity : Vector3.zero;
            Vector3 flat = new(velocity.x, 0f, velocity.z);
            smoothVelocity = Vector3.Lerp(smoothVelocity, flat, 1f - Mathf.Exp(-dt * 5f));
            // left alone a while, the camera swings smoothly behind the car's travel
            if (Mathf.Abs(turn) > 0.001f)
            {
                yaw += turn;
                lastTurnAt = Time.time;
            }
            else if (Time.time - lastTurnAt > CameraHold)
            {
                float heading = smoothVelocity.sqrMagnitude > 4f ? Mathf.Atan2(smoothVelocity.x, smoothVelocity.z) * Mathf.Rad2Deg : target.transform.eulerAngles.y;
                yaw = Mathf.LerpAngle(yaw, heading, 1f - Mathf.Exp(-dt * CameraReturn));
            }
            var rotation = Quaternion.Euler(0f, yaw, 0f);

            aimLocal += move * (AimSpeed * zoom * dt);
            aimLocal = Vector2.ClampMagnitude(aimLocal, AimReach * zoom);
            Vector3 aimOffset = rotation * new Vector3(aimLocal.x, 0f, aimLocal.y);
            Vector3 lead = smoothVelocity * (GameManager.ChaosFallSeconds * LeadShare);
            Vector3 spot = carAt + lead + aimOffset;
            float ground = carAt.y;
            // a floor whose cells fall away (Spleef): its own level
            if (gm.Mode.ChaosAimHeight(out float floorAim)) ground = floorAim;
            else if (GroundAt(spot, carAt.y, out float y)) ground = y;
            var aim = new Vector3(spot.x, ground, spot.z);

            focus = Vector3.Lerp(focus, spot, 1f - Mathf.Exp(-dt * 10f));
            floorY = Mathf.Lerp(floorY, carAt.y, 1f - Mathf.Exp(-dt * 6f));
            float height = Mathf.Min(ChaosDrone.Hover * zoom, RoomAbove(focus, floorY));
            var dronePosition = new Vector3(focus.x, floorY + height, focus.z);
            float radius = gm.Mode.ChaosFollowsTarget ? Mathf.Max(GameManager.ChaosRadiusNow(ChaosKind.Oil), GameManager.ChaosRadiusNow(ChaosKind.Tyre))
                : GameManager.ChaosRadiusNow(gm.Mode.Chaos);
            aimRing.transform.position = aim + Vector3.up * 0.14f;
            aimRing.transform.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);
            aimRing.GetComponent<Renderer>().sharedMaterial = ReadyIn > 0f ? aimWaitMaterial : aimReadyMaterial;

            ShowDrone(local.NetworkObjectId, dronePosition);
            if (Time.time >= nextSend)
            {
                nextSend = Time.time + SendInterval;
                gm.SendDronePosition(dronePosition);
            }
            // left click / Fire drops oil where the mode has it, else whatever the mode drops (a race: the tyre, on either key)
            var kind = dropOil ? (gm.Mode.ChaosAllows(ChaosKind.Oil) ? ChaosKind.Oil : gm.Mode.Chaos) : dropTyre ? ChaosKind.Tyre : ChaosKind.None;
            if (kind != ChaosKind.None && ReadyIn <= 0f && gm.Mode.ChaosAllows(kind))
            {
                readyAt = Time.time + gm.Mode.ChaosCooldown;
                gm.RequestChaosStrike(aim, kind);
            }

            Vector3 toAim = lead + aimOffset;
            Frame(carAt, Vector3.ClampMagnitude(toAim * LookShare, LookReach * zoom), smoothVelocity.magnitude, dt);
            KeepClear(local.NetworkObjectId, carAt);
            return true;
        }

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
                if (keyboard.qKey.isPressed) turn -= KeyTurn * dt;
                if (keyboard.eKey.isPressed) turn += KeyTurn * dt;
            }
            var pad = Gamepad.current;
            bool padLb = pad != null && pad.leftShoulder.wasPressedThisFrame;
            oil |= Controls.KeyBindings.WasPressed("Fire");
            tyre |= Controls.KeyBindings.WasPressed("FireBack") && !padLb;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                // only turn with mouse while right-button is held so incidental mouse drift never yanks the drone
                if (mouse.rightButton.isPressed) turn += mouse.delta.ReadValue().x * MouseTurn;
                oil |= mouse.leftButton.wasPressedThisFrame;
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f) scroll = wheel > 0f ? -1 : 1;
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

        // scroll: out positive (-1, 0, 1)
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
                if (keyboard.qKey.isPressed) turn -= KeyTurn * dt;
                if (keyboard.eKey.isPressed) turn += KeyTurn * dt;
                fire |= Controls.KeyBindings.WasPressed("Fire");
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed) turn += mouse.delta.ReadValue().x * MouseTurn;
                fire |= mouse.leftButton.wasPressedThisFrame;
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f) scroll = wheel > 0f ? -1 : 1;
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                move += pad.leftStick.ReadValue();
                turn += pad.rightStick.ReadValue().x * StickTurn * dt;
                fire |= pad.buttonWest.wasPressedThisFrame;
                // zoom on the triggers (G-02): RT closer, LT further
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

        // clear metres above the floor here (tunnel or metro roof), capped at the search height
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
            // through the cars to what they stand on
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
            if (!AddDroneModel(view, color)) AddDroneBoxes(view, color);
            view.root.localScale = Vector3.one * DroneScale;
            return view;
        }

        // the model from ArtSource/Drone/gen_drone.py; false when it is not in the build
        static bool AddDroneModel(View view, Color color)
        {
            var prefab = droneModel ? droneModel : Resources.Load<GameObject>(DroneModelPath);
            if (!prefab) return false;
            var model = Instantiate(prefab, view.root, false);
            model.name = "Model";
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
            // shell and ducts take the player's colour
            paintBlock ??= new MaterialPropertyBlock();
            paintBlock.SetColor(BaseColorId, color);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] && materials[i].name.StartsWith(DronePaintName)) r.SetPropertyBlock(paintBlock, i);
            }
            foreach (var node in model.GetComponentsInChildren<Transform>(true))
            {
                if (node == model.transform || !node.name.StartsWith(DroneRotorPrefix)) continue;
                // a pivot on the hub, upright in the drone whatever turn the import left on the node
                var pivot = new GameObject(node.name).transform;
                pivot.SetParent(view.root, false);
                pivot.position = node.position;
                node.SetParent(pivot, true);
                view.rotors.Add(pivot);
            }
            return true;
        }

        // the old box drone, shown when the model is missing
        static void AddDroneBoxes(View view, Color color)
        {
            ArenaKit.Box(view.root, "Body", new Vector3(0f, 0f, 0f), new Vector3(0.9f, 0.28f, 0.9f), color, collider: false);
            foreach (var (x, z) in new[] { (-0.8f, -0.8f), (0.8f, -0.8f), (-0.8f, 0.8f), (0.8f, 0.8f) })
            {
                ArenaKit.Box(view.root, "Arm", new Vector3(x * 0.5f, 0f, z * 0.5f), new Vector3(1.2f, 0.08f, 0.14f), TyreColor,
                    Quaternion.Euler(0f, Mathf.Atan2(x, z) * Mathf.Rad2Deg + 90f, 0f), collider: false);
                var rotor = ArenaKit.Box(view.root, "Rotor", new Vector3(x, 0.22f, z), new Vector3(1.1f, 0.03f, 0.12f), new Color(0.75f, 0.75f, 0.8f), collider: false);
                view.rotors.Add(rotor.transform);
            }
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
            PartyProps.Wear(body, kind switch { ChaosKind.Oil => "OilDrum", ChaosKind.Crack => "ShockCharge", _ => "Tyre" });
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
                if (drop.ring)
                {
                    // the warning fills from the middle and is full as the thing lands
                    fillBlock ??= new MaterialPropertyBlock();
                    fillBlock.SetFloat(FillId, t * t);
                    drop.ring.GetComponent<Renderer>().SetPropertyBlock(fillBlock);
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
                    if (litOil) Fx.OilSlick.Set(slick.GetComponentsInChildren<Renderer>(), drop.at, radius);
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
            // marks with a rim, dashes and a fill (CarParty/Fx Marker); flat discs of colour without the shader
            var marker = Shader.Find("CarParty/Fx Marker");
            if (marker && !marker.isSupported) marker = null;
            warnMaterial = Mark(marker, new Color(1f, 0.2f, 0.1f, 0.42f), dashes: 0f, spin: 0f, pulse: 1.6f, ticks: 0f);
            aimReadyMaterial = Mark(marker, new Color(1f, 0.72f, 0.1f, 0.34f), dashes: 24f, spin: 0.08f, pulse: 0.7f, ticks: 1f);
            aimWaitMaterial = Mark(marker, new Color(0.65f, 0.68f, 0.75f, 0.2f), dashes: 24f, spin: 0f, pulse: 0f, ticks: 1f);
            // its own copy (destroyed with the drones); the flat colour only without the shader
            litOil = Fx.OilSlick.Material;
            oilMaterial = litOil ? new Material(Fx.OilSlick.Material) : ArenaKit.Fade(new Color(0.05f, 0.03f, 0.1f, 0.85f));
        }

        static readonly int FillId = Shader.PropertyToID("_Fill");
        static MaterialPropertyBlock fillBlock;

        // ready: amber dashes turning, rings pulsing in; waiting: the same sight, grey and still; warning: solid red, filling as the thing falls
        static Material Mark(Shader marker, Color color, float dashes, float spin, float pulse, float ticks)
        {
            if (!marker) return ArenaKit.Fade(color);
            var material = new Material(marker) { name = "ChaosMark" };
            material.SetColor("_Color", color);
            material.SetFloat("_Dashes", dashes);
            material.SetFloat("_Spin", spin);
            material.SetFloat("_Pulse", pulse);
            material.SetFloat("_Ticks", ticks);
            return material;
        }

        // round over: nothing of it stays in the air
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
