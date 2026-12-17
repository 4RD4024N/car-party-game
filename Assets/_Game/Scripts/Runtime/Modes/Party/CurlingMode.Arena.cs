using System.Collections.Generic;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Car curling's sky sheet (built in code on every machine) and the one camera everybody watches the throw through</summary>
    public partial class CurlingMode
    {
        static readonly Color Ice = new(0.86f, 0.94f, 1f);
        static readonly Color IceSide = new(0.5f, 0.76f, 0.95f);
        static readonly Color LaneAsphalt = new(0.27f, 0.31f, 0.38f);
        static readonly Color Bench = new(0.8f, 0.78f, 0.72f);
        static readonly Color Bumper = new(0.13f, 0.32f, 0.78f);
        static readonly Color Cap = new(0.95f, 0.95f, 0.93f);
        static readonly Color LineWhite = new(0.92f, 0.92f, 0.9f);
        static readonly Color LineYellow = new(1f, 0.8f, 0.1f);
        static readonly Color RingBlue = new(0.12f, 0.4f, 0.92f);
        static readonly Color RingRed = new(0.9f, 0.2f, 0.24f);
        static readonly Color RingWhite = new(0.97f, 0.97f, 0.97f);
        static readonly Color Granite = new(0.45f, 0.47f, 0.53f);
        static readonly Color ShotGold = new(1f, 0.78f, 0.2f);

        Transform root;
        Material releaseGlow, shotGlow;
        Transform shotMark;

        protected override bool BuildsMap => true;

        protected override void BuildMap()
        {
            root = ArenaKit.Root("CurlingSheet");
            var registry = Surfaces.DriveSurfaces.Registry;
            void Ground(GameObject go, string surface)
            {
                var found = registry ? registry.Find(surface) : null;
                if (found) Surfaces.DriveSurfaceTag.Set(go, found);
                else Debug.LogError($"[Curling] No drive surface named {surface}.");
            }

            // floors: the ice sheet, the run-up lane, the bench behind it; thick slabs so the sheet reads from afar
            Ground(ArenaKit.Box(root, "CurlingIce", W(0f, -2f, SheetEnd * 0.5f), new Vector3(SheetHalf * 2f + 2f, 4f, SheetEnd), Ice), "Ice");
            Ground(ArenaKit.Box(root, "CurlingLane", W(0f, -2f, LaneStart * 0.5f), new Vector3(LaneHalf * 2f + 1f, 4f, -LaneStart), LaneAsphalt), "Asphalt");
            Ground(ArenaKit.Box(root, "CurlingBench", W(0f, -2f, LaneStart - 10f), new Vector3(38f, 4f, 20f), Bench), "Concrete");
            ArenaKit.Box(root, "IceSkirt", W(0f, -4.5f, SheetEnd * 0.5f), new Vector3(SheetHalf * 2f + 2.6f, 1.2f, SheetEnd + 0.6f), IceSide, collider: false);

            // bumpers: down both sides of the sheet, across its front corners, along the lane and round the bench
            Wall(W(-SheetHalf - 0.5f, 0f, SheetEnd * 0.5f), new Vector3(1f, 1.2f, SheetEnd));
            Wall(W(SheetHalf + 0.5f, 0f, SheetEnd * 0.5f), new Vector3(1f, 1.2f, SheetEnd));
            float corner = SheetHalf + 1f - LaneHalf - 0.5f;
            Wall(W(-(LaneHalf + 0.5f + corner * 0.5f), 0f, -0.5f), new Vector3(corner, 1.2f, 1f));
            Wall(W(LaneHalf + 0.5f + corner * 0.5f, 0f, -0.5f), new Vector3(corner, 1.2f, 1f));
            Wall(W(-LaneHalf - 0.5f, 0f, LaneStart * 0.5f), new Vector3(1f, 1.2f, -LaneStart));
            Wall(W(LaneHalf + 0.5f, 0f, LaneStart * 0.5f), new Vector3(1f, 1.2f, -LaneStart));
            Wall(W(0f, 0f, LaneStart), new Vector3(38f, 1.2f, 1f));
            Wall(W(0f, 0f, LaneStart - 20f), new Vector3(38f, 1.2f, 1f));
            Wall(W(-19.5f, 0f, LaneStart - 10f), new Vector3(1f, 1.2f, 21f));
            Wall(W(19.5f, 0f, LaneStart - 10f), new Vector3(1f, 1.2f, 21f));

            // the house: blue, white, red rings and the button, each a hair above the last
            Ring(HouseRadius * 2f, 0.01f, RingBlue);
            Ring(8f * 2f, 0.02f, RingWhite);
            Ring(4f * 2f, 0.03f, RingRed);
            Ring(1.5f * 2f, 0.04f, RingWhite);

            var flat = new FlatMarks();
            flat.Add(LineYellow, W(0f, 0.02f, FarHog), SheetHalf * 2f, 0.6f);
            flat.Add(LineWhite, W(0f, 0.06f, BackLine), SheetHalf * 2f, 0.3f);
            flat.Add(LineWhite, W(0f, 0.06f, ButtonZ), SheetHalf * 2f, 0.2f);
            flat.Add(LineWhite, W(0f, 0.06f, (FarHog + BackLine) * 0.5f), 0.2f, BackLine - FarHog);
            flat.Add(LineWhite, W(-LaneHalf + 0.6f, 0.02f, LaneStart * 0.5f), 0.25f, -LaneStart);
            flat.Add(LineWhite, W(LaneHalf - 0.6f, 0.02f, LaneStart * 0.5f), 0.25f, -LaneStart);
            flat.Add(LineWhite, W(0f, 0.02f, StartZ - 3f), LaneHalf * 2f - 1.2f, 0.4f);
            flat.Add(LineYellow, W(0f, 0.02f, 0f), SheetHalf * 2f, 0.8f);
            flat.Build(root);

            // the release line glows while a car runs up at it
            releaseGlow = ArenaKit.Glow(new Color(LineYellow.r, LineYellow.g, LineYellow.b, 0.5f), 2f);
            var glow = ArenaKit.Box(root, "ReleaseGlow", W(0f, 0.05f, 0f), new Vector3(LaneHalf * 2f, 0.06f, 1.1f), LineYellow, collider: false);
            Quiet(glow).sharedMaterial = releaseGlow;

            // the shot stone (closest to the button) stands on a gold disc
            shotGlow = ArenaKit.Glow(new Color(ShotGold.r, ShotGold.g, ShotGold.b, 0.55f), 1.6f);
            var shot = ArenaKit.Cylinder(root, "ShotStone", W(0f, 0.08f, ButtonZ), 5.5f, 0.04f, ShotGold);
            Quiet(shot).sharedMaterial = shotGlow;
            shotMark = shot.transform;
            shot.SetActive(false);

            // landmarks: a giant curling stone either side of the house
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (SheetHalf + 15f);
                ArenaKit.Box(root, "StonePlinth", W(x, -2.5f, ButtonZ), new Vector3(15f, 5f, 15f), IceSide, collider: false);
                ArenaKit.Cylinder(root, "GiantStone", W(x, 2.2f, ButtonZ), 11f, 4.4f, Granite);
                ArenaKit.Cylinder(root, "GiantStoneBand", W(x, 2.2f, ButtonZ), 11.3f, 1f, side < 0f ? RingRed : RingBlue);
                ArenaKit.Box(root, "GiantStoneHandlePost", W(x, 5f, ButtonZ + 1.6f), new Vector3(1.3f, 1.4f, 1.3f), side < 0f ? RingRed : RingBlue, collider: false);
                ArenaKit.Box(root, "GiantStoneHandle", W(x, 5.9f, ButtonZ - 0.6f), new Vector3(1.3f, 1f, 5.6f), side < 0f ? RingRed : RingBlue, collider: false);
            }

            Decorate();
        }

        void Wall(Vector3 foot, Vector3 size)
        {
            ArenaKit.Box(root, "Bumper", foot + Vector3.up * size.y * 0.5f, size, Bumper);
            ArenaKit.Box(root, "BumperCap", foot + Vector3.up * (size.y + 0.06f), new Vector3(size.x + 0.1f, 0.12f, size.z + 0.1f), Cap, collider: false);
        }

        void Ring(float diameter, float height, Color color) =>
            Quiet(ArenaKit.Cylinder(root, "HouseRing", Button + Vector3.up * height, diameter, 0.02f, color));

        static Renderer Quiet(GameObject shape)
        {
            var renderer = shape.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }

        protected override void ClearMap()
        {
            ClearDecor();
            if (releaseGlow) Destroy(releaseGlow);
            if (shotGlow) Destroy(shotGlow);
            releaseGlow = shotGlow = null;
            if (root) Destroy(root.gameObject);
            root = null;
            shotMark = null;
        }

        readonly List<NetworkPlayer> shownHouse = new();

        void Update()
        {
            if (!root) return;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool live = net && gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd
                        && net.CellCount == CellTotal;
            if (releaseGlow)
            {
                bool running = live && net.Phase == RunUp;
                float pulse = running ? 0.55f + 0.45f * Mathf.Sin(Time.time * 7f) : 0.15f;
                ArenaKit.SetGlow(releaseGlow, new Color(LineYellow.r, LineYellow.g, LineYellow.b, 0.5f * pulse), 2f);
            }
            if (!shotMark) return;
            NetworkPlayer shot = null;
            if (live)
            {
                RankHouse(NetworkPlayer.All, shownHouse);
                if (shownHouse.Count > 0) shot = shownHouse[0];
            }
            shotMark.gameObject.SetActive(shot);
            if (shot)
            {
                Vector3 at = shot.transform.position;
                shotMark.position = new Vector3(at.x, center.y + 0.08f, at.z);
                ArenaKit.SetGlow(shotGlow, new Color(ShotGold.r, ShotGold.g, ShotGold.b, 0.4f + 0.15f * Mathf.Sin(Time.time * 4f)), 1.6f);
            }
        }

        // one camera for everybody: behind the thrower down the sheet, then up over the house as it gets there

        Vector3 camPosition, camLook, camPositionSpeed, camLookSpeed;
        int camFrame = -1;
        float camAt;

        public override bool CameraPose(Transform target, out Vector3 position, out Quaternion rotation, out float fieldOfView)
        {
            position = default;
            rotation = Quaternion.identity;
            fieldOfView = 58f;
            var net = PartyModeNet.Instance;
            if (!root || !net || net.CellCount != CellTotal) return false;

            if (camFrame != Time.frameCount)
            {
                Vector3 overHouse = W(0f, 24f, ButtonZ - 34f), houseLook = W(0f, 0f, ButtonZ - 3f);
                Vector3 wantPosition = overHouse, wantLook = houseLook;
                var thrower = Thrower(net);
                int phase = net.Phase;
                if (thrower && thrower.IsInWorld && phase is Ready or RunUp or Slide)
                {
                    Vector3 l = Local(thrower.transform.position);
                    float x = Mathf.Clamp(l.x, -SheetHalf, SheetHalf);
                    Vector3 behind = W(x * 0.6f, 4.5f, l.z - 13f), ahead = W(x * 0.8f, 1f, l.z + 12f);
                    // a thrower still in the bench before an end's first throw: the house
                    bool atLane = l.z > LaneStart - 1f;
                    float overTheHouse = atLane ? Mathf.InverseLerp(14f, 40f, l.z) : 1f;
                    overTheHouse = overTheHouse * overTheHouse * (3f - 2f * overTheHouse);
                    wantPosition = Vector3.Lerp(behind, overHouse, overTheHouse);
                    wantLook = Vector3.Lerp(ahead, houseLook, overTheHouse);
                }
                float dt = Mathf.Clamp(Time.time - camAt, 0f, 0.1f);
                bool snap = camFrame < 0 || Time.frameCount - camFrame > 5 || (camPosition - wantPosition).sqrMagnitude > 60f * 60f;
                if (snap)
                {
                    camPosition = wantPosition;
                    camLook = wantLook;
                    camPositionSpeed = camLookSpeed = Vector3.zero;
                }
                else if (dt > 0f)
                {
                    camPosition = Vector3.SmoothDamp(camPosition, wantPosition, ref camPositionSpeed, 0.35f, Mathf.Infinity, dt);
                    camLook = Vector3.SmoothDamp(camLook, wantLook, ref camLookSpeed, 0.25f, Mathf.Infinity, dt);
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
}
