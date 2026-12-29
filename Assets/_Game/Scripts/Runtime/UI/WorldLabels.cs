using System.Collections.Generic;
using CarParty.Core;
using CarParty.Players;
using CarParty.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>Screen-space plates, emote bubbles, target marks and smoke tint over the cars.</summary>
    public sealed class WorldLabels : VisualElement
    {
        const float EmoteSeconds = 2.6f;
        const float NearDistance = 12f;
        // the far ones stay big enough to read
        const float FarScale = 0.6f;
        const float FadeFrom = 80f;

        sealed class Plate
        {
            public VisualElement root, emote, emoteIcon, heart;
            public Label badge, name, ready;
            public string shownName, shownBadge;
            public int shownEmote = -2;
            public string shownTone;
            public float hidden, crowded, distance, opacity;
            public Vector2 at;
            public float scale;
            public bool behind, emoting;
        }

        readonly List<Plate> shownPlates = new();

        readonly Dictionary<NetworkPlayer, Plate> plates = new();
        readonly List<NetworkPlayer> gone = new();
        static readonly Texture2D[] EmoteIcons = new Texture2D[NetworkPlayer.Emotes.Length];

        // same emote from two players within ComboWindow seconds gives a heart
        const float ComboWindow = 1.5f, HeartSeconds = 1.8f;
        static readonly Dictionary<NetworkPlayer, float> comboAt = new();
        static Texture2D heartTexture;

        public WorldLabels()
        {
            AddToClassList("cp-layer");
            AddToClassList("world-labels");
            pickingMode = PickingMode.Ignore;
            smoke = new VisualElement { pickingMode = PickingMode.Ignore, name = "smoke" };
            smoke.style.position = Position.Absolute;
            smoke.style.left = smoke.style.top = smoke.style.right = smoke.style.bottom = 0f;
            smoke.style.display = DisplayStyle.None;
            Add(smoke);
            RegisterCallback<AttachToPanelEvent>(_ => NetworkPlayer.Emoted += OnEmoted);
            RegisterCallback<DetachFromPanelEvent>(_ => NetworkPlayer.Emoted -= OnEmoted);
        }

        static void OnEmoted(NetworkPlayer who)
        {
            if (!who) return;
            float now = Time.unscaledTime;
            foreach (var other in NetworkPlayer.All)
            {
                if (!other || other == who || other.Emote != who.Emote || now - other.EmoteTime > ComboWindow) continue;
                comboAt[who] = now;
                comboAt[other] = now;
            }
        }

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

        /// <summary>Brackets round a car for this frame only, so call it every frame.</summary>
        public static void AddMark(Vector3 world, string label, bool locked)
        {
            if (marksFrame != Time.frameCount)
            {
                marks.Clear();
                marksFrame = Time.frameCount;
            }
            marks.Add(new Mark { world = world, label = label, locked = locked });
        }

        /// <summary>Smoke tint for this frame, 0 (clear) to 1.</summary>
        public static void SetSmoke(float amount)
        {
            smokeAmount = Mathf.Clamp01(amount);
            smokeFrame = Time.frameCount;
        }

        // a mode's Update may run before or after the UI's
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
            view.label.AddToClassList("plate-name");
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
            shownPlates.Clear();

            foreach (var player in NetworkPlayer.All)
            {
                if (!player || !player.IsSpawned) continue;
                if (!plates.TryGetValue(player, out var plate)) plates[player] = plate = Build();
                Place(player, plate, cam, inRoom);
            }
            PartCrowds();
        }

        // names on top of each other: the nearest car keeps its own, the ones behind it wait until they are clear
        void PartCrowds()
        {
            shownPlates.Sort((a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < shownPlates.Count; i++)
            {
                var plate = shownPlates[i];
                plate.behind = false;
                var box = Box(plate);
                for (int j = 0; j < i && !plate.behind && !plate.emoting; j++)
                    plate.behind = !shownPlates[j].behind && box.Overlaps(Box(shownPlates[j]));
                plate.crowded = Mathf.MoveTowards(plate.crowded, plate.behind ? 1f : 0f, UiClock.Delta * 6f);
                plate.root.style.opacity = plate.opacity * (1f - plate.crowded);
            }
        }

        // the plate stands on its point and shrinks towards it
        static Rect Box(Plate plate)
        {
            var size = plate.root.layout.size;
            if (float.IsNaN(size.x) || float.IsNaN(size.y)) return default;
            size *= plate.scale;
            return new Rect(plate.at.x - size.x * 0.5f, plate.at.y - size.y, size.x, size.y);
        }

        // the badge's colour says it before its word is read: the teams, the danger, the ones to catch
        static string Tone(string badge)
        {
            if (string.IsNullOrEmpty(badge)) return null;
            if (badge.StartsWith(Modes.SumoMode.RedTeam) || badge == Modes.BombMode.BadgeId || badge == Modes.NightHuntMode.HunterBadge
                || badge.EndsWith(Modes.DerbyMode.HotTag)) return "plate-badge--red";
            if (badge.StartsWith(Modes.SumoMode.BlueTeam) || badge == Modes.CopsAndRobbersMode.CopBadge) return "plate-badge--blue";
            if (badge.StartsWith(Modes.DerbyMode.HealthBadge) || badge == Modes.DerbyMode.WreckBadge || badge == Modes.TronMode.CutBadge) return "plate-badge--plain";
            return null;
        }

        Plate Build()
        {
            var plate = new Plate { root = Make<VisualElement>("plate") };
            plate.emote = Make<VisualElement>("plate-emote");
            plate.emoteIcon = Make<VisualElement>("plate-emote-icon");
            var bubble = Make<VisualElement>("plate-emote-bubble");
            bubble.Add(plate.emoteIcon);
            plate.emote.Add(bubble);
            plate.emote.Add(Make<VisualElement>("plate-emote-tail"));
            plate.heart = Make<VisualElement>("plate-emote-heart");
            plate.heart.style.backgroundImage = HeartTexture();
            plate.heart.style.display = DisplayStyle.None;
            plate.emote.Add(plate.heart);
            plate.badge = Make<Label>("plate-badge");
            plate.name = Make<Label>("plate-name");
            plate.ready = Make<Label>("plate-ready");
            plate.ready.text = Loc.T("room.tag.ready");
            plate.name.enableRichText = false;
            plate.emote.style.display = DisplayStyle.None;
            plate.root.Add(plate.emote);
            plate.root.Add(plate.badge);
            plate.root.Add(plate.name);
            plate.root.Add(plate.ready);
            Add(plate.root);
            return plate;
        }

        /// <summary>True with the panel point when on screen; else the nearest edge point and arrow angle.</summary>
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
            // panel y grows down; flipped when behind the camera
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
            bool blocked = Physics.Linecast(cam.transform.position, anchor, out var hit, ~0, QueryTriggerInteraction.Ignore)
                           && !hit.transform.IsChildOf(player.transform) && hit.distance < distance - 1f;
            plate.hidden = Mathf.MoveTowards(plate.hidden, blocked ? 1f : 0f, Time.unscaledDeltaTime * 6f);

            Dress(player, plate, RuntimePanelUtils.CameraTransformWorldToPanel(panel, anchor, cam), distance, named, emoting,
                named && inRoom && player.IsReady, player.Badge, player.Emote, Time.unscaledTime - player.EmoteTime);
        }

#if UNITY_EDITOR
        /// <summary>The UI gallery: one car's plate at a point of the picture, as if it were this far away.</summary>
        internal void Preview(NetworkPlayer player, Vector2 at, float distance, string badge = null, bool ready = false, int emote = -1)
        {
            style.display = DisplayStyle.Flex;
            if (!plates.TryGetValue(player, out var plate)) plates[player] = plate = Build();
            Dress(player, plate, at, distance, true, emote >= 0, ready, badge, Mathf.Max(0, emote), 1.2f);
        }

        internal void PreviewStart() => shownPlates.Clear();
        internal void PreviewDone() => PartCrowds();
#endif

        void Dress(NetworkPlayer player, Plate plate, Vector2 at, float distance, bool named, bool emoting, bool ready, string badge, int emote, float age)
        {
            plate.root.style.display = DisplayStyle.Flex;
            float scale = Mathf.Lerp(1f, FarScale, Mathf.InverseLerp(NearDistance, NameTag.MaxDistance * 0.7f, distance));
            float fade = 1f - Mathf.InverseLerp(FadeFrom, NameTag.MaxDistance, distance);
            plate.root.style.left = at.x;
            plate.root.style.top = at.y;
            plate.root.style.scale = new Scale(new Vector3(scale, scale, 1f));
            plate.at = at;
            plate.scale = scale;
            plate.distance = distance;
            plate.emoting = emoting;
            plate.opacity = fade * Mathf.Lerp(1f, 0.3f, plate.hidden);
            shownPlates.Add(plate);

            plate.name.style.display = named ? DisplayStyle.Flex : DisplayStyle.None;
            if (named)
            {
                if (plate.shownName != player.DisplayName) plate.name.text = plate.shownName = player.DisplayName;
                plate.name.style.borderLeftColor = player.Color;
                if (plate.shownBadge != badge)
                {
                    plate.badge.text = Modes.GameMode.BadgeLabel(plate.shownBadge = badge);
                    if (plate.shownTone != null) plate.badge.RemoveFromClassList(plate.shownTone);
                    plate.shownTone = Tone(badge);
                    if (plate.shownTone != null) plate.badge.AddToClassList(plate.shownTone);
                }
            }
            plate.badge.style.display = named && !string.IsNullOrEmpty(badge) ? DisplayStyle.Flex : DisplayStyle.None;
            plate.ready.style.display = ready ? DisplayStyle.Flex : DisplayStyle.None;

            plate.emote.style.display = emoting ? DisplayStyle.Flex : DisplayStyle.None;
            if (!emoting) return;
            if (plate.shownEmote != emote)
            {
                plate.shownEmote = emote;
                plate.emoteIcon.style.backgroundImage = EmoteIcon(emote);
            }
            float pop = age < 0.25f ? EaseOutBack(age / 0.25f) : 1f;
            float leave = Mathf.Clamp01((age - (EmoteSeconds - 0.4f)) / 0.4f);
            float bob = Mathf.Sin(age * 6f) * 3f * (1f - leave);
            float wobble = 0.16f * Mathf.Sin(age * 19f) * Mathf.Exp(-age * 5f);
            plate.emote.style.scale = new Scale(new Vector3(pop * (1f + wobble), pop * (1f - wobble), 1f));
            bool combo = comboAt.TryGetValue(player, out float comboTime) && Time.unscaledTime - comboTime < HeartSeconds;
            plate.heart.style.display = combo ? DisplayStyle.Flex : DisplayStyle.None;
            if (combo)
            {
                float h = Time.unscaledTime - comboTime;
                float grow = h < 0.3f ? EaseOutBack(h / 0.3f) : 1f;
                float beat = 1f + 0.18f * Mathf.Max(0f, Mathf.Sin(h * 14f)) * Mathf.Clamp01(1.2f - h);
                float off = Mathf.Clamp01((h - (HeartSeconds - 0.5f)) / 0.5f);
                plate.heart.style.scale = new Scale(new Vector3(grow * beat, grow * beat, 1f));
                plate.heart.style.translate = new Translate(0f, -h * 18f);
                plate.heart.style.opacity = 1f - off;
            }
            plate.emote.style.translate = new Translate(0f, -leave * 30f + bob);
            plate.emote.style.opacity = 1f - leave;
        }

        static Texture2D EmoteIcon(int index)
        {
            if (!EmoteIcons[index]) EmoteIcons[index] = Resources.Load<Texture2D>($"Emotes/{NetworkPlayer.Emotes[index]}");
            return EmoteIcons[index];
        }

        static Texture2D HeartTexture()
        {
            if (heartTexture) return heartTexture;
            const int size = 64;
            heartTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "ComboHeart", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float Inside(float px, float py)
            {
                // (x² + y² - 1)³ - x² y³ <= 0
                float x = (px / size - 0.5f) * 2.6f, y = (py / size - 0.45f) * 2.6f;
                float a = x * x + y * y - 1f;
                return a * a * a - x * x * y * y * y;
            }
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int hits = 0, rim = 0;
                for (int k = 0; k < 4; k++)
                {
                    float v = Inside(x + 0.25f + (k & 1) * 0.5f, y + 0.25f + (k >> 1) * 0.5f);
                    if (v <= 0f) hits++;
                    if (v <= 0f && v > -0.06f) rim++;
                }
                Color c = Color.Lerp(new Color(1f, 0.27f, 0.42f), new Color(0.45f, 0.04f, 0.12f), rim / 4f);
                float gx = x / (float)size - 0.33f, gy = y / (float)size - 0.62f;
                if (gx * gx + gy * gy < 0.006f) c = Color.Lerp(c, Color.white, 0.8f);
                c.a = hits / 4f;
                pixels[y * size + x] = c;
            }
            heartTexture.SetPixels32(pixels);
            heartTexture.Apply(false, true);
            return heartTexture;
        }

        static float EaseOutBack(float t)
        {
            const float c = 1.9f;
            float u = t - 1f;
            return 1f + (c + 1f) * u * u * u + c * u * u;
        }
    }
}
