using System.Collections.Generic;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Car curling's sky sheet (its models laid on every machine over plain colliders) and the one camera everybody watches the throw through</summary>
    public partial class CurlingMode
    {
        static readonly Color LineYellow = new(1f, 0.8f, 0.1f);
        static readonly Color ShotGold = new(1f, 0.78f, 0.2f);
        static readonly Color Hidden = new(0.5f, 0.5f, 0.5f);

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

            // what the cars touch is plain boxes, not drawn; the models lie on them with their tops at the same heights
            Ground(Unseen("CurlingIce", W(0f, -2f, SheetEnd * 0.5f), new Vector3(SheetHalf * 2f + 2f, 4f, SheetEnd)), "Ice");
            Ground(Unseen("CurlingLane", W(0f, -2f, LaneStart * 0.5f), new Vector3(LaneHalf * 2f + 1f, 4f, -LaneStart)), "Asphalt");
            Ground(Unseen("CurlingBench", W(0f, -2f, LaneStart - 10f), new Vector3(38f, 4f, 20f)), "Concrete");

            // bumpers: down both sides of the sheet, across its front corners, along the lane and round the bench
            foreach (float s in Sides)
            {
                Wall(W(s * SheetWall, 0f, 0f), W(s * SheetWall, 0f, SheetEnd));
                Wall(W(s * (LaneHalf + 0.5f), 0f, -0.5f), W(s * (SheetHalf + 1f), 0f, -0.5f));
                Wall(W(s * LaneWall, 0f, LaneStart), W(s * LaneWall, 0f, 0f));
                Wall(W(s * BenchWall, 0f, BenchEnd - 0.5f), W(s * BenchWall, 0f, LaneStart + 0.5f));
            }
            Wall(W(-19f, 0f, LaneStart), W(19f, 0f, LaneStart));
            Wall(W(-19f, 0f, BenchEnd), W(19f, 0f, BenchEnd));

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

            Decorate();
        }

        GameObject Unseen(string name, Vector3 middle, Vector3 size)
        {
            var go = ArenaKit.Box(root, name, middle, size, Hidden);
            go.GetComponent<Renderer>().enabled = false;
            return go;
        }

        // a bumper a metre thick along the line between two points
        void Wall(Vector3 from, Vector3 to)
        {
            Vector3 along = to - from;
            Unseen("Bumper", (from + to) * 0.5f + Vector3.up * 0.6f, new Vector3(Mathf.Max(1f, Mathf.Abs(along.x)), 1.2f, Mathf.Max(1f, Mathf.Abs(along.z))));
        }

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
            ShowOnBoard(live ? net : null);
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
