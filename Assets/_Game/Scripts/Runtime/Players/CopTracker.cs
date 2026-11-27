using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Modes;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>
    /// The cops' tracker in <see cref="CopsAndRobbersMode"/> (as in Need for Speed Underground 2): every few seconds,
    /// for a few seconds, red arrows over your own police car point at each robber still in play, with how far they
    /// are. Only on the local cop's screen; the timing comes from the mode, on the server's clock.
    /// </summary>
    [RequireComponent(typeof(NetworkPlayer))]
    public class CopTracker : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly Color ArrowColor = new(1f, 0.15f, 0.12f);

        const float Height = 3.2f;     // over the car's origin, above the light bar
        const float Spacing = 1.25f;   // between stacked arrows (one per robber)
        const float ArrowScale = 0.7f;
        const float LabelGap = 1.2f;   // from the arrow's middle to its text, clear of the arrow's reach
        const float PopTime = 0.2f;
        const int LabelSize = 48;

        static Font LabelFont => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        class Arrow
        {
            public Transform root, pivot;
            public TextMesh label;
        }

        NetworkPlayer player;
        CarVisuals visuals;
        readonly List<Arrow> arrows = new();
        readonly List<NetworkPlayer> targets = new();
        bool wasShowing, wasCountdownCop;
        float shownFor;

        void Awake()
        {
            player = GetComponent<NetworkPlayer>();
            visuals = GetComponent<CarVisuals>();
        }

        void LateUpdate()
        {
            var gm = GameManager.Instance;
            // The label's glyphs at its size are drawn the first time they're used (40 ms and more): in the
            // countdown, not when the first arrows pop up mid-chase.
            bool countdownCop = gm && gm.State == GameState.Countdown && gm.Mode is CopsAndRobbersMode
                                && player.IsSpawned && player == NetworkPlayer.Local && player.Badge == CopsAndRobbersMode.CopBadge;
            if (countdownCop && !wasCountdownCop) WarmLabelFont();
            wasCountdownCop = countdownCop;

            var mode = gm && gm.State == GameState.Playing ? gm.Mode as CopsAndRobbersMode : null;
            bool cop = mode && player.IsSpawned && player == NetworkPlayer.Local && player.IsInWorld
                       && player.Badge == CopsAndRobbersMode.CopBadge && player.InputEnabled;
            bool showing = cop && mode.TrackerShowing;

            targets.Clear();
            if (showing)
                foreach (var p in NetworkPlayer.All)
                    if (p && p.IsInWorld && p.Badge.StartsWith(CopsAndRobbersMode.RobberBadge)) targets.Add(p);

            if (showing && !wasShowing)
            {
                shownFor = 0f;
                if (targets.Count > 0) SoundBank.Play2D(SoundBank.SonarPing, 0.6f);
            }
            wasShowing = showing;
            shownFor += Time.deltaTime;

            while (arrows.Count < targets.Count) arrows.Add(CreateArrow());
            for (int i = 0; i < arrows.Count; i++)
            {
                bool active = i < targets.Count;
                arrows[i].root.gameObject.SetActive(active);
                if (active) Point(arrows[i], targets[i], i);
            }
        }

        /// <summary>How many arrows are up now (for tests).</summary>
        public int ShownArrows
        {
            get
            {
                int count = 0;
                foreach (var arrow in arrows)
                    if (arrow.root.gameObject.activeSelf) count++;
                return count;
            }
        }

        void Point(Arrow arrow, NetworkPlayer target, int index)
        {
            Vector3 from = transform.position;
            Vector3 to = target.transform.position - from;
            Vector3 flat = new(to.x, 0f, to.z);
            float pop = Mathf.SmoothStep(0f, 1f, shownFor / PopTime);
            float bob = Mathf.Sin(Time.time * 4f) * 0.08f;

            // Stacked along the camera's own up: the rows stay apart on screen however steeply it looks down.
            var cam = Camera.main;
            Vector3 stackUp = cam ? cam.transform.up : Vector3.up;
            Vector3 position = from + Vector3.up * Height + stackUp * (index * Spacing + bob);
            arrow.root.SetPositionAndRotation(position, Quaternion.identity);
            // Pointing at the robber (level, whatever the car is doing under it), and turned about that direction so
            // its flat face is toward the camera: from a chase camera behind the car it would otherwise be seen edge-on.
            if (flat.sqrMagnitude > 0.01f)
            {
                Vector3 direction = flat.normalized;
                Vector3 face = cam ? Vector3.ProjectOnPlane(cam.transform.position - position, direction) : Vector3.up;
                if (face.sqrMagnitude < 0.01f) face = Vector3.up;
                arrow.pivot.rotation = Quaternion.LookRotation(direction, face.normalized);
            }
            arrow.root.localScale = Vector3.one * pop;

            arrow.label.text = $"{target.DisplayName}  {Localization.Loc.Distance(Mathf.RoundToInt(to.magnitude))}";
            // Beside its arrow, not over it: the arrow can point anywhere and would cross the text.
            arrow.label.transform.position = position + (cam ? cam.transform.right : Vector3.right) * (LabelGap * pop);
            if (cam) arrow.label.transform.rotation = cam.transform.rotation;
        }

        // A chunky red arrow: a shaft and a diamond head (its back corners are the barbs), plus a distance label.
        Arrow CreateArrow()
        {
            var root = new GameObject("CopTrackerArrow").transform;
            root.SetParent(transform, false);
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(root, false);
            pivot.localScale = Vector3.one * ArrowScale;

            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, ArrowColor);
            block.SetTexture(BaseMapId, Texture2D.whiteTexture);
            var material = visuals && visuals.Library ? visuals.Library.Material : null;
            Part(pivot, new Vector3(0f, 0f, -0.35f), Quaternion.identity, new Vector3(0.45f, 0.22f, 1.3f), material, block);
            Part(pivot, new Vector3(0f, 0f, 0.55f), Quaternion.Euler(0f, 45f, 0f), new Vector3(1.05f, 0.22f, 1.05f), material, block);

            var labelObject = new GameObject("Distance");
            labelObject.transform.SetParent(root, false);
            var label = labelObject.AddComponent<TextMesh>();
            var font = LabelFont;
            label.font = font;
            label.fontSize = LabelSize;
            label.characterSize = 0.06f;
            label.anchor = TextAnchor.MiddleLeft;
            label.alignment = TextAlignment.Left;
            label.fontStyle = FontStyle.Bold;
            label.color = ArrowColor;
            var labelRenderer = labelObject.GetComponent<MeshRenderer>();
            labelRenderer.sharedMaterial = font.material;
            labelRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            root.gameObject.SetActive(false);
            return new Arrow { root = root, pivot = pivot, label = label };
        }

        // Everything a label can show: the distances and everyone's names.
        static void WarmLabelFont()
        {
            var text = new System.Text.StringBuilder(" 0123456789m");
            foreach (var p in NetworkPlayer.All)
                if (p) text.Append(p.DisplayName);
            LabelFont.RequestCharactersInTexture(text.ToString(), LabelSize, FontStyle.Bold);
        }

        static void Part(Transform parent, Vector3 position, Quaternion rotation, Vector3 scale, Material material, MaterialPropertyBlock block)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.SetLocalPositionAndRotation(position, rotation);
            part.transform.localScale = scale;
            var renderer = part.GetComponent<Renderer>();
            if (material) renderer.sharedMaterial = material;
            renderer.SetPropertyBlock(block);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
