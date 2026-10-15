using CarParty.Core;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>
    /// Floating player name (and the mode's badge, e.g. who holds the bomb) above other players' cars,
    /// tinted with the player's colour, facing the camera and growing with distance to stay readable.
    /// </summary>
    [RequireComponent(typeof(NetworkPlayer))]
    public class NameTag : MonoBehaviour
    {
        [SerializeField] float height = 2.3f;
        [SerializeField] float fontScale = 0.045f;

        NetworkPlayer player;
        TextMesh text;
        MeshRenderer textRenderer;
        string shown;

        void Awake()
        {
            player = GetComponent<NetworkPlayer>();
            var go = new GameObject("NameTag");
            go.transform.SetParent(transform, false);
            text = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.font = font;
            text.fontSize = 48;
            text.characterSize = fontScale;
            text.anchor = TextAnchor.LowerCenter;
            text.alignment = TextAlignment.Center;
            text.fontStyle = FontStyle.Bold;
            text.richText = true;
            textRenderer = go.GetComponent<MeshRenderer>();
            textRenderer.sharedMaterial = font.material;
            textRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            var gm = GameManager.Instance;
            bool modeHides = gm && gm.IsSpawned && gm.State is GameState.Countdown or GameState.Playing && gm.Mode && !gm.Mode.ShowNameTags;
            bool visible = cam && player.IsSpawned && player != NetworkPlayer.Local && player.IsInWorld && !modeHides; // bots too
            textRenderer.enabled = visible;
            if (!visible) return;

            string badge = player.Badge;
            string label = string.IsNullOrEmpty(badge) ? player.DisplayName : $"<size=36>{badge}</size>\n{player.DisplayName}";
            if (label != shown)
            {
                text.text = shown = label;
            }
            text.color = player.TextColor;

            var t = text.transform;
            t.position = transform.position + Vector3.up * height;
            t.rotation = cam.transform.rotation;
            float distance = Vector3.Distance(cam.transform.position, t.position);
            t.localScale = Vector3.one * Mathf.Clamp(distance / 14f, 1f, 4f);
        }
    }
}
