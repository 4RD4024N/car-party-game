using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Modes.Hud;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Modes
{
    /// <summary>The combat race on every machine: fire buttons and the show built from the host's events</summary>
    public partial class CombatRaceNet : NetworkBehaviour
    {
        public static readonly string[] IconModels =
        {
            "Icon_Rocket", "Icon_Homing", "Icon_Gun", "Icon_Mine", "Icon_Oil", "Icon_Shockwave", "Icon_Nitro", "Icon_Shield", "Icon_Emp",
            // missing models fall back to shapes
            "Icon_Teleport", "Icon_Leader", "Icon_Hook", "Icon_Ghost", "Icon_Smoke", "Icon_FakeBox", "Icon_Jump", "Icon_BoostThief", "Icon_Mirror",
            "Icon_Repair",
        };

        public static readonly string[] MountModels =
        {
            "Mount_Rocket", "Mount_Homing", "Mount_Gun", "Mount_Mine", "Mount_Oil", "Mount_Shockwave", "Mount_Nitro", "Mount_Shield", "Mount_Emp",
            // missing models fall back to shapes
            "Mount_Teleport", "Mount_Leader", "Mount_Hook", "Mount_Ghost", "Mount_Smoke", "Mount_FakeBox", "Mount_Jump", "Mount_BoostThief", "Mount_Mirror",
            "Mount_Repair",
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
            /// <summary>tossed: seconds since thrown, -1 if it stands where it always stood</summary>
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
            // drawn off its true path at first, so it leaves the launcher on the car
            public Vector3 lead; public float roll, size = 1f;
        }
        class DropView
        {
            public GameObject go; public WeaponType kind; public Vector3 from, to; public Quaternion rotation;
            public float age, leaving = -1f, rippled = -1f; public bool landed, armed; public int gushes; public Renderer[] oil, mine;
            /// <summary>beat: where the mine's warning light is in its beat (0..1)</summary>
            public float beat;
        }
        class GunView { public ulong shooter, target; public bool backward; public float left, nextShot; public CombatKit kit; }
        class ShieldView { public GameObject go; public ulong player; public float until, seconds; public WeaponType kind; public int warned; }
        class RingView
        {
            public Transform t; public Renderer[] renderers; public Color colour; public float age, life, size; public bool shuts;
            public Transform on; public Vector3 local; public Quaternion turn;
        }
        class TetherView
        {
            public LineRenderer line; public WeaponType kind; public ulong from, to; public bool backward, caught, landed;
            public float age, life, range, width; public CombatKit kit; public Transform head; public Vector3 headSize; public Transform[] orbs;
        }
        class GhostView { public NetworkPlayer car; public float until; public bool ended; public Renderer[] renderers; public CarParty.Fx.CarShell shell; }
        class ShellView { public NetworkPlayer car; public CarParty.Fx.CarShell shell; public float age; }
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
        readonly Dictionary<ulong, CombatKit> kits = new();
        readonly List<(ulong car, CombatKit kit)> spent = new();
        readonly List<TetherView> tethers = new();
        readonly List<GhostView> ghosts = new();
        readonly List<ShellView> shells = new();
        readonly Dictionary<int, SmokeView> smokes = new();
        readonly Dictionary<int, PickupView> fakes = new();
        readonly Dictionary<NetworkPlayer, Collider[]> carColliders = new();
        readonly Dictionary<Color, Material> glowMaterials = new();
        GameObject root;
        float nextLockBeep;
        float lockDistance = -1f;
        bool lockFromBehind, lockLeader, underFire;
        // 0 clear .. 1 blind, and until when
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

        static bool FirePressed => !CarInput.Blocked && Controls.KeyBindings.WasPressed("Fire");

        static bool FireBackPressed => !CarInput.Blocked && Controls.KeyBindings.WasPressed("FireBack");

        readonly ItemKey itemKey = new();

        /// <summary>The local player is throwing away the power-up in hand: how far the key's hold is, 0 .. 1.</summary>
        public float DiscardProgress => itemKey.Progress;

        // tap: the two power-ups change places; hold: the one in hand is gone
        void ReadItemKey(NetworkPlayer local, bool fired)
        {
            if (CarInput.Blocked || fired)
            {
                itemKey.Cancel();
                return;
            }
            var hand = Weapons.FromName(local.Badge);
            switch (itemKey.Update(Controls.KeyBindings.WasPressed("SwapItem"), Controls.KeyBindings.IsPressed("SwapItem"), hand, Time.deltaTime))
            {
                case ItemKey.Does.Swap when Weapons.SpareFromName(local.Badge) != WeaponType.None:
                    SwapRpc();
                    SoundBank.PlayUi(SoundBank.UiClick, 0.6f);
                    break;
                case ItemKey.Does.Discard:
                    DiscardRpc((byte)hand);
                    SoundBank.PlayUi(SoundBank.UiSwoosh, 0.7f);
                    break;
            }
        }

        [Rpc(SendTo.Server)]
        void DiscardRpc(byte type, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            foreach (var p in NetworkPlayer.All)
                if (p && p.OwnerClientId == sender && !p.IsBot)
                {
                    if (mode) mode.OnDiscard(p, (WeaponType)type);
                    return;
                }
        }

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
        // user: the car whose kit plays; with a mirror it is neither end of an EMP or a theft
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
        public void Repair(ulong player) => RepairRpc(player);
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
            // always redressed: a box can go from a known power-up to "?" with the same kind byte twice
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

        void Update()
        {
            if (Active && NetworkPlayer.Local && NetworkPlayer.Local.IsInWorld)
            {
                bool ahead = FirePressed, behind = !ahead && FireBackPressed;
                if (ahead || behind) FireRpc(behind);
                ReadItemKey(NetworkPlayer.Local, ahead || behind);
            }
            else itemKey.Cancel();

            float dt = Time.deltaTime;
            float time = Time.time;
            foreach (var view in pickups)
                if (view.root.activeSelf) Hover(view, time);
            foreach (var view in fakes.Values)
                if (view.root)
                {
                    Hover(view, time);
                    TossIn(view, dt);
                }

            UpdateShow(dt, time);
            UpdateThreats(dt);
        }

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
                lockAt = p.position;
                lockLeader = p.kind == WeaponType.Leader;
                lockFromBehind = Vector3.Dot(local.transform.forward, p.position - position) < 0f;
            }
            foreach (var g in guns)
                if (g.target == me && g.left > 0f) underFire = true;

            if (lockDistance < 0f) return;
            nextLockBeep -= dt;
            if (nextLockBeep > 0f) return;
            // 2/s far off, 10/s about to hit
            float near = HudThreat.NearAt(lockDistance);
            nextLockBeep = lockBeepEvery = HudThreat.Interval(near);
            // heard from the side it comes from: a few metres off the ear, so that it is as loud from far away
            var ear = Camera.main;
            Vector3 way = Vector3.ProjectOnPlane(lockAt - position, Vector3.up).normalized;
            if (ear) SoundBank.PlayAt(SoundBank.HomingLock, ear.transform.position + way * 3f, 0.4f);
            else SoundBank.Play2D(SoundBank.HomingLock, 0.35f);
            Controls.Rumble.Add(0.05f + 0.25f * near, 0.1f + 0.4f * near, 0.06f);
        }

        float lockBeepEvery = 0.5f;
        Vector3 lockAt;

        /// <summary>What is after the local car, for the arcs round it: homing rockets, and whoever is shooting at it.</summary>
        public void FillThreats(NetworkPlayer local, List<HudThreat> into)
        {
            ulong me = local.NetworkObjectId;
            Vector3 position = AimPoint(local);
            float beat = 1f - Mathf.Clamp01(nextLockBeep / lockBeepEvery);
            foreach (var p in projectiles.Values)
            {
                if ((p.kind != WeaponType.Homing && p.kind != WeaponType.Leader) || p.target != me || !p.go) continue;
                into.Add(new HudThreat
                {
                    Icon = HudIcon.Rocket, Look = p.kind == WeaponType.Leader ? HudThreatLook.Leader : HudThreatLook.Chasing,
                    Position = p.position, Near = HudThreat.NearAt(Vector3.Distance(p.position, position)), Beat = beat,
                });
            }
            foreach (var g in guns)
            {
                if (g.target != me || g.left <= 0f) continue;
                var by = Find(g.shooter);
                if (by) into.Add(new HudThreat { Icon = HudIcon.Gun, Look = HudThreatLook.Hitting, Position = by.transform.position, Near = 0.5f, Beat = Mathf.Repeat(Time.time * 3f, 1f) });
            }
        }

        /// <summary>Distance (m) to a homing rocket after the local car; -1: none</summary>
        public float LockDistance => lockDistance;
        public bool LockFromBehind => lockFromBehind;
        public bool LockLeader => lockLeader;
        public bool UnderFire => underFire;

        /// <summary>What guards the player now (Shield, Mirror, Ghost or None) and the share of its time left, 1 to 0</summary>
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

        // the HUD owns the held power-up and warnings; only world labels and the smoke grey live here
        void LateUpdate()
        {
            var local = NetworkPlayer.Local;
            if (!Active || !local || !local.IsInWorld) return;
            DrawLockMarkers(local);
            // rolling smoke over the picture; the flat grey only where that cannot be drawn
            if (smokeAmount > 0.01f && !CarParty.Fx.ScreenFeel.Smoke(smokeAmount)) CarParty.UI.WorldLabels.SetSmoke(smokeAmount);
        }

        // shooter's screen only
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

        void Bracket(NetworkPlayer car, string label, bool locked) => CarParty.UI.WorldLabels.AddMark(AimPoint(car), label, locked);

        /// <summary>The closest car in a cone in front of (or behind) from; same rule on the host and the shooter's screen</summary>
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

        // in the car's own space, so a tilted car keeps its roof on top
        static Bounds BodyBounds(NetworkPlayer car)
        {
            var body = car.transform.Find("Body");
            Bounds bounds = default;
            bool any = false;
            // from the meshes' own boxes, corner by corner into the car's frame: the renderers' world boxes are axis-aligned,
            // so a car turned across the world gave a skewed box and the tail's kit and the nitro jets hung in the air behind it
            if (body)
                foreach (var r in body.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!CarVisuals.IsShell(r.name) || !r.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) continue;
                    var b = filter.sharedMesh.bounds;
                    var toCar = car.transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
                    for (int c = 0; c < 8; c++)
                    {
                        var corner = toCar.MultiplyPoint3x4(new Vector3(
                            (c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z));
                        if (!any) bounds = new Bounds(corner, Vector3.zero); else bounds.Encapsulate(corner);
                        any = true;
                    }
                }
            return any ? bounds : new Bounds(new Vector3(0f, 0.8f, 0f), new Vector3(1.8f, 1.4f, 4f));
        }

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
                    for (int i = 0; i < 3; i++)
                        Add(PrimitiveType.Cylinder, i % 2 == 0 ? c : dark, new Vector3(0.35f, 0.04f, 0.35f), new Vector3(0f, 0.08f + i * 0.09f, -0.25f), Vector3.zero);
                    Add(PrimitiveType.Cube, dark, new Vector3(0.55f, 0.05f, 0.4f), new Vector3(0f, 0.36f, -0.25f), Vector3.zero);
                    break;
                case WeaponType.BoostThief:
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
                case WeaponType.Repair:
                    Add(PrimitiveType.Cube, c, new Vector3(0.6f, 0.3f, 0.35f), new Vector3(0f, 0.15f, 0f), Vector3.zero);
                    Add(PrimitiveType.Cube, Color.white, new Vector3(0.06f, 0.18f, 0.37f), new Vector3(0f, 0.15f, 0f), Vector3.zero);
                    Add(PrimitiveType.Cube, Color.white, new Vector3(0.18f, 0.06f, 0.37f), new Vector3(0f, 0.15f, 0f), Vector3.zero);
                    break;
            }
            return kit;
        }

        /// <summary>One projectile step, same on the host and in the show; reports a wall, building or hillside in the way</summary>
        public static void Step(ref Vector3 position, ref Vector3 velocity, Vector3? aim, float dt, out bool hitWorld, out Vector3 hitPoint)
        {
            float speed = velocity.magnitude;
            bool closeAim = false;
            if (aim.HasValue)
            {
                Vector3 want = aim.Value - position;
                float dist = want.magnitude;
                if (dist > 0.1f)
                {
                    // tighten turn rate as the missile closes in so it dives into the car instead of orbiting it
                    float close = Mathf.InverseLerp(25f, 4f, dist);
                    float turnDeg = Mathf.Lerp(Weapons.HomingTurn, 720f, close);
                    velocity = Vector3.RotateTowards(velocity, (want / dist) * speed, turnDeg * Mathf.Deg2Rad * dt, 0f);
                }
                closeAim = dist < 35f;
            }

            Vector3 flat = new(velocity.x, 0f, velocity.z);
            Vector3 flatDir = flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.forward;
            bool hasGround = GroundBelow(position, 8f, out float ground);
            // peek ahead so rockets climb uphill ramps instead of slamming into the slope
            if (GroundBelow(position + flatDir * 4f, 8f, out float aheadGround))
                ground = hasGround ? Mathf.Max(ground, aheadGround) : aheadGround;
            else if (!hasGround)
                ground = float.NegativeInfinity;

            if (ground > float.NegativeInfinity)
            {
                if (closeAim)
                {
                    // when diving onto a target, follow the target's 3D height and only keep clear of the road surface
                    float floor = ground + 0.55f;
                    if (position.y < floor || position.y + velocity.y * dt < floor)
                    {
                        float climb = Mathf.Clamp((floor - position.y) * 10f, 0f, speed * 0.65f);
                        velocity = flatDir * Mathf.Sqrt(Mathf.Max(0f, speed * speed - climb * climb)) + Vector3.up * climb;
                    }
                }
                else
                {
                    float climb = Mathf.Clamp((ground + Weapons.FlyHeight - position.y) * 10f, -speed * 0.65f, speed * 0.65f);
                    velocity = flatDir * Mathf.Sqrt(Mathf.Max(0f, speed * speed - climb * climb)) + Vector3.up * climb;
                }
            }

            Vector3 next = position + velocity * dt;
            hitWorld = Blocked(position, next, out hitPoint);
            position = hitWorld ? hitPoint : next;
        }

        static readonly RaycastHit[] Hits = new RaycastHit[12];

        static bool IsCar(Collider c) => c.attachedRigidbody && c.attachedRigidbody.GetComponent<CarController>();

        public static bool GroundBelow(Vector3 position, float depth, out float height) =>
            GroundBelow(position, depth, out height, out _);

        /// <summary>Height and slope of the ground under position (never a car)</summary>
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

        // ghosts pass through cars; solid again once apart (else the solver throws them), or after a few seconds
        void UpdateGhosts(float time)
        {
            for (int i = ghosts.Count - 1; i >= 0; i--)
            {
                var g = ghosts[i];
                bool over = time >= g.until;
                float rate = g.until - time < 1f ? 16f : 8f;
                bool hide = !over && g.car && Mathf.Repeat(time * rate, 1f) < 0.35f;
                var light = CarParty.Fx.CarShell.Body;
                if (light && !over && g.car)
                {
                    // made of light for as long as it is a ghost (its own paint hidden); the blink is a dip in the light
                    g.shell ??= new CarParty.Fx.CarShell(g.car.gameObject);
                    g.shell.Draw(light, GhostLight, hide ? 0.4f : 1f);
                    hide = true;
                }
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
                    if (IsGhost(p, time)) continue;
                    bool apart = Vector3.Distance(p.transform.position, g.car.transform.position) > 6f || time > g.until + 3f;
                    if (apart) Collide(g.car, p, true);
                    else waiting = true;
                }
                if (over && !waiting) ghosts.RemoveAt(i);
            }
        }

        static Material cloudMaterial;

        // the smoke bomb's own copy of the lit smoke (CarParty/Fx Smoke): a wall to hide behind, so it barely tears open with age
        // (only its rim frays), rolls in bigger, heavier billows and meets the ground over a longer fade. null on any other shader
        static Material CloudMaterial(Material smoke)
        {
            if (cloudMaterial) return cloudMaterial;
            if (!smoke || smoke.shader.name != "CarParty/Fx Smoke") return null;
            cloudMaterial = new Material(smoke) { name = "SmokeBombCloud" };
            cloudMaterial.SetFloat("_Erosion", 0.35f);
            cloudMaterial.SetFloat("_ErosionSoft", 0.4f);
            cloudMaterial.SetFloat("_Warp", 0.09f);
            cloudMaterial.SetFloat("_NoiseScale", 2.4f);
            cloudMaterial.SetFloat("_NoiseScroll", 0.2f);
            cloudMaterial.SetFloat("_Bump", 1f);
            cloudMaterial.SetFloat("_Wrap", 0.8f);
            cloudMaterial.SetFloat("_Scatter", 0.8f);
            cloudMaterial.SetFloat("_SoftDistance", 2.5f);
            return cloudMaterial;
        }

        static readonly Color GhostLight = new(0.55f, 0.85f, 1.25f);
        const float GateShell = 0.55f;

        // a swapped car comes out of the gate wrapped in the gate's light, which burns off it from the ground up
        void UpdateShells(float dt)
        {
            var light = CarParty.Fx.CarShell.Overlay;
            var colour = Weapons.Color(WeaponType.Teleport) * 1.6f;
            for (int i = shells.Count - 1; i >= 0; i--)
            {
                var s = shells[i];
                s.age += dt;
                if (!light || !s.car || s.age >= GateShell)
                {
                    shells.RemoveAt(i);
                    continue;
                }
                s.shell.Draw(light, colour, 1f, s.age / GateShell);
            }
        }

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
            var cloud = CloudMaterial(system.GetComponent<ParticleSystemRenderer>().sharedMaterial);
            if (cloud) system.GetComponent<ParticleSystemRenderer>().sharedMaterial = cloud;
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
            // slow churn: the cloud rolls in place instead of sitting as still cards
            var churn = system.noise;
            churn.enabled = true;
            churn.strength = 0.5f;
            churn.frequency = 0.15f;
            churn.scrollSpeed = 0.25f;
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
            // a blast shoves away, sharp only close in
            float k = 1f - d / range;
            CameraShake.Push(local.transform.position - point, strength * k);
            CameraShake.Hit(strength * 0.7f * k * k);
        }

        static readonly Color MysteryColour = new(1f, 0.78f, 0.17f);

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
                // a fake (the only box that is thrown) wears the same glow with two small tells
                tint.SetFloat("_Fake", view.tossed >= 0f ? 1f : 0f);
                var glowing = PickupMaterial();
                foreach (var r in shell.GetComponentsInChildren<Renderer>())
                {
                    if (glowing) r.sharedMaterial = glowing;
                    r.SetPropertyBlock(tint);
                }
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

        Material pickupMaterial;

        // the boxes' glowing shell (CarParty/Fx Pickup) on the models' palette; null without the shader (the plain palette then)
        Material PickupMaterial()
        {
            if (pickupMaterial) return pickupMaterial;
            var shader = Shader.Find("CarParty/Fx Pickup");
            if (!shader || !shader.isSupported || !modelMaterial) return null;
            pickupMaterial = new Material(shader) { name = "PickupShell" };
            if (modelMaterial.HasProperty("_BaseMap")) pickupMaterial.SetTexture("_BaseMap", modelMaterial.GetTexture("_BaseMap"));
            return pickupMaterial;
        }

        Material mineMaterial, ringMaterial, ropeMaterial, hoseMaterial, orbMaterial;

        // a ball of stolen charge (CarParty/Fx Orb); null without the shader
        Material OrbMaterial(Color colour)
        {
            if (orbMaterial) return orbMaterial;
            var shader = Shader.Find("CarParty/Fx Orb");
            if (!shader || !shader.isSupported) return null;
            orbMaterial = new Material(shader) { name = "ChargeOrb" };
            orbMaterial.SetColor("_BaseColor", colour * 1.6f);
            return orbMaterial;
        }

        // the mine's casing with its warning light (CarParty/Fx Pickup as a mine); null without the shader
        Material MineMaterial()
        {
            if (mineMaterial) return mineMaterial;
            var shader = Shader.Find("CarParty/Fx Pickup");
            if (!shader || !shader.isSupported || !modelMaterial) return null;
            mineMaterial = new Material(shader) { name = "MineCasing" };
            if (modelMaterial.HasProperty("_BaseMap")) mineMaterial.SetTexture("_BaseMap", modelMaterial.GetTexture("_BaseMap"));
            mineMaterial.SetFloat("_Mine", 1f);
            mineMaterial.SetFloat("_Glow", 3.2f);
            return mineMaterial;
        }

        // the rings of force (CarParty/Fx Energy Ring): one for all, each tinted by its own block; null without the shader
        Material RingMaterial()
        {
            if (ringMaterial) return ringMaterial;
            var shader = Shader.Find("CarParty/Fx Energy Ring");
            if (!shader || !shader.isSupported) return null;
            return ringMaterial = new Material(shader) { name = "ForceRing" };
        }

        // a tether's line (CarParty/Fx Tether): the grapnel's steel cable, or the boost thief's hose of light; null without the shader
        Material TetherMaterial(bool hose, Color colour)
        {
            if (hose ? hoseMaterial : ropeMaterial) return hose ? hoseMaterial : ropeMaterial;
            var shader = Shader.Find("CarParty/Fx Tether");
            if (!shader || !shader.isSupported) return null;
            var material = new Material(shader) { name = hose ? "TetherHose" : "TetherCable" };
            if (hose)
            {
                material.SetFloat("_Energy", 1f);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                material.SetColor("_Color", new Color(2.2f, 2.2f, 2.2f, 1f));
                return hoseMaterial = material;
            }
            material.SetColor("_Color", Color.Lerp(new Color(0.62f, 0.64f, 0.68f), colour, 0.2f));
            return ropeMaterial = material;
        }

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
            void Arrow(Vector3 at, float spin, float length)
            {
                var q = Quaternion.Euler(0f, 0f, spin);
                Part(PrimitiveType.Cube, color, at + q * new Vector3(-0.08f, 0f, 0f), new Vector3(length, 0.1f, 0.1f), spin);
                Part(PrimitiveType.Cube, color, at + q * new Vector3(length * 0.5f - 0.06f, 0f, 0f), new Vector3(0.22f, 0.22f, 0.1f), spin + 45f);
            }
            switch (type)
            {
                case WeaponType.Teleport:
                    Arrow(new Vector3(0f, 0.15f, 0f), 0f, 0.5f);
                    Arrow(new Vector3(0f, -0.15f, 0f), 180f, 0.5f);
                    break;
                case WeaponType.Leader:
                    Part(PrimitiveType.Cube, color, new Vector3(0f, -0.12f, 0f), new Vector3(0.6f, 0.16f, 0.2f));
                    for (int k = -1; k <= 1; k++)
                    {
                        Part(PrimitiveType.Cube, color, new Vector3(k * 0.22f, 0.04f, 0f), new Vector3(0.16f, 0.16f, 0.18f), 45f);
                        Part(PrimitiveType.Sphere, Color.white, new Vector3(k * 0.22f, 0.2f, 0f), Vector3.one * 0.09f);
                    }
                    break;
                case WeaponType.Hook:
                    Part(PrimitiveType.Cylinder, color, new Vector3(0.14f, 0.08f, 0f), new Vector3(0.08f, 0.2f, 0.08f));
                    Part(PrimitiveType.Sphere, color, new Vector3(0.14f, 0.32f, 0f), Vector3.one * 0.14f);
                    for (int k = 0; k <= 6; k++)
                    {
                        float a = Mathf.PI * k / 6f;
                        Part(PrimitiveType.Cube, color, new Vector3(Mathf.Cos(a) * 0.14f, -0.12f - Mathf.Sin(a) * 0.14f, 0f),
                            new Vector3(0.09f, 0.09f, 0.09f), -a * Mathf.Rad2Deg);
                    }
                    Part(PrimitiveType.Cube, color, new Vector3(-0.17f, -0.02f, 0f), new Vector3(0.07f, 0.16f, 0.07f), -25f);
                    break;
                case WeaponType.Ghost:
                    Part(PrimitiveType.Sphere, color, new Vector3(0f, 0.08f, 0f), new Vector3(0.46f, 0.46f, 0.4f));
                    Part(PrimitiveType.Cylinder, color, new Vector3(0f, -0.1f, 0f), new Vector3(0.46f, 0.12f, 0.4f));
                    for (int k = -1; k <= 1; k++)
                        Part(PrimitiveType.Sphere, color, new Vector3(k * 0.15f, -0.24f, 0f), new Vector3(0.16f, 0.14f, 0.16f));
                    foreach (float side in new[] { 1f, -1f })
                        for (int e = -1; e <= 1; e += 2)
                            Part(PrimitiveType.Sphere, dark, new Vector3(e * 0.09f, 0.12f, side * 0.18f), new Vector3(0.08f, 0.11f, 0.06f), glow: false);
                    break;
                case WeaponType.Smoke:
                    Part(PrimitiveType.Sphere, color, new Vector3(-0.16f, -0.06f, 0f), Vector3.one * 0.3f);
                    Part(PrimitiveType.Sphere, color, new Vector3(0.04f, 0.08f, 0f), Vector3.one * 0.38f);
                    Part(PrimitiveType.Sphere, color, new Vector3(0.2f, -0.06f, 0f), Vector3.one * 0.28f);
                    Part(PrimitiveType.Sphere, Color.Lerp(color, Color.white, 0.4f), new Vector3(0f, -0.12f, 0.06f), new Vector3(0.5f, 0.18f, 0.3f));
                    break;
                case WeaponType.FakeBox:
                    Part(PrimitiveType.Cube, color, Vector3.zero, Vector3.one * 0.42f, glow: false, turn: new Vector3(0f, 0f, 0f));
                    foreach (float side in new[] { 1f, -1f })
                    {
                        Part(PrimitiveType.Cube, Color.white, new Vector3(0f, 0.05f, side * 0.22f), new Vector3(0.07f, 0.2f, 0.02f));
                        Part(PrimitiveType.Cube, Color.white, new Vector3(0f, -0.12f, side * 0.22f), new Vector3(0.07f, 0.07f, 0.02f));
                    }
                    break;
                case WeaponType.Jump:
                    Arrow(new Vector3(0f, 0.04f, 0f), 90f, 0.45f);
                    Part(PrimitiveType.Cube, color, new Vector3(0f, -0.28f, 0f), new Vector3(0.5f, 0.06f, 0.22f));
                    Part(PrimitiveType.Cube, Color.white, new Vector3(0f, -0.21f, 0f), new Vector3(0.3f, 0.04f, 0.16f), 8f);
                    break;
                case WeaponType.BoostThief:
                    Part(PrimitiveType.Cube, color, new Vector3(0f, -0.2f, 0f), new Vector3(0.48f, 0.14f, 0.16f));
                    foreach (float x in new[] { -0.17f, 0.17f })
                    {
                        Part(PrimitiveType.Cube, color, new Vector3(x, 0.02f, 0f), new Vector3(0.14f, 0.32f, 0.16f));
                        Part(PrimitiveType.Cube, Color.white, new Vector3(x, 0.23f, 0f), new Vector3(0.15f, 0.1f, 0.17f));
                    }
                    break;
                case WeaponType.Mirror:
                    Part(PrimitiveType.Cylinder, new Color(1f, 0.8f, 0.3f), Vector3.zero, new Vector3(0.62f, 0.02f, 0.62f), glow: false, turn: new Vector3(90f, 0f, 0f));
                    Part(PrimitiveType.Cylinder, color, Vector3.zero, new Vector3(0.52f, 0.03f, 0.52f), turn: new Vector3(90f, 0f, 0f));
                    foreach (float side in new[] { 1f, -1f })
                        Part(PrimitiveType.Cube, Color.white, new Vector3(0.04f, 0.04f, side * 0.035f), new Vector3(0.06f, 0.36f, 0.01f), -35f);
                    break;
                case WeaponType.Repair:
                    Part(PrimitiveType.Cube, color, Vector3.zero, new Vector3(0.6f, 0.2f, 0.16f));
                    Part(PrimitiveType.Cube, color, Vector3.zero, new Vector3(0.2f, 0.6f, 0.16f));
                    break;
                default:
                    Destroy(icon);
                    return null;
            }
            return icon;
        }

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

        Transform Root
        {
            get
            {
                if (!root) root = new GameObject("CombatRaceShow");
                return root.transform;
            }
        }

        // read on first show so other maps never load them (PartyArt)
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
            else renderer.enabled = false;
            return pivot;
        }

        // copy of the project's FxGlow, never Shader.Find (empty in a build where nothing else uses it)
        Material Glow(Color color)
        {
            if (glowMaterials.TryGetValue(color, out var m) && m) return m;
            var source = glowBase;
            if (!source)
                foreach (var p in NetworkPlayer.All)
                    if (p && p.TryGetComponent(out CarParty.Fx.CarFx fx) && fx.GlowMaterial) { source = fx.GlowMaterial; break; }
            if (!source) return null;
            m = new Material(source) { name = "CombatGlow" };
            // FxGlow samples a soft round sprite; these want it solid
            m.SetTexture("_BaseMap", Texture2D.whiteTexture);
            m.SetColor("_BaseColor", color);
            return glowMaterials[color] = m;
        }

        readonly Dictionary<Color, Material> litMaterials = new();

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
            if (pickupMaterial) Destroy(pickupMaterial);
            if (mineMaterial) Destroy(mineMaterial);
            if (ringMaterial) Destroy(ringMaterial);
            if (ropeMaterial) Destroy(ropeMaterial);
            if (hoseMaterial) Destroy(hoseMaterial);
            if (orbMaterial) Destroy(orbMaterial);
            base.OnDestroy();
        }
    }
}
