using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>Static scenery outside the driving envelope; the panels remain the only playable surface.</summary>
    public sealed class SpleefArenaArt
    {
        static readonly Color Steel = new(0.09f, 0.14f, 0.22f);
        static readonly Color Trim = new(0.19f, 0.28f, 0.36f);
        static readonly Color Cyan = new(0.12f, 0.8f, 1f);
        static readonly Color Gold = new(1f, 0.66f, 0.12f);
        readonly Transform root;
        readonly Vector3 center;
        readonly Material accent;
        readonly MaterialPropertyBlock properties = new();

        public SpleefArenaArt(Transform parent, Vector3 middle, float half)
        {
            center = middle;
            root = new GameObject("ArenaScenery").transform;
            root.SetParent(parent, false);
            var shader = Resources.Load<Shader>("Shaders/SpleefAccent");
            if (shader) accent = new Material(shader) { name = "Spleef arena lighting", hideFlags = HideFlags.DontSave };

            // Widely separated from the last playable row: no rail or ledge that looks like a safe tile.
            float frame = half + 12f;
            for (int side = 0; side < 4; side++)
            {
                Quaternion turn = Quaternion.Euler(0f, side * 90f, 0f);
                // Between the towers, a little slimmer than them: no face shared with a tower or the next side's frame.
                Box("SuspendedFrame", turn, new Vector3(0, -5, frame), new Vector3(frame * 2f - 3f, 2.5f, 2.6f), Steel);
                Box("FrameLight", turn, new Vector3(0, -3.7f, frame), new Vector3(frame * 2f - 5, 0.18f, 0.35f), Cyan, true);
                Box("CornerTower", turn, new Vector3(frame, -2, frame), new Vector3(3, 29, 3), Steel);
                Box("TowerInset", turn, new Vector3(frame, 2, frame - 1.55f), new Vector3(0.45f, 18, 0.12f), Cyan, true);
                Box("TowerCap", turn, new Vector3(frame, 12.8f, frame), new Vector3(4.2f, 0.65f, 4.2f), Trim);
                for (int band = 0; band < 3; band++)
                    Box("CornerBeacon", turn, new Vector3(frame, 10f - band * 1.2f, frame - 1.58f), new Vector3(2, 0.35f, 0.15f), Gold, true);

                // An inward-facing scoreboard sits beyond the edge, above the normal chase-camera horizon.
                Box("SignSupport", turn, new Vector3(0, 0, frame), new Vector3(1.2f, 17, 1.2f), Trim);
                Box("SignHousing", turn, new Vector3(0, 9, frame), new Vector3(28, 6.4f, 1), Steel);
                Box("SignHeader", turn, new Vector3(0, 12.1f, frame - 0.55f), new Vector3(27, 0.18f, 0.12f), Cyan, true);
                Box("SignFooter", turn, new Vector3(0, 5.9f, frame - 0.55f), new Vector3(27, 0.18f, 0.12f), Gold, true);
                ArenaKit.Label(root, "ArenaTitle", center + turn * new Vector3(0, 9.5f, frame - 0.6f), turn,
                    "ÇÖKEN ZEMİN", 0.52f, Color.white);
                ArenaKit.Label(root, "ArenaSector", center + turn * new Vector3(0, 7.2f, frame - 0.6f), turn,
                    $"CAR PARTY   /   SEKTÖR 0{side + 1}", 0.2f, Cyan);

                // A lower service deck provides dark depth through holes, far below the elimination plane.
                // Two sides run through the corners, the other two stop at them: no top shared at a corner.
                Box("LowerDeckEdge", turn, new Vector3(0, -58.8f, half * 1.2f), new Vector3(half * 2.4f + (side % 2 == 0 ? 2f : -2f), 1, 2), Trim);
                Box("LowerDeckLight", turn, new Vector3(0, -58.2f, half * 1.2f), new Vector3(half * 2.4f - 4, 0.12f, 0.3f), Cyan, true);
            }
        }

        void Box(string name, Quaternion turn, Vector3 local, Vector3 size, Color color, bool light = false)
        {
            var go = ArenaKit.Box(root, name, center + turn * local, size, color, turn, collider: false);
            // ArenaKit destroys primitive colliders at end of frame; also disable them immediately.
            var collider = go.GetComponent<Collider>();
            if (collider) collider.enabled = false;
            var renderer = go.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (!light || !accent) return;
            renderer.sharedMaterial = accent;
            properties.SetColor("_Color", color);
            renderer.SetPropertyBlock(properties);
        }

        public void Dispose()
        {
            if (accent) Object.Destroy(accent);
        }
    }
}
