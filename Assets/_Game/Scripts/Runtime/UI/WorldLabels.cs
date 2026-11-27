using System.Collections.Generic;
using CarParty.Core;
using CarParty.Players;
using CarParty.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// What floats over the cars, drawn on the screen: each other player's plate (the mode's badge, their name in their
    /// colour, a green HAZIR in the room once they are ready), smaller the further away, faded behind walls and in the
    /// distance; and anyone's emote (the local car's too), popping up over the plate for a few seconds. Also a mode's
    /// target marks on the cars (<see cref="AddMark"/>: the combat race's lock brackets) and the grey of a smoke cloud
    /// over the view (<see cref="SetSmoke"/>), in the HUD's own font.
    /// </summary>
    public sealed class WorldLabels : VisualElement
    {
        const float EmoteSeconds = 2.6f;
        const float NearDistance = 12f;   // m: full size up to here
        const float FarScale = 0.42f;     // the smallest a plate gets
        const float FadeFrom = 80f;       // m: fading out from here to NameTag.MaxDistance

        sealed class Plate
        {
            public VisualElement root, emote, emoteIcon;
            public Label badge, name, ready;
            public string shownName, shownBadge;
            public int shownEmote = -2;
            public float hidden; // eased 0 (seen) .. 1 (behind something)
        }

        readonly Dictionary<NetworkPlayer, Plate> plates = new();
        readonly List<NetworkPlayer> gone = new();
        static readonly Texture2D[] EmoteIcons = new Texture2D[NetworkPlayer.Emotes.Length];

        public WorldLabels()
        {
            AddToClassList("cp-layer");
            AddToClassList("world-labels");
            pickingMode = PickingMode.Ignore;
            smoke = new VisualElement { pickingMode = PickingMode.Ignore, name = "smoke" };
            smoke.style.position = Position.Absolute;
            smoke.style.left = smoke.style.top = smoke.style.right = smoke.style.bottom = 0f;
            smoke.style.display = DisplayStyle.None;
            Add(smoke); // first: under the plates and marks
        }

        // ---------- Target marks and smoke (set by a mode every frame) ----------

        struct Mark
        {
            public Vector3 world;
            public string label;
            public bool locked;
        }

        sealed class MarkView
        {
            public VisualElement root, frame, dot;
            public VisualElement[] corners;
            public Label label;
        }

        static readonly Color MarkRed = new(1f, 0.16f, 0.12f, 1f);
        static readonly List<Mark> marks = new();
        static int marksFrame = -1, smokeFrame = -1;
        static float smokeAmount;
        readonly List<MarkView> markViews = new();
        readonly VisualElement smoke;

        /// <summary>
        /// This frame (call every frame it shows): brackets round the car at <paramref name="world"/> with
        /// <paramref name="label"/> under them - turning while it is only aimed at, still and closed in once
        /// <paramref name="locked"/>.
        /// </summary>
        public static void AddMark(Vector3 world, string label, bool locked)
        {
            if (marksFrame != Time.frameCount)
            {
                marks.Clear();
                marksFrame = Time.frameCount;
            }
            marks.Add(new Mark { world = world, label = label, locked = locked });
        }

        /// <summary>This frame: the view greyed by a smoke cloud, <paramref name="amount"/> 0 (clear) .. 1.</summary>
        public static void SetSmoke(float amount)
        {
            smokeAmount = Mathf.Clamp01(amount);
            smokeFrame = Time.frameCount;
        }

        // Marks set this frame or the last (a mode's Update may run before or after the UI's).
        static bool Fresh(int frame) => frame >= Time.frameCount - 1;

        void ShowMarks(Camera cam)
        {
            float smokeShown = Fresh(smokeFrame) ? smokeAmount : 0f;
            smoke.style.display = smokeShown > 0.01f ? DisplayStyle.Flex : DisplayStyle.None;
            if (smokeShown > 0.01f) smoke.style.backgroundColor = new Color(0.52f, 0.53f, 0.55f, smokeShown * 0.88f);

            int shown = 0;
            if (Fresh(marksFrame) && cam && panel != null)
            {
                float k = Mathf.Max(0.1f, panel.visualTree.layout.height / 1080f);
                foreach (var mark in marks)
                {
                    Vector3 view = cam.WorldToViewportPoint(mark.world);
                    if (view.z <= 0.5f) continue;
                    if (shown == markViews.Count) markViews.Add(BuildMark());
                    PlaceMark(markViews[shown++], mark, view.z, cam, k);
                }
            }
            for (int i = shown; i < markViews.Count; i++) markViews[i].root.style.display = DisplayStyle.None;
        }

        MarkView BuildMark()
        {
            var view = new MarkView { root = new VisualElement { pickingMode = PickingMode.Ignore } };
            view.root.style.position = Position.Absolute;
            view.frame = new VisualElement { pickingMode = PickingMode.Ignore };
            view.frame.style.position = Position.Absolute;
            view.root.Add(view.frame);
            view.corners = new VisualElement[4];
            for (int i = 0; i < 4; i++)
            {
                var corner = new VisualElement { pickingMode = PickingMode.Ignore };
                corner.style.position = Position.Absolute;
                bool left = i % 2 == 0, top = i < 2;
                if (left) corner.style.left = 0f; else corner.style.right = 0f;
                if (top) corner.style.top = 0f; else corner.style.bottom = 0f;
                corner.style.borderLeftColor = corner.style.borderRightColor = corner.style.borderTopColor = corner.style.borderBottomColor = MarkRed;
                view.corners[i] = corner;
                view.frame.Add(corner);
            }
            view.dot = new VisualElement { pickingMode = PickingMode.Ignore };
            view.dot.style.position = Position.Absolute;
            view.dot.style.backgroundColor = MarkRed;
            view.dot.style.rotate = new Rotate(45f);
            view.root.Add(view.dot);
            view.label = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
            view.label.AddToClassList("plate-name"); // the plates' condensed HUD font and shadow
            view.label.style.position = Position.Absolute;
            view.label.style.color = MarkRed;
            view.label.style.width = 300f;
            view.label.style.left = -150f;
            view.root.Add(view.label);
            Add(view.root);
            return view;
        }

        void PlaceMark(MarkView view, in Mark mark, float depth, Camera cam, float k)
        {
            view.root.style.display = DisplayStyle.Flex;
            Vector2 at = RuntimePanelUtils.CameraTransformWorldToPanel(panel, mark.world, cam);
            view.root.style.left = at.x;
            view.root.style.top = at.y;

            float size = Mathf.Clamp(2600f / depth, 46f, 220f) * k;
            // Aimed: a looser frame, slowly turning. Locked: drawn in tight, still, with a dot in the middle.
            float half = size * (mark.locked ? 0.44f : 0.5f);
            float arm = size * 0.28f, thick = Mathf.Max(2.5f, 4f * k);
            view.frame.style.left = view.frame.style.top = -half;
            view.frame.style.width = view.frame.style.height = half * 2f;
            view.frame.style.rotate = new Rotate(mark.locked ? 0f : Mathf.Repeat(Time.unscaledTime * 60f, 90f));
            view.frame.style.opacity = mark.locked ? 1f : 0.8f;
            for (int i = 0; i < 4; i++)
            {
                var c = view.corners[i];
                bool left = i % 2 == 0, top = i < 2;
                c.style.width = c.style.height = arm;
                c.style.borderLeftWidth = left ? thick : 0f;
                c.style.borderRightWidth = left ? 0f : thick;
                c.style.borderTopWidth = top ? thick : 0f;
                c.style.borderBottomWidth = top ? 0f : thick;
            }
            view.dot.style.display = mark.locked ? DisplayStyle.Flex : DisplayStyle.None;
            float dot = thick * 1.6f;
            view.dot.style.left = view.dot.style.top = -dot * 0.5f;
            view.dot.style.width = view.dot.style.height = dot;
            if (view.label.text != mark.label) view.label.text = mark.label;
            view.label.style.top = half + 4f * k;
            view.label.style.fontSize = Mathf.Max(14f, 26f * k);
        }

        /// <summary>Every frame: <paramref name="inRoom"/> shows who is ready.</summary>
        public void Refresh(bool show, bool inRoom)
        {
            var cam = Camera.main;
            style.display = show && cam ? DisplayStyle.Flex : DisplayStyle.None;
            gone.Clear();
            foreach (var pair in plates)
                if (!pair.Key) gone.Add(pair.Key);
            foreach (var p in gone)
            {
                plates[p].root.RemoveFromHierarchy();
                plates.Remove(p);
            }
            if (!show || !cam || panel == null) return;
            ShowMarks(cam);

            foreach (var player in NetworkPlayer.All)
            {
                if (!player || !player.IsSpawned) continue;
                if (!plates.TryGetValue(player, out var plate)) plates[player] = plate = Build();
                Place(player, plate, cam, inRoom);
            }
        }

        Plate Build()
        {
            var plate = new Plate { root = Make<VisualElement>("plate") };
            plate.emote = Make<VisualElement>("plate-emote");
            plate.emoteIcon = Make<VisualElement>("plate-emote-icon");
            plate.emote.Add(plate.emoteIcon);
            plate.badge = Make<Label>("plate-badge");
            plate.name = Make<Label>("plate-name");
            plate.ready = Make<Label>("plate-ready");
            plate.ready.text = Loc.T("room.tag.ready");
            plate.name.enableRichText = false; // names as typed
            plate.emote.style.display = DisplayStyle.None; // until an emote goes up
            plate.root.Add(plate.emote);
            plate.root.Add(plate.badge);
            plate.root.Add(plate.name);
            plate.root.Add(plate.ready);
            Add(plate.root);
            return plate;
        }

        /// <summary>
        /// Where <paramref name="world"/> is on the panel: true and its point while it is on screen; otherwise false
        /// and the point on the screen's edge (<paramref name="margin"/> in from it) towards it, with the angle an
        /// arrow pointing up must turn to point at it (behind the camera counts as the other way round).
        /// </summary>
        public static bool ScreenPoint(IPanel panel, Camera cam, Vector3 world, float margin, out Vector2 at, out float angle)
        {
            angle = 0f;
            var size = panel.visualTree.layout.size;
            Vector3 view = cam.WorldToViewportPoint(world);
            bool behind = view.z < 0f;
            if (!behind && view.x >= 0f && view.x <= 1f && view.y >= 0f && view.y <= 1f)
            {
                at = RuntimePanelUtils.CameraTransformWorldToPanel(panel, world, cam);
                return true;
            }
            // From the screen's middle towards it (panel y grows down), flipped when it is behind.
            var dir = new Vector2((view.x - 0.5f) * size.x, (0.5f - view.y) * size.y);
            if (behind) dir = -dir;
            if (dir.sqrMagnitude < 0.0001f) dir = new Vector2(0f, size.y);
            var half = new Vector2(Mathf.Max(1f, size.x * 0.5f - margin), Mathf.Max(1f, size.y * 0.5f - margin));
            float k = Mathf.Min(half.x / Mathf.Max(0.0001f, Mathf.Abs(dir.x)), half.y / Mathf.Max(0.0001f, Mathf.Abs(dir.y)));
            at = size * 0.5f + dir * k;
            angle = Mathf.Atan2(dir.x, -dir.y) * Mathf.Rad2Deg;
            return false;
        }

        static T Make<T>(string className) where T : VisualElement, new()
        {
            var e = new T { pickingMode = PickingMode.Ignore };
            e.AddToClassList(className);
            return e;
        }

        void Place(NetworkPlayer player, Plate plate, Camera cam, bool inRoom)
        {
            var tag = player.GetComponent<NameTag>();
            bool emoting = player.Emote >= 0 && Time.unscaledTime - player.EmoteTime < EmoteSeconds && player.IsInWorld;
            bool named = tag && tag.Visible;
            Vector3 anchor = tag ? tag.Anchor : player.transform.position + Vector3.up * 2.3f;
            Vector3 view = cam.WorldToViewportPoint(anchor);
            float distance = Vector3.Distance(cam.transform.position, anchor);
            bool onScreen = view.z > 0.5f && view.x > -0.1f && view.x < 1.1f && view.y > -0.1f && view.y < 1.2f;
            if (!onScreen || distance > NameTag.MaxDistance || !(named || emoting))
            {
                plate.root.style.display = DisplayStyle.None;
                return;
            }
            plate.root.style.display = DisplayStyle.Flex;

            // Behind a wall or a building (not behind its own car): faded, eased so it doesn't flicker.
            bool blocked = Physics.Linecast(cam.transform.position, anchor, out var hit, ~0, QueryTriggerInteraction.Ignore)
                           && !hit.transform.IsChildOf(player.transform) && hit.distance < distance - 1f;
            plate.hidden = Mathf.MoveTowards(plate.hidden, blocked ? 1f : 0f, Time.unscaledDeltaTime * 6f);

            Vector2 at = RuntimePanelUtils.CameraTransformWorldToPanel(panel, anchor, cam);
            float scale = Mathf.Lerp(1f, FarScale, Mathf.InverseLerp(NearDistance, NameTag.MaxDistance * 0.7f, distance));
            float fade = 1f - Mathf.InverseLerp(FadeFrom, NameTag.MaxDistance, distance);
            plate.root.style.left = at.x;
            plate.root.style.top = at.y;
            plate.root.style.scale = new Scale(new Vector3(scale, scale, 1f));
            plate.root.style.opacity = fade * Mathf.Lerp(1f, 0.3f, plate.hidden);

            // The name and badge (a mode's role: the bomb, a power-up, police).
            plate.name.style.display = named ? DisplayStyle.Flex : DisplayStyle.None;
            if (named)
            {
                if (plate.shownName != player.DisplayName) plate.name.text = plate.shownName = player.DisplayName;
                plate.name.style.color = player.TextColor;
                string badge = player.Badge;
                if (plate.shownBadge != badge) plate.badge.text = Modes.GameMode.BadgeLabel(plate.shownBadge = badge);
            }
            plate.badge.style.display = named && !string.IsNullOrEmpty(player.Badge) ? DisplayStyle.Flex : DisplayStyle.None;
            plate.ready.style.display = named && inRoom && player.IsReady ? DisplayStyle.Flex : DisplayStyle.None;

            // The emote: pops up, bobs, floats off at the end.
            plate.emote.style.display = emoting ? DisplayStyle.Flex : DisplayStyle.None;
            if (!emoting) return;
            int index = player.Emote;
            if (plate.shownEmote != index)
            {
                plate.shownEmote = index;
                plate.emoteIcon.style.backgroundImage = EmoteIcon(index);
            }
            float age = Time.unscaledTime - player.EmoteTime;
            float pop = age < 0.25f ? EaseOutBack(age / 0.25f) : 1f;
            float leave = Mathf.Clamp01((age - (EmoteSeconds - 0.4f)) / 0.4f);
            float bob = Mathf.Sin(age * 6f) * 3f * (1f - leave);
            plate.emote.style.scale = new Scale(new Vector3(pop, pop, 1f));
            plate.emote.style.translate = new Translate(0f, -leave * 30f + bob);
            plate.emote.style.opacity = 1f - leave;
        }

        static Texture2D EmoteIcon(int index)
        {
            if (!EmoteIcons[index]) EmoteIcons[index] = Resources.Load<Texture2D>($"Emotes/{NetworkPlayer.Emotes[index]}");
            return EmoteIcons[index];
        }

        static float EaseOutBack(float t)
        {
            const float c = 1.9f;
            float u = t - 1f;
            return 1f + (c + 1f) * u * u * u + c * u * u;
        }
    }
}
