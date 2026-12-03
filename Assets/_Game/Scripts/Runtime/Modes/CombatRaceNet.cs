using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Modes
{
    /// <summary>
    /// The combat race on every machine: the fire buttons (sent to the host), and the show - pickups, rockets, mines,
    /// oil, gunfire, shields and blasts - from the events the host's <see cref="CombatRaceMode"/> sends. Projectiles
    /// are drawn by flying them here along the same rules the host uses (<see cref="Step"/>), so only their start and
    /// their end cross the network. Models come from the builder (Art/Weapons); without them, simple shapes stand in.
    /// This file: the buttons, the events' way out of the host, the boxes, the HUD's warnings, the flight rules and
    /// the pieces everything is built from. What a power-up looks like when it is used is in CombatRaceNet.Show.cs,
    /// and the kit on the car in <see cref="CombatKit"/>.
    /// </summary>
    public partial class CombatRaceNet : NetworkBehaviour
    {
        /// <summary>Model files (Art/Resources/Weapons) of the icons, in <see cref="WeaponType"/> order.</summary>
        public static readonly string[] IconModels =
        {
            "Icon_Rocket", "Icon_Homing", "Icon_Gun", "Icon_Mine", "Icon_Oil", "Icon_Shockwave", "Icon_Nitro", "Icon_Shield", "Icon_Emp",
            // The later power-ups (ArtSource/Weapons/NEW_ICONS_BLENDER_PROMPT.md); a missing one is built from shapes.
            "Icon_Teleport", "Icon_Leader", "Icon_Hook", "Icon_Ghost", "Icon_Smoke", "Icon_FakeBox", "Icon_Jump", "Icon_BoostThief", "Icon_Mirror",
        };

        /// <summary>Model files of the kit a car carries while it holds a power-up, in <see cref="WeaponType"/> order.</summary>
        public static readonly string[] MountModels =
        {
            "Mount_Rocket", "Mount_Homing", "Mount_Gun", "Mount_Mine", "Mount_Oil", "Mount_Shockwave", "Mount_Nitro", "Mount_Shield", "Mount_Emp",
            // The later power-ups' kits (ArtSource/Weapons/_build/build_mounts_v2.py); a missing one is built from shapes.
            "Mount_Teleport", "Mount_Leader", "Mount_Hook", "Mount_Ghost", "Mount_Smoke", "Mount_FakeBox", "Mount_Jump", "Mount_BoostThief", "Mount_Mirror",
        };

        [Header("Materials (from the project, so a build keeps their shaders)")]
        [Tooltip("The palette the models from Art/Resources/Weapons are drawn with.")]
        [SerializeField] Material modelMaterial;
        [Tooltip("The additive glow (FxGlow): trails, tracers, flames, blasts.")]
        [SerializeField] Material glowBase;
        [Tooltip("A plain lit material: the stand-in shapes until the models come.")]
        [SerializeField] Material shapeBase;

        CombatRaceMode mode;

        class PickupView
        {
            public GameObject root; public Transform spin; public Vector3 home; public WeaponType type; public Renderer[] shell;
            /// <summary>A fake box thrown off a car: where from and how long ago (s); -1: it stands where it always stood.</summary>
            public Vector3 from; public float tossed = -1f;
        }
        class NitroView { public Transform car; public GameObject[] flames; public float age; }
        class EmpView
        {
            public LineRenderer arc; public ulong shooter, target; public bool backward; public CombatKit kit; public float age, reshape;
            public Vector3[] bends;
        }
        class ProjectileView
        {
            public GameObject go; public WeaponType kind; public Vector3 position, velocity; public ulong target, shooter; public float age;
            /// <summary>Drawn this far off its true path at first: it leaves the launcher on the car, not the air ahead of it.</summary>
            public Vector3 lead; public float roll, size = 1f;
        }
        class DropView
        {
            public GameObject go; public WeaponType kind; public Vector3 from, to; public Quaternion rotation;
            public float age, leaving = -1f, rippled = -1f; public bool landed, armed; public int gushes;
        }
        class GunView { public ulong shooter, target; public bool backward; public float left, nextShot; public CombatKit kit; }
        class ShieldView { public GameObject go; public ulong player; public float until, seconds; public WeaponType kind; public int warned; }
        class RingView
        {
            public Transform t; public Renderer[] renderers; public Color colour; public float age, life, size; public bool shuts;
            /// <summary>Carried along by a car (the teleport's gate closing on it): where on it, and how turned.</summary>
            public Transform on; public Vector3 local; public Quaternion turn;
        }
        class TetherView
        {
            public LineRenderer line; public WeaponType kind; public ulong from, to; public bool backward, caught, landed;
            public float age, life, range, width; public CombatKit kit; public Transform head; public Vector3 headSize; public Transform[] orbs;
        }
        class GhostView { public NetworkPlayer car; public float until; public bool ended; public Renderer[] renderers; }
        class JumpView { public CarController car; public float age; }
        class SmokeView { public GameObject go; public Vector3 centre; public float age; }

        readonly List<PickupView> pickups = new();
        readonly List<JumpView> jumps = new();
        readonly Dictionary<int, ProjectileView> projectiles = new();
        readonly Dictionary<int, DropView> drops = new();
        readonly List<DropView> leaving = new();
        readonly List<GunView> guns = new();
        readonly List<ShieldView> shields = new();
        readonly List<RingView> rings = new();
        readonly List<NitroView> nitros = new();
        readonly List<EmpView> emps = new();
        /// <summary>The kit each car carries for the power-up in its hand, and the kits playing out after it left the hand.</summary>
        readonly Dictionary<ulong, CombatKit> kits = new();
        readonly List<(ulong car, CombatKit kit)> spent = new();
        readonly List<TetherView> tethers = new();
        readonly List<GhostView> ghosts = new();
        readonly Dictionary<int, SmokeView> smokes = new();
        readonly Dictionary<int, PickupView> fakes = new();
        readonly Dictionary<NetworkPlayer, Collider[]> carColliders = new();
        readonly Dictionary<Color, Material> glowMaterials = new();
        GameObject root;
        float nextLockBeep;
        // The local car's threats this frame, for the HUD.
        float lockDistance = -1f;
        bool lockFromBehind, lockLeader, underFire;
        // How far the local car is in a smoke cloud's blindness (0 clear .. 1 blind), and until when it lasts.
        float smokeAmount, blindUntil;

        void Awake() => mode = GetComponent<CombatRaceMode>();

        public override void OnNetworkDespawn() => Clear();

        bool Active
        {
            get
            {
                var gm = GameManager.Instance;
                return gm && gm.IsSpawned && mode && gm.Mode == mode && gm.State is GameState.Countdown or GameState.Playing;
            }
        }

        // ================= Input (every machine) -> host =================

        // As bound (Controls.KeyBindings): F / left mouse / X forward, G / right mouse / LB back by default.
        static bool FirePressed => !CarInput.Blocked && Controls.KeyBindings.WasPressed("Fire");

        static bool FireBackPressed => !CarInput.Blocked && Controls.KeyBindings.WasPressed("FireBack");

        // Q / middle mouse / Y by default: the spare power-up into the hand.
        static bool SwapPressed => !CarInput.Blocked && Controls.KeyBindings.WasPressed("SwapItem");

        [Rpc(SendTo.Server)]
        void SwapRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            foreach (var p in NetworkPlayer.All)
                if (p && p.OwnerClientId == sender && !p.IsBot)
                {
                    if (mode) mode.OnSwap(p);
                    return;
                }
        }

        [Rpc(SendTo.Server)]
        void FireRpc(bool backward, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            foreach (var p in NetworkPlayer.All)
                if (p && p.OwnerClientId == sender && !p.IsBot)
                {
                    if (mode) mode.OnFire(p, backward);
                    return;
                }
        }

        // ================= Host -> everyone =================

        public void ShowPickups(Vector3[] positions, WeaponType[] types)
        {
            var kinds = new byte[types.Length];
            for (int i = 0; i < types.Length; i++) kinds[i] = (byte)types[i];
            PickupsRpc(positions, kinds);
        }

        public void SetPickup(int index, bool active, WeaponType type) => PickupRpc(index, active, (byte)type);
        /// <summary><paramref name="turned"/>: not fired by <paramref name="shooter"/> but turned back by its mirror.</summary>
        public void Launch(int id, WeaponType kind, Vector3 position, Vector3 velocity, ulong target, ulong shooter, bool turned) =>
            LaunchRpc(id, (byte)kind, position, velocity, target, shooter, turned);
        public void Explode(int id, Vector3 point, float size) => ExplodeRpc(id, point, size);
        // user: the car that used the power-up (its kit plays) - a mirror can make that neither end of an EMP or a theft.
        public void Drop(int id, WeaponType kind, Vector3 position, Quaternion rotation, ulong user) => DropRpc(id, (byte)kind, position, rotation, user);
        public void Emp(ulong shooter, ulong target, bool backward, bool struck, ulong user) => EmpRpc(shooter, target, backward, struck, user);
        public void RemoveDrop(int id) => RemoveDropRpc(id);
        public void Gun(ulong shooter, ulong target, bool backward) => GunRpc(shooter, target, backward);
        public void Shield(ulong player, float seconds) => ShieldRpc(player, seconds);
        public void Shock(Vector3 position, ulong user) => ShockRpc(position, user);
        public void Nitro(ulong player) => NitroRpc(player);
        public void Teleport(ulong user, ulong target, bool swapped) => TeleportRpc(user, target, swapped);
        public void Hook(ulong user, ulong target, bool backward, bool caught) => HookRpc(user, target, backward, caught);
        public void Ghost(ulong player, float seconds) => GhostRpc(player, seconds);
        public void Mirror(ulong player, float seconds) => MirrorRpc(player, seconds);
        public void Jump(ulong player) => JumpRpc(player);
        public void OilSpin(ulong player) => OilSpinRpc(player);
        public void Thief(ulong into, ulong from, bool struck, ulong user) => ThiefRpc(into, from, struck, user);
        public void RemoveShot(int id) => RemoveShotRpc(id);
        public void Retarget(int id, ulong target) => RetargetRpc(id, target);
        public void ClearAll() => ClearRpc();

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void PickupsRpc(Vector3[] positions, byte[] kinds)
        {
            if (positions == null || kinds == null || positions.Length != kinds.Length || positions.Length > 512) return;
            Clear();
            for (int i = 0; i < positions.Length; i++)
            {
                var view = new PickupView { home = positions[i], type = (WeaponType)kinds[i] };
                view.root = new GameObject($"Pickup_{i}");
                view.root.transform.SetParent(Root, false);
                view.root.transform.position = positions[i];
                view.spin = new GameObject("Spin").transform;
                view.spin.SetParent(view.root.transform, false);
                Dress(view);
                CarParty.Fx.FxEmitters.Sparkle(view.root.transform, 1.3f, new Color(1f, 0.95f, 0.7f));
                pickups.Add(view);
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void PickupRpc(int index, bool active, byte kind)
        {
            if (index < 0 || index >= pickups.Count) return;
            var view = pickups[index];
            if (!active && view.root.activeSelf)
            {
                SoundBank.PlayAt(SoundBank.PickupBox, view.home, 0.8f);
                var taken = view.type == WeaponType.None ? MysteryColour : Weapons.Color(view.type);
                CarParty.Fx.FxBursts.Burst(view.home, 2.6f, taken, 40);
            }
            // Always redressed: a box can turn from a known power-up into a "?" one with the same kind byte twice.
            view.type = (WeaponType)kind;
            Dress(view);
            view.root.SetActive(active);
        }

        static AudioClip LaunchSound(WeaponType type) => type switch
        {
            WeaponType.Homing => SoundBank.HomingLaunch,
            WeaponType.Leader => SoundBank.LeaderLaunch,
            _ => SoundBank.Launch,
        };

        /// <summary>What went off: a rocket (by its kind), a mine, a fake box; else the plain explosion.</summary>
        static AudioClip BlastSound(WeaponType kind) => kind switch
        {
            WeaponType.Rocket or WeaponType.Homing => SoundBank.RocketBlast,
            WeaponType.Leader => SoundBank.LeaderBlast,
            WeaponType.Mine => SoundBank.MineBlast,
            WeaponType.FakeBox => SoundBank.FakeBoxBlast,
            _ => SoundBank.Explosion,
        };

        const float RocketScale = 1.6f;

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void ClearRpc() => Clear();

        // ================= Presentation =================

        void Update()
        {
            if (Active && NetworkPlayer.Local && NetworkPlayer.Local.IsInWorld)
            {
                if (FirePressed) FireRpc(false);
                else if (FireBackPressed) FireRpc(true);
                if (SwapPressed && Weapons.SpareFromName(NetworkPlayer.Local.Badge) != WeaponType.None)
                {
                    SwapRpc();
                    SoundBank.PlayUi(SoundBank.UiClick, 0.6f);
                }
            }

            float dt = Time.deltaTime;
            float time = Time.time;
            foreach (var view in pickups)
                if (view.root.activeSelf) Hover(view, time);
            // A fake box looks and moves just like a real one (once it has landed: TossIn).
            foreach (var view in fakes.Values)
                if (view.root)
                {
                    Hover(view, time);
                    TossIn(view, dt);
                }

            UpdateShow(dt, time);
            UpdateThreats(dt);
        }

        // ================= HUD (every machine, for its own car) =================

        /// <summary>A homing rocket after the local car, or gunfire on it: warned on screen and by a quickening beep.</summary>
        void UpdateThreats(float dt)
        {
            lockDistance = -1f;
            lockLeader = false;
            underFire = false;
            var local = NetworkPlayer.Local;
            if (!Active || !local || !local.IsInWorld) return;
            ulong me = local.NetworkObjectId;
            Vector3 position = AimPoint(local);
            foreach (var p in projectiles.Values)
            {
                if ((p.kind != WeaponType.Homing && p.kind != WeaponType.Leader) || p.target != me || !p.go) continue;
                float d = Vector3.Distance(p.position, position);
                if (lockDistance >= 0f && d >= lockDistance) continue;
                lockDistance = d;
                lockLeader = p.kind == WeaponType.Leader;
                lockFromBehind = Vector3.Dot(local.transform.forward, p.position - position) < 0f;
            }
            foreach (var g in guns)
                if (g.target == me && g.left > 0f) underFire = true;

            if (lockDistance < 0f) return;
            nextLockBeep -= dt;
            if (nextLockBeep > 0f) return;
            // Every half second far off, ten a second when it is about to hit.
            nextLockBeep = Mathf.Lerp(0.08f, 0.5f, Mathf.InverseLerp(8f, 120f, lockDistance));
            SoundBank.Play2D(SoundBank.HomingLock, 0.35f);
        }

        /// <summary>This machine's car: a homing rocket (or the leader missile) after it, how far off (m); -1: none.</summary>
        public float LockDistance => lockDistance;
        /// <summary>The rocket after the local car comes from behind it.</summary>
        public bool LockFromBehind => lockFromBehind;
        /// <summary>The rocket after the local car is the leader missile.</summary>
        public bool LockLeader => lockLeader;
        /// <summary>The local car is under gunfire now.</summary>
        public bool UnderFire => underFire;

        /// <summary>
        /// Any machine: what guards <paramref name="player"/> right now - <see cref="WeaponType.Shield"/>,
        /// <see cref="WeaponType.Mirror"/>, <see cref="WeaponType.Ghost"/> or None - and the share of its time still to go
        /// (1 just up .. 0 over), from the effects every machine was sent.
        /// </summary>
        public WeaponType Protection(ulong player, out float left)
        {
            left = 0f;
            var kind = WeaponType.None;
            float time = Time.time;
            foreach (var sh in shields)
            {
                if (sh.player != player || time >= sh.until || sh.seconds <= 0f) continue;
                float share = (sh.until - time) / sh.seconds;
                if (share <= left) continue;
                left = share;
                kind = sh.kind;
            }
            foreach (var g in ghosts)
            {
                if (!g.car || g.car.NetworkObjectId != player || time >= g.until) continue;
                float share = Mathf.Clamp01((g.until - time) / Weapons.GhostTime);
                if (share <= left) continue;
                left = share;
                kind = WeaponType.Ghost;
            }
            left = Mathf.Clamp01(left);
            return kind;
        }

        // The power-up in hand, the warnings (a lock, gunfire, an EMP) and the EMP's key map are the HUD's now (zone F,
        // the middle; CombatRaceMode's HUD data and UI/Hud/Modes/CombatRaceHud). Handed to the HUD's world labels from
        // here every frame (UI/WorldLabels, in the HUD font): what sits on the world - the lock brackets round a car -
        // and the smoke's grey.
        void LateUpdate()
        {
            var local = NetworkPlayer.Local;
            if (!Active || !local || !local.IsInWorld) return;
            DrawLockMarkers(local);
            // In a smoke cloud: the screen goes grey (the HUD over it stays readable).
            if (smokeAmount > 0.01f) CarParty.UI.WorldLabels.SetSmoke(smokeAmount);
        }

        /// <summary>
        /// Only on the shooter's screen: red brackets round the car a homing rocket would lock on to while one is in
        /// hand (the gun's mark too), and round the car one's own homing rocket is chasing ("KİLİTLİ").
        /// </summary>
        void DrawLockMarkers(NetworkPlayer local)
        {
            var camera = Camera.main;
            if (!camera) return;
            ulong me = local.NetworkObjectId;
            bool any = false;
            foreach (var p in projectiles.Values)
            {
                if ((p.kind != WeaponType.Homing && p.kind != WeaponType.Leader) || p.shooter != me || !p.go) continue;
                var target = Find(p.target);
                if (!target) continue;
                Bracket(target, Loc.T("hud.combat.mark.locked"), true);
                any = true;
            }
            if (any) return;
            var type = Weapons.FromName(local.Badge);
            if (type != WeaponType.Homing && type != WeaponType.Gun && type != WeaponType.Emp && type != WeaponType.Teleport
                && type != WeaponType.Hook && type != WeaponType.BoostThief) return;
            Vector3 forward = Vector3.ProjectOnPlane(local.transform.forward, Vector3.up);
            var aim = type == WeaponType.Homing ? FindTarget(NetworkPlayer.All, local, forward, Weapons.HomingRange, Weapons.HomingCone)
                : type == WeaponType.Gun ? FindTarget(NetworkPlayer.All, local, forward, Weapons.GunRange, Weapons.GunCone)
                : type == WeaponType.Teleport ? FindTarget(NetworkPlayer.All, local, forward, Weapons.TeleportRange, Weapons.TeleportCone)
                : type == WeaponType.Hook ? FindTarget(NetworkPlayer.All, local, forward, Weapons.HookRange, Weapons.HookCone)
                : type == WeaponType.BoostThief ? FindTarget(NetworkPlayer.All, local, forward, Weapons.ThiefRange, Weapons.ThiefCone)
                : FindTarget(NetworkPlayer.All, local, forward, Weapons.EmpRange, Weapons.EmpCone);
            string label = Loc.T(type switch
            {
                WeaponType.Teleport => "hud.combat.mark.swap", WeaponType.Hook => "hud.combat.mark.hook",
                WeaponType.BoostThief => "hud.combat.mark.thief", _ => "hud.combat.mark.target",
            });
            if (aim) Bracket(aim, label, false);
        }

        /// <summary>Four red corners round a car on screen, turning while it is only aimed at, still once locked.</summary>
        void Bracket(NetworkPlayer car, string label, bool locked) => CarParty.UI.WorldLabels.AddMark(AimPoint(car), label, locked);

        /// <summary>
        /// The closest car in a cone in front of (or behind) <paramref name="from"/> within range: what a homing rocket
        /// or the gun goes for. The same on the host (who fires) and on the shooter's screen (who sees the mark).
        /// </summary>
        public static NetworkPlayer FindTarget(IEnumerable<NetworkPlayer> players, NetworkPlayer from, Vector3 direction, float range, float cone)
        {
            NetworkPlayer best = null;
            float bestDistance = range;
            if (players == null || !from) return null;
            foreach (var p in players)
            {
                if (!p || p == from || !p.IsInWorld) continue;
                Vector3 to = p.transform.position - from.transform.position;
                to.y = 0f;
                float d = to.magnitude;
                if (d > bestDistance || d < 0.5f || Vector3.Angle(direction, to) > cone) continue;
                best = p;
                bestDistance = d;
            }
            return best;
        }

        ProjectileView RocketInSights(NetworkPlayer shooter, bool backward)
        {
            Vector3 aim = Vector3.ProjectOnPlane(shooter.transform.forward, Vector3.up) * (backward ? -1f : 1f);
            Vector3 origin = shooter.transform.position;
            ProjectileView best = null;
            float bestDistance = Weapons.GunRange;
            foreach (var p in projectiles.Values)
            {
                if (p.shooter == shooter.NetworkObjectId || !p.go) continue;
                Vector3 to = p.position - origin;
                float d = to.magnitude;
                if (d >= bestDistance || Vector3.Angle(aim, Vector3.ProjectOnPlane(to, Vector3.up)) > Weapons.GunCone) continue;
                best = p;
                bestDistance = d;
            }
            return best;
        }

        /// <summary>The car's body (its "body" mesh), in the car's own space: a tilted car still has its roof on top.</summary>
        static Bounds BodyBounds(NetworkPlayer car)
        {
            var body = car.transform.Find("Body");
            Bounds bounds = default;
            bool any = false;
            if (body)
                foreach (var r in body.GetComponentsInChildren<MeshRenderer>())
                {
                    if (r.name != "body") continue;
                    var b = r.bounds;
                    var min = car.transform.InverseTransformPoint(b.min);
                    var max = car.transform.InverseTransformPoint(b.max);
                    var local = new Bounds((min + max) * 0.5f, Vector3.zero);
                    local.Encapsulate(min);
                    local.Encapsulate(max);
                    if (!any) bounds = local; else bounds.Encapsulate(local);
                    any = true;
                }
            return any ? bounds : new Bounds(new Vector3(0f, 0.8f, 0f), new Vector3(1.8f, 1.4f, 4f));
        }

        /// <summary>Simple shapes for a kit until its model comes (Art/Weapons/Mount_*.fbx).</summary>
        GameObject StandInKit(WeaponType type)
        {
            var kit = new GameObject("Turn");
            kit.transform.SetParent(Root, false);
            Color c = Weapons.Color(type), dark = new(0.17f, 0.17f, 0.19f);
            void Add(PrimitiveType shape, Color colour, Vector3 size, Vector3 at, Vector3 euler, bool glow = false)
            {
                var piece = Shape(shape, "Part", colour, size, 0f, glow);
                piece.transform.SetParent(kit.transform, false);
                piece.transform.localPosition = at;
                piece.transform.localRotation = Quaternion.Euler(euler);
            }
            switch (type)
            {
                case WeaponType.Gun:
                    Add(PrimitiveType.Cylinder, dark, new Vector3(0.6f, 0.06f, 0.6f), new Vector3(0f, 0.06f, 0f), Vector3.zero);
                    Add(PrimitiveType.Cube, c, new Vector3(0.45f, 0.3f, 0.5f), new Vector3(0f, 0.27f, 0f), Vector3.zero);
                    for (int i = -1; i <= 1; i += 2)
                        Add(PrimitiveType.Cylinder, dark, new Vector3(0.08f, 0.35f, 0.08f), new Vector3(i * 0.08f, 0.3f, 0.55f), new Vector3(90f, 0f, 0f));
                    break;
                case WeaponType.Rocket:
                case WeaponType.Homing:
                    Add(PrimitiveType.Cube, dark, new Vector3(0.3f, 0.12f, 0.3f), new Vector3(0f, 0.06f, 0f), Vector3.zero);
                    Add(PrimitiveType.Cube, c, new Vector3(0.7f, 0.32f, 0.7f), new Vector3(0f, 0.3f, 0f), new Vector3(-8f, 0f, 0f));
                    for (int i = -1; i <= 1; i += 2)
                        Add(PrimitiveType.Sphere, Color.white, new Vector3(0.16f, 0.16f, 0.16f), new Vector3(i * 0.16f, 0.32f, 0.36f), Vector3.zero, glow: true);
                    break;
                case WeaponType.Shield:
                    Add(PrimitiveType.Cylinder, dark, new Vector3(0.12f, 0.2f, 0.12f), new Vector3(0f, 0.2f, 0f), Vector3.zero);
                    Add(PrimitiveType.Sphere, c, Vector3.one * 0.35f, new Vector3(0f, 0.5f, 0f), Vector3.zero, glow: true);
                    break;
                case WeaponType.Shockwave:
                    Add(PrimitiveType.Cylinder, dark, new Vector3(0.55f, 0.12f, 0.55f), new Vector3(0f, 0.12f, 0f), Vector3.zero);
                    Add(PrimitiveType.Cylinder, c, new Vector3(0.3f, 0.2f, 0.3f), new Vector3(0f, 0.4f, 0f), Vector3.zero, glow: true);
                    Add(PrimitiveType.Cube, dark, new Vector3(0.7f, 0.05f, 0.08f), new Vector3(0f, 0.55f, 0f), Vector3.zero);
                    break;
                case WeaponType.Oil:
                    Add(PrimitiveType.Cylinder, c, new Vector3(0.45f, 0.35f, 0.45f), new Vector3(0f, 0.25f, -0.3f), new Vector3(0f, 0f, 90f));
                    break;
                case WeaponType.Mine:
                    Add(PrimitiveType.Cube, dark, new Vector3(0.8f, 0.12f, 0.45f), new Vector3(0f, 0.1f, -0.25f), Vector3.zero);
                    Add(PrimitiveType.Cylinder, c, new Vector3(0.4f, 0.06f, 0.4f), new Vector3(0f, 0.22f, -0.25f), Vector3.zero);
                    break;
                case WeaponType.Nitro:
                    for (int i = -1; i <= 1; i += 2)
                        Add(PrimitiveType.Cylinder, c, new Vector3(0.18f, 0.3f, 0.18f), new Vector3(i * 0.2f, 0.2f, -0.25f), new Vector3(90f, 0f, 0f));
                    break;
                case WeaponType.Teleport:
                    Add(PrimitiveType.Cylinder, dark, new Vector3(0.35f, 0.1f, 0.35f), new Vector3(0f, 0.1f, 0f), Vector3.zero);
                    Add(PrimitiveType.Cylinder, c, new Vector3(0.7f, 0.04f, 0.7f), new Vector3(0f, 0.55f, 0f), new Vector3(90f, 0f, 0f), glow: true);
                    Add(PrimitiveType.Sphere, Color.white, Vector3.one * 0.22f, new Vector3(0f, 0.55f, 0f), Vector3.zero, glow: true);
                    break;
                case WeaponType.Emp:
                    Add(PrimitiveType.Cylinder, dark, new Vector3(0.4f, 0.1f, 0.4f), new Vector3(0f, 0.1f, 0f), Vector3.zero);
                    Add(PrimitiveType.Cylinder, dark, new Vector3(0.08f, 0.2f, 0.08f), new Vector3(0f, 0.35f, 0f), Vector3.zero);
                    Add(PrimitiveType.Sphere, c, new Vector3(0.6f, 0.15f, 0.6f), new Vector3(0f, 0.55f, 0.05f), new Vector3(-60f, 0f, 0f), glow: true);
                    break;
                case WeaponType.Leader:
                    // A big pod with a crown of three lights: for the one in front.
                    Add(PrimitiveType.Cube, dark, new Vector3(0.35f, 0.12f, 0.35f), new Vector3(0f, 0.06f, 0f), Vector3.zero);
                    Add(PrimitiveType.Cube, c, new Vector3(0.85f, 0.38f, 0.8f), new Vector3(0f, 0.32f, 0f), new Vector3(-10f, 0f, 0f));
                    for (int i = -1; i <= 1; i++)
                        Add(PrimitiveType.Sphere, Color.white, Vector3.one * 0.14f, new Vector3(i * 0.25f, 0.6f, 0.1f), Vector3.zero, glow: true);
                    break;
                case WeaponType.Hook:
                    Add(PrimitiveType.Cylinder, dark, new Vector3(0.4f, 0.08f, 0.4f), new Vector3(0f, 0.08f, 0f), Vector3.zero);
                    Add(PrimitiveType.Cube, dark, new Vector3(0.12f, 0.12f, 0.8f), new Vector3(0f, 0.25f, 0.25f), Vector3.zero);
                    Add(PrimitiveType.Cube, c, new Vector3(0.4f, 0.08f, 0.08f), new Vector3(0f, 0.25f, 0.68f), Vector3.zero);
                    for (int i = -1; i <= 1; i += 2)
                        Add(PrimitiveType.Cube, c, new Vector3(0.08f, 0.08f, 0.22f), new Vector3(i * 0.18f, 0.25f, 0.6f), Vector3.zero);
                    break;
                case WeaponType.Ghost:
                    Add(PrimitiveType.Cylinder, dark, new Vector3(0.1f, 0.15f, 0.1f), new Vector3(0f, 0.15f, 0f), Vector3.zero);
                    Add(PrimitiveType.Sphere, c, new Vector3(0.45f, 0.55f, 0.45f), new Vector3(0f, 0.55f, 0f), Vector3.zero, glow: true);
                    for (int i = -1; i <= 1; i += 2)
                        Add(PrimitiveType.Sphere, dark, Vector3.one * 0.09f, new Vector3(i * 0.09f, 0.62f, 0.2f), Vector3.zero);
                    break;
                case WeaponType.Smoke:
                    for (int i = -1; i <= 1; i += 2)
                        Add(PrimitiveType.Cylinder, c, new Vector3(0.2f, 0.25f, 0.2f), new Vector3(i * 0.22f, 0.2f, -0.25f), new Vector3(90f, 0f, 0f));
                    Add(PrimitiveType.Cube, dark, new Vector3(0.7f, 0.06f, 0.3f), new Vector3(0f, 0.06f, -0.25f), Vector3.zero);
                    break;
                case WeaponType.FakeBox:
                    Add(PrimitiveType.Cube, c, Vector3.one * 0.35f, new Vector3(0f, 0.3f, -0.25f), new Vector3(45f, 0f, 45f), glow: true);
                    break;
                case WeaponType.Jump:
                    // A spring under a plate.
                    for (int i = 0; i < 3; i++)
                        Add(PrimitiveType.Cylinder, i % 2 == 0 ? c : dark, new Vector3(0.35f, 0.04f, 0.35f), new Vector3(0f, 0.08f + i * 0.09f, -0.25f), Vector3.zero);
                    Add(PrimitiveType.Cube, dark, new Vector3(0.55f, 0.05f, 0.4f), new Vector3(0f, 0.36f, -0.25f), Vector3.zero);
                    break;
                case WeaponType.BoostThief:
                    // A magnet, its two prongs forward.
                    Add(PrimitiveType.Cylinder, dark, new Vector3(0.35f, 0.08f, 0.35f), new Vector3(0f, 0.08f, 0f), Vector3.zero);
                    Add(PrimitiveType.Cube, c, new Vector3(0.55f, 0.22f, 0.16f), new Vector3(0f, 0.3f, 0f), Vector3.zero);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        Add(PrimitiveType.Cube, c, new Vector3(0.16f, 0.22f, 0.4f), new Vector3(i * 0.2f, 0.3f, 0.25f), Vector3.zero);
                        Add(PrimitiveType.Cube, Color.white, new Vector3(0.17f, 0.23f, 0.08f), new Vector3(i * 0.2f, 0.3f, 0.48f), Vector3.zero, glow: true);
                    }
                    break;
                case WeaponType.Mirror:
                    Add(PrimitiveType.Cylinder, dark, new Vector3(0.1f, 0.2f, 0.1f), new Vector3(0f, 0.2f, 0f), Vector3.zero);
                    Add(PrimitiveType.Cylinder, c, new Vector3(0.65f, 0.03f, 0.65f), new Vector3(0f, 0.55f, 0f), new Vector3(90f, 0f, 0f), glow: true);
                    break;
            }
            return kit;
        }

        /// <summary>
        /// One step of a projectile, the same on the host and in the show: a straight rocket keeps low over the road,
        /// following it up and down hills; a homing one also turns toward <paramref name="aim"/>. Reports a wall,
        /// building or hillside in the way (never a car: the host checks those itself).
        /// </summary>
        public static void Step(ref Vector3 position, ref Vector3 velocity, Vector3? aim, float dt, out bool hitWorld, out Vector3 hitPoint)
        {
            float speed = velocity.magnitude;
            if (aim.HasValue)
            {
                Vector3 want = aim.Value - position;
                if (want.sqrMagnitude > 0.01f)
                    velocity = Vector3.RotateTowards(velocity, want.normalized * speed, Weapons.HomingTurn * Mathf.Deg2Rad * dt, 0f);
            }
            // Hug the ground: aim at the flying height over whatever is below.
            if (GroundBelow(position, 8f, out float ground))
            {
                float climb = (ground + Weapons.FlyHeight - position.y) * 8f;
                Vector3 flat = new(velocity.x, 0f, velocity.z);
                velocity = (flat.normalized * Mathf.Sqrt(Mathf.Max(0f, speed * speed - climb * climb)) + Vector3.up * Mathf.Clamp(climb, -speed * 0.6f, speed * 0.6f));
                if (velocity.sqrMagnitude < 0.01f) velocity = flat.normalized * speed;
            }
            Vector3 next = position + velocity * dt;
            hitWorld = Blocked(position, next, out hitPoint);
            position = hitWorld ? hitPoint : next;
        }

        static readonly RaycastHit[] Hits = new RaycastHit[12];

        static bool IsCar(Collider c) => c.attachedRigidbody && c.attachedRigidbody.GetComponent<CarController>();

        public static bool GroundBelow(Vector3 position, float depth, out float height) =>
            GroundBelow(position, depth, out height, out _);

        /// <summary>The ground under <paramref name="position"/> (never a car): its height and its slope.</summary>
        public static bool GroundBelow(Vector3 position, float depth, out float height, out Vector3 normal)
        {
            height = 0f;
            normal = Vector3.up;
            int n = Physics.RaycastNonAlloc(position + Vector3.up * 3f, Vector3.down, Hits, depth + 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (IsCar(Hits[i].collider) || Hits[i].distance >= best) continue;
                best = Hits[i].distance;
                height = Hits[i].point.y;
                normal = Hits[i].normal.y > 0.3f ? Hits[i].normal : Vector3.up;
            }
            return best < float.MaxValue;
        }

        static bool Blocked(Vector3 from, Vector3 to, out Vector3 point)
        {
            point = to;
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 1e-4f) return false;
            int n = Physics.RaycastNonAlloc(from, d / length, Hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (IsCar(Hits[i].collider) || Hits[i].distance >= best) continue;
                best = Hits[i].distance;
                point = Hits[i].point;
            }
            return best < float.MaxValue;
        }

        public static Vector3 AimPoint(NetworkPlayer player) => player.transform.position + Vector3.up * 0.7f;

        static NetworkPlayer Find(ulong id)
        {
            if (id == ulong.MaxValue) return null;
            foreach (var p in NetworkPlayer.All)
                if (p && p.NetworkObjectId == id) return p;
            return null;
        }

        /// <summary>A car still a ghost on this machine.</summary>
        bool IsGhost(NetworkPlayer car, float time)
        {
            foreach (var g in ghosts)
                if (g.car == car && time < g.until) return true;
            return false;
        }

        Collider[] CollidersOf(NetworkPlayer car)
        {
            if (carColliders.TryGetValue(car, out var list) && list != null) return list;
            var all = new List<Collider>();
            foreach (var c in car.GetComponentsInChildren<Collider>())
                if (c && !c.isTrigger) all.Add(c);
            return carColliders[car] = all.ToArray();
        }

        void Collide(NetworkPlayer a, NetworkPlayer b, bool collide)
        {
            foreach (var mine in CollidersOf(a))
            foreach (var theirs in CollidersOf(b))
                if (mine && theirs) Physics.IgnoreCollision(mine, theirs, !collide);
        }

        /// <summary>
        /// A ghost flickers and passes through the other cars, on every machine (each simulates some of them). When it
        /// ends it only becomes solid again with a car once the two are apart - never inside another, or the solver
        /// would throw them across the road - or a few seconds later whatever happens.
        /// </summary>
        void UpdateGhosts(float time)
        {
            for (int i = ghosts.Count - 1; i >= 0; i--)
            {
                var g = ghosts[i];
                bool over = time >= g.until;
                // Flickering, faster in its last second (it is about to be solid).
                float rate = g.until - time < 1f ? 16f : 8f;
                bool hide = !over && g.car && Mathf.Repeat(time * rate, 1f) < 0.35f;
                if (g.renderers != null)
                    foreach (var r in g.renderers) if (r) r.forceRenderingOff = hide;
                if (!g.car) { ghosts.RemoveAt(i); continue; }
                if (over && !g.ended)
                {
                    g.ended = true;
                    SoundBank.PlayAt(SoundBank.GhostOff, g.car.transform.position, 0.8f);
                    CarParty.Fx.FxBursts.Dust(AimPoint(g.car), 2.6f, new Color(0.82f, 0.88f, 0.95f, 0.28f));
                }

                bool waiting = false;
                foreach (var p in NetworkPlayer.All)
                {
                    if (!p || p == g.car) continue;
                    if (!over) { Collide(g.car, p, false); continue; }
                    if (IsGhost(p, time)) continue; // the other ghost's own view sets the two right when it ends
                    bool apart = Vector3.Distance(p.transform.position, g.car.transform.position) > 6f || time > g.until + 3f;
                    if (apart) Collide(g.car, p, true);
                    else waiting = true;
                }
                if (over && !waiting) ghosts.RemoveAt(i);
            }
        }

        /// <summary>
        /// The cloud as the library's smoke: big flipbook puffs billowing out over the cloud's ground and kept coming for
        /// its life (the dropped cloud is removed by the host; its puffs then thin away). False without a library.
        /// </summary>
        static bool SmokeParticles(GameObject go, Vector3 centre)
        {
            if (!CarParty.Fx.FxLibrary.Instance) return false;
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (!CarParty.Fx.FxLibrary.Dress(system, CarParty.Fx.FxKind.Smoke, 0.25f))
            {
                Destroy(system);
                return false;
            }
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 160;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 4.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(5f, 8f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.7f, 0.71f, 0.74f, 0.85f), new Color(0.58f, 0.6f, 0.64f, 0.85f));
            main.gravityModifier = -0.01f;
            var emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 14f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = Weapons.SmokeRadius * 0.65f;
            shape.scale = new Vector3(1f, 0.35f, 1f);
            shape.position = Vector3.up * 1.6f;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f, 0f, 2f), new Keyframe(1f, 1.3f)));
            var spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.85f, 0.7f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            system.Play();
            return true;
        }

        static void ShakeIfNear(Vector3 point, float range, float strength)
        {
            var local = NetworkPlayer.Local;
            if (!local) return;
            float d = Vector3.Distance(local.transform.position, point);
            if (d >= range) return;
            // A blast: shoved away from it, and a knock that is sharp only close in.
            float k = 1f - d / range;
            CameraShake.Push(local.transform.position - point, strength * k);
            CameraShake.Hit(strength * 0.7f * k * k);
        }

        /// <summary>
        /// A box's look: its shell tinted with the power-up's colour and its icon inside; a "?" box (type None) has a
        /// shell in the game's yellow (<see cref="MysteryColour"/>) and a question mark instead.
        /// </summary>
        /// <summary>A "?" box's colour: the game's yellow, the same on every box (no cycling rainbow).</summary>
        static readonly Color MysteryColour = new(1f, 0.78f, 0.17f);

        /// <summary>
        /// A box hovering over its spot: drifting up and down on a slow noise and turning, each box at its own pace and
        /// phase (from where it stands), so a row of them never bobs in step.
        /// </summary>
        static void Hover(PickupView view, float time)
        {
            Vector3 home = view.home;
            float seed = Mathf.Repeat(home.x * 0.731f + home.z * 0.317f, 97f);
            float rise = (Mathf.PerlinNoise(time * 0.55f + seed, seed * 0.37f) - 0.5f) * 0.5f;
            view.root.transform.position = home + Vector3.up * rise;
            float turnSpeed = 70f + Mathf.Repeat(seed * 13.7f, 35f);
            view.spin.localRotation = Quaternion.Euler(0f, Mathf.Repeat(time * turnSpeed + seed * 37f, 360f), 0f);
        }

        void Dress(PickupView view)
        {
            foreach (Transform child in view.spin) Destroy(child.gameObject);
            bool mystery = view.type == WeaponType.None;
            int icon = (int)view.type - 1;
            var shell = Model(Weapon("PickupBox"), "Shell");
            if (shell)
            {
                shell.transform.SetParent(view.spin, false);
                var tint = new MaterialPropertyBlock();
                tint.SetColor("_BaseColor", mystery ? MysteryColour : Color.Lerp(Color.white, Weapons.Color(view.type), 0.6f));
                foreach (var r in shell.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(tint);
            }
            else
            {
                shell = Shape(PrimitiveType.Cube, "Shell", mystery ? MysteryColour : Weapons.Color(view.type), Vector3.one * 1.3f, 0f, glow: true);
                shell.transform.SetParent(view.spin, false);
                shell.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            }
            view.shell = shell.GetComponentsInChildren<Renderer>();
            var symbol = mystery ? Model(Weapon("Icon_Mystery"), "Icon")
                : icon >= 0 && icon < IconModels.Length ? Model(Weapon(IconModels[icon]), "Icon") : null;
            if (!symbol && mystery) symbol = QuestionMark();
            if (!symbol && !mystery) symbol = BuiltIcon(view.type);
            if (symbol) symbol.transform.SetParent(view.spin, false);
        }

        // ---------- Icons built from shapes (a power-up with no icon model) ----------

        /// <summary>
        /// A power-up's icon made of a few glowing shapes in its colour, about the size of the modelled ones (inside a
        /// 0.8 m box), readable from every side as the box turns: two arrows trading places, a crown, a hook, a ghost, a
        /// cloud, a box with a "!", an arrow up, a magnet, a framed mirror. Null for a type with none.
        /// </summary>
        GameObject BuiltIcon(WeaponType type)
        {
            Color color = Weapons.Color(type);
            Color dark = new(0.08f, 0.08f, 0.1f);
            var icon = new GameObject("Icon");
            icon.transform.SetParent(Root, false);
            void Part(PrimitiveType shape, Color c, Vector3 at, Vector3 size, float spin = 0f, bool glow = true, Vector3 turn = default)
            {
                var part = Shape(shape, "Part", c, size, 0f, glow);
                part.transform.SetParent(icon.transform, false);
                part.transform.localPosition = at;
                part.transform.localRotation = Quaternion.Euler(turn.x, turn.y, turn.z + spin);
            }
            // An arrow along +X (turned by spin about the view axis): a shaft and a head (a square on its corner).
            void Arrow(Vector3 at, float spin, float length)
            {
                var q = Quaternion.Euler(0f, 0f, spin);
                Part(PrimitiveType.Cube, color, at + q * new Vector3(-0.08f, 0f, 0f), new Vector3(length, 0.1f, 0.1f), spin);
                Part(PrimitiveType.Cube, color, at + q * new Vector3(length * 0.5f - 0.06f, 0f, 0f), new Vector3(0.22f, 0.22f, 0.1f), spin + 45f);
            }
            switch (type)
            {
                case WeaponType.Teleport: // two arrows, each the other's way: places traded
                    Arrow(new Vector3(0f, 0.15f, 0f), 0f, 0.5f);
                    Arrow(new Vector3(0f, -0.15f, 0f), 180f, 0.5f);
                    break;
                case WeaponType.Leader: // a crown: the leader is the target
                    Part(PrimitiveType.Cube, color, new Vector3(0f, -0.12f, 0f), new Vector3(0.6f, 0.16f, 0.2f));
                    for (int k = -1; k <= 1; k++)
                    {
                        Part(PrimitiveType.Cube, color, new Vector3(k * 0.22f, 0.04f, 0f), new Vector3(0.16f, 0.16f, 0.18f), 45f);
                        Part(PrimitiveType.Sphere, Color.white, new Vector3(k * 0.22f, 0.2f, 0f), Vector3.one * 0.09f);
                    }
                    break;
                case WeaponType.Hook: // a hook on a ring
                    Part(PrimitiveType.Cylinder, color, new Vector3(0.14f, 0.08f, 0f), new Vector3(0.08f, 0.2f, 0.08f));
                    Part(PrimitiveType.Sphere, color, new Vector3(0.14f, 0.32f, 0f), Vector3.one * 0.14f);
                    for (int k = 0; k <= 6; k++)
                    {
                        float a = Mathf.PI * k / 6f; // round the bottom from the shank (right) to the point (left)
                        Part(PrimitiveType.Cube, color, new Vector3(Mathf.Cos(a) * 0.14f, -0.12f - Mathf.Sin(a) * 0.14f, 0f),
                            new Vector3(0.09f, 0.09f, 0.09f), -a * Mathf.Rad2Deg);
                    }
                    Part(PrimitiveType.Cube, color, new Vector3(-0.17f, -0.02f, 0f), new Vector3(0.07f, 0.16f, 0.07f), -25f);
                    break;
                case WeaponType.Ghost: // a little sheet ghost with dark eyes, front and back
                    Part(PrimitiveType.Sphere, color, new Vector3(0f, 0.08f, 0f), new Vector3(0.46f, 0.46f, 0.4f));
                    Part(PrimitiveType.Cylinder, color, new Vector3(0f, -0.1f, 0f), new Vector3(0.46f, 0.12f, 0.4f));
                    for (int k = -1; k <= 1; k++)
                        Part(PrimitiveType.Sphere, color, new Vector3(k * 0.15f, -0.24f, 0f), new Vector3(0.16f, 0.14f, 0.16f));
                    foreach (float side in new[] { 1f, -1f })
                        for (int e = -1; e <= 1; e += 2)
                            Part(PrimitiveType.Sphere, dark, new Vector3(e * 0.09f, 0.12f, side * 0.18f), new Vector3(0.08f, 0.11f, 0.06f), glow: false);
                    break;
                case WeaponType.Smoke: // a cloud of puffs
                    Part(PrimitiveType.Sphere, color, new Vector3(-0.16f, -0.06f, 0f), Vector3.one * 0.3f);
                    Part(PrimitiveType.Sphere, color, new Vector3(0.04f, 0.08f, 0f), Vector3.one * 0.38f);
                    Part(PrimitiveType.Sphere, color, new Vector3(0.2f, -0.06f, 0f), Vector3.one * 0.28f);
                    Part(PrimitiveType.Sphere, Color.Lerp(color, Color.white, 0.4f), new Vector3(0f, -0.12f, 0.06f), new Vector3(0.5f, 0.18f, 0.3f));
                    break;
                case WeaponType.FakeBox: // a small box with a warning "!" on its faces
                    Part(PrimitiveType.Cube, color, Vector3.zero, Vector3.one * 0.42f, glow: false, turn: new Vector3(0f, 0f, 0f));
                    foreach (float side in new[] { 1f, -1f })
                    {
                        Part(PrimitiveType.Cube, Color.white, new Vector3(0f, 0.05f, side * 0.22f), new Vector3(0.07f, 0.2f, 0.02f));
                        Part(PrimitiveType.Cube, Color.white, new Vector3(0f, -0.12f, side * 0.22f), new Vector3(0.07f, 0.07f, 0.02f));
                    }
                    break;
                case WeaponType.Jump: // an arrow up off a springboard
                    Arrow(new Vector3(0f, 0.04f, 0f), 90f, 0.45f);
                    Part(PrimitiveType.Cube, color, new Vector3(0f, -0.28f, 0f), new Vector3(0.5f, 0.06f, 0.22f));
                    Part(PrimitiveType.Cube, Color.white, new Vector3(0f, -0.21f, 0f), new Vector3(0.3f, 0.04f, 0.16f), 8f);
                    break;
                case WeaponType.BoostThief: // a horseshoe magnet, its poles tipped white
                    Part(PrimitiveType.Cube, color, new Vector3(0f, -0.2f, 0f), new Vector3(0.48f, 0.14f, 0.16f));
                    foreach (float x in new[] { -0.17f, 0.17f })
                    {
                        Part(PrimitiveType.Cube, color, new Vector3(x, 0.02f, 0f), new Vector3(0.14f, 0.32f, 0.16f));
                        Part(PrimitiveType.Cube, Color.white, new Vector3(x, 0.23f, 0f), new Vector3(0.15f, 0.1f, 0.17f));
                    }
                    break;
                case WeaponType.Mirror: // a round mirror in a frame, a shine across it
                    Part(PrimitiveType.Cylinder, new Color(1f, 0.8f, 0.3f), Vector3.zero, new Vector3(0.62f, 0.02f, 0.62f), glow: false, turn: new Vector3(90f, 0f, 0f));
                    Part(PrimitiveType.Cylinder, color, Vector3.zero, new Vector3(0.52f, 0.03f, 0.52f), turn: new Vector3(90f, 0f, 0f));
                    foreach (float side in new[] { 1f, -1f })
                        Part(PrimitiveType.Cube, Color.white, new Vector3(0.04f, 0.04f, side * 0.035f), new Vector3(0.06f, 0.36f, 0.01f), -35f);
                    break;
                default:
                    Destroy(icon);
                    return null;
            }
            return icon;
        }

        /// <summary>A stand-in "?" (until its model comes): big bold text, facing both ways.</summary>
        GameObject QuestionMark()
        {
            var mark = new GameObject("Icon");
            mark.transform.SetParent(Root, false);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (int side = 0; side < 2; side++)
            {
                var face = new GameObject("Face").AddComponent<TextMesh>();
                face.transform.SetParent(mark.transform, false);
                face.transform.localRotation = Quaternion.Euler(0f, side * 180f, 0f);
                face.text = "?";
                face.font = font;
                face.fontSize = 96;
                face.characterSize = 0.12f;
                face.anchor = TextAnchor.MiddleCenter;
                face.fontStyle = FontStyle.Bold;
                face.color = Color.white;
                face.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
            return mark;
        }

        // ---------- Building the pieces ----------

        Transform Root
        {
            get
            {
                if (!root) root = new GameObject("CombatRaceShow");
                return root.transform;
            }
        }

        // Read when first shown, so outside this mode's maps none of them is in memory (see PartyArt).
        static GameObject Weapon(string file) => PartyArt.Instance ? PartyArt.Instance.GetWeapon(file) : null;

        GameObject Model(GameObject prefab, string name)
        {
            if (!prefab) return null;
            var go = Instantiate(prefab, Root);
            go.name = name;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            if (modelMaterial)
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = modelMaterial;
            return go;
        }

        /// <summary>A projectile gone: its exhaust's smoke left to thin out in the air, the rest away now.</summary>
        static void DestroyProjectile(GameObject go)
        {
            if (!go) return;
            var exhaust = go.transform.Find("FxExhaust");
            if (exhaust)
            {
                foreach (var light in exhaust.GetComponents<Light>()) Destroy(light);
                CarParty.Fx.FxEmitters.Release(exhaust.gameObject, 2f);
            }
            Destroy(go);
        }

        /// <summary>A stand-in shape (until the models come): a coloured primitive under a pivot, its base at <paramref name="lift"/>.</summary>
        GameObject Shape(PrimitiveType type, string name, Color color, Vector3 size, float lift = 0f, bool glow = false)
        {
            var pivot = new GameObject(name);
            pivot.transform.SetParent(Root, false);
            var shape = GameObject.CreatePrimitive(type);
            Destroy(shape.GetComponent<Collider>());
            shape.transform.SetParent(pivot.transform, false);
            shape.transform.localPosition = Vector3.up * lift;
            shape.transform.localScale = size;
            var material = glow ? Glow(color) : Lit(color);
            var renderer = shape.GetComponent<Renderer>();
            if (material) renderer.sharedMaterial = material;
            else renderer.enabled = false; // no material to draw it with: better unseen than pink
            return pivot;
        }

        /// <summary>
        /// A glowing material in <paramref name="color"/>: a copy of the project's FxGlow (never Shader.Find, which comes
        /// back empty in a build where nothing else uses that shader). Null if there is none to copy.
        /// </summary>
        Material Glow(Color color)
        {
            if (glowMaterials.TryGetValue(color, out var m) && m) return m;
            var source = glowBase;
            if (!source)
                foreach (var p in NetworkPlayer.All)
                    if (p && p.TryGetComponent(out CarParty.Fx.CarFx fx) && fx.GlowMaterial) { source = fx.GlowMaterial; break; }
            if (!source) return null;
            m = new Material(source) { name = "CombatGlow" };
            // FxGlow samples a soft round sprite; these shapes and trails want it solid.
            m.SetTexture("_BaseMap", Texture2D.whiteTexture);
            m.SetColor("_BaseColor", color);
            return glowMaterials[color] = m;
        }

        readonly Dictionary<Color, Material> litMaterials = new();

        /// <summary>A plain lit material in <paramref name="color"/>, a copy of the project's (see <see cref="Glow"/>).</summary>
        Material Lit(Color color)
        {
            if (litMaterials.TryGetValue(color, out var m) && m) return m;
            var source = shapeBase ? shapeBase : modelMaterial;
            if (!source) return Glow(color);
            m = new Material(source) { name = "CombatLit" };
            m.SetTexture("_BaseMap", Texture2D.whiteTexture);
            m.SetColor("_BaseColor", color);
            return litMaterials[color] = m;
        }

        void Clear()
        {
            foreach (var p in pickups) if (p.root) Destroy(p.root);
            pickups.Clear();
            ClearShow();
        }

        public override void OnDestroy()
        {
            Clear();
            if (root) Destroy(root);
            foreach (var m in glowMaterials.Values) if (m) Destroy(m);
            foreach (var m in litMaterials.Values) if (m) Destroy(m);
            base.OnDestroy();
        }
    }
}
