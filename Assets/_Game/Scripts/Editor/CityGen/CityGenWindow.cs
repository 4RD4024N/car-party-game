using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.CityGen;
using CarParty.Modes;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The city map generator's window (Car Party/Map Generator): pick or make a city, change its seed and settings, see the plan
    /// at once and the city in the scene on request, and put it in Hırsız Polis (a scene that builds it on load) or Trafikte
    /// Saklambaç (built in code each round). The modes only keep the definition, so later changes to it reach them by themselves.
    /// </summary>
    public class CityGenWindow : EditorWindow
    {
        const string PreviewName = "CityGen Önizleme";

        [MenuItem("Car Party/Map Generator/Şehir Haritası Üretici (Hırsız Polis + Trafikte Saklambaç)", priority = 38)]
        public static void Open()
        {
            var window = GetWindow<CityGenWindow>("Şehir Üretici");
            window.minSize = new Vector2(760f, 560f);
        }

        [MenuItem("Car Party/Map Generator/Yeni Şehir Haritası", priority = 39)]
        static void NewFromMenu()
        {
            Open();
            GetWindow<CityGenWindow>().Select(CityGenMaps.Create());
        }

        CityMapDefinition definition;
        SerializedObject serialized;
        CityLayout layout;
        Vector2 settingsScroll, listScroll;
        bool livePreview;
        bool showLoot = true, showSpawns = true, showZones = true, showLanes;
        string status;
        double planMs;

        void OnEnable()
        {
            if (!definition) definition = CityGenMaps.All().FirstOrDefault();
            Select(definition);
        }

        void OnDisable() => CityGenArt.Release();

        void Select(CityMapDefinition value)
        {
            definition = value;
            serialized = definition ? new SerializedObject(definition) : null;
            Replan();
        }

        void Replan()
        {
            layout = definition ? CityLayoutPlanner.Plan(definition) : null;
            planMs = layout?.milliseconds ?? 0;
            Repaint();
        }

        void OnGUI()
        {
            Toolbar();
            if (!definition)
            {
                EditorGUILayout.HelpBox("Bir şehir haritası seç ya da yenisini yap.", MessageType.Info);
                MapList();
                return;
            }
            serialized.Update();
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.BeginVertical(GUILayout.Width(330f));
            settingsScroll = EditorGUILayout.BeginScrollView(settingsScroll);
            bool changed = Settings();
            EditorGUILayout.EndScrollView();
            Actions();
            EditorGUILayout.EndVertical();
            EditorGUILayout.BeginVertical();
            Plan();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
            if (changed)
            {
                serialized.ApplyModifiedProperties();
                Replan();
                if (livePreview) BuildPreview(frame: false);
            }
        }

        void Toolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            var picked = (CityMapDefinition)EditorGUILayout.ObjectField(definition, typeof(CityMapDefinition), false, GUILayout.Width(260f));
            if (picked != definition) Select(picked);
            if (GUILayout.Button("Yeni", EditorStyles.toolbarButton, GUILayout.Width(50f))) Select(CityGenMaps.Create());
            using (new EditorGUI.DisabledScope(!definition))
                if (GUILayout.Button("Kopyala", EditorStyles.toolbarButton, GUILayout.Width(60f))) Select(CityGenMaps.Duplicate(definition));
            GUILayout.FlexibleSpace();
            if (!string.IsNullOrEmpty(status)) GUILayout.Label(status, EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
        }

        bool Settings()
        {
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(serialized.FindProperty("displayName"), new GUIContent("Harita adı"));

            var seed = serialized.FindProperty("seed");
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(seed, new GUIContent("Seed"));
            if (GUILayout.Button("−", GUILayout.Width(22f))) seed.intValue--;
            if (GUILayout.Button("+", GUILayout.Width(22f))) seed.intValue++;
            if (GUILayout.Button("Rastgele", GUILayout.Width(66f))) seed.intValue = Random.Range(1, 999999);
            EditorGUILayout.EndHorizontal();

            Header("Sokaklar");
            Field("blocksX", "Blok sayısı (X)");
            Field("blocksZ", "Blok sayısı (Z)");
            Field("blockSize", "Blok aralığı (m)");
            Field("jitter", "Eğrilik");
            Field("mergeBlocks", "Birleşen bloklar");
            Header("Semtler");
            Field("theme", "Tema");
            Field("downtownSize", "Merkez büyüklüğü");
            Field("parks", "Park");
            Field("carParks", "Otopark");
            Field("plazas", "Meydan");
            Field("heightScale", "Bina yüksekliği");
            Header("Sokak hayatı");
            Field("propDensity", "Sokak eşyası");
            Field("treeDensity", "Ağaç");
            Field("parkedCars", "Park etmiş araba");
            Header("Hırsız Polis");
            Field("lootPoints", "Ganimet noktası");
            Field("escapeZones", "Kaçış tüneli");
            Field("respawnPoints", "Geri koyma noktası");
            Header("Trafikte Saklambaç");
            Field("hiderSpawns", "Kaçak başlangıcı");
            return EditorGUI.EndChangeCheck();
        }

        void Field(string property, string label) => EditorGUILayout.PropertyField(serialized.FindProperty(property), new GUIContent(label));

        static void Header(string text)
        {
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField(text, EditorStyles.boldLabel);
        }

        void Actions()
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Sahnede önizle")) BuildPreview(frame: true);
            if (GUILayout.Button("Önizlemeyi sil")) RemovePreview();
            EditorGUILayout.EndHorizontal();
            livePreview = EditorGUILayout.ToggleLeft("Ayar değişince önizlemeyi yenile", livePreview);

            EditorGUILayout.Space(6f);
            bool cops = CityGenMaps.InCops(definition), traffic = CityGenMaps.InTraffic(definition);
            EditorGUILayout.LabelField("Modlar", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(cops ? "Hırsız Polis: güncelle" : "Hırsız Polis'e ekle")) Run(() => CityGenMaps.AddToCops(definition));
            using (new EditorGUI.DisabledScope(!cops))
                if (GUILayout.Button("Çıkar", GUILayout.Width(56f))) Run(() => CityGenMaps.RemoveFromCops(definition));
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(traffic ? "Trafikte Saklambaç: güncelle" : "Trafikte Saklambaç'a ekle")) Run(() => CityGenMaps.AddToTraffic(definition));
            using (new EditorGUI.DisabledScope(!traffic))
                if (GUILayout.Button("Çıkar", GUILayout.Width(56f))) Run(() => CityGenMaps.RemoveFromTraffic(definition));
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(6f);
            MapList();
        }

        void Run(System.Func<string> work)
        {
            AssetDatabase.SaveAssetIfDirty(definition);
            status = work();
            Debug.Log("[CityGen] " + status);
            GUIUtility.ExitGUI();
        }

        void MapList()
        {
            EditorGUILayout.LabelField("Şehir haritaları", EditorStyles.boldLabel);
            listScroll = EditorGUILayout.BeginScrollView(listScroll, GUILayout.Height(110f));
            foreach (var map in CityGenMaps.All())
            {
                string tags = (CityGenMaps.InCops(map) ? "  [Hırsız Polis]" : "") + (CityGenMaps.InTraffic(map) ? "  [Saklambaç]" : "");
                var style = map == definition ? EditorStyles.boldLabel : EditorStyles.label;
                if (GUILayout.Button($"{map.Title}  (seed {map.seed}){tags}", style)) Select(map);
            }
            EditorGUILayout.EndScrollView();
        }

        // ---------- the plan ----------

        void Plan()
        {
            EditorGUILayout.BeginHorizontal();
            showLanes = GUILayout.Toggle(showLanes, "Şeritler", EditorStyles.miniButtonLeft);
            showLoot = GUILayout.Toggle(showLoot, "Ganimet", EditorStyles.miniButtonMid);
            showZones = GUILayout.Toggle(showZones, "Bölgeler", EditorStyles.miniButtonMid);
            showSpawns = GUILayout.Toggle(showSpawns, "Başlangıçlar", EditorStyles.miniButtonRight);
            EditorGUILayout.EndHorizontal();

            var rect = GUILayoutUtility.GetRect(10f, 10f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            float side = Mathf.Min(rect.width, rect.height);
            var map = new Rect(rect.x + (rect.width - side) * 0.5f, rect.y, side, side);
            if (Event.current.type == EventType.Repaint) DrawPlan(map);

            if (layout != null)
            {
                float sizeX = layout.outerX * 2f, sizeZ = layout.outerZ * 2f;
                EditorGUILayout.LabelField($"{sizeX:0} × {sizeZ:0} m · {layout.nodes.Count} kavşak · {layout.lanes.Count} şerit · {layout.blocks.Count} blok · " +
                                           $"{layout.BuildingCount} bina · {layout.boxes.Count} parça · plan {planMs:0} ms", EditorStyles.miniLabel);
                EditorGUILayout.LabelField($"Polis {layout.copSpawns.Count} · Hırsız {layout.robberSpawns.Count} · Ganimet {layout.loot.Count} · " +
                                           $"Kaçış {layout.escapes.Count} · Geri koyma {layout.respawns.Count} · Kaçak {layout.hiderSpawns.Count}", EditorStyles.miniLabel);
                foreach (var warning in layout.warnings) EditorGUILayout.HelpBox(warning, MessageType.Warning);
            }
        }

        void DrawPlan(Rect area)
        {
            EditorGUI.DrawRect(area, new Color(0.12f, 0.13f, 0.14f));
            if (layout == null) return;
            float reach = Mathf.Max(layout.outerX, layout.outerZ) + 30f;
            float scale = area.width * 0.5f / reach;
            Vector2 middle = area.center;
            Vector3 P(Vector2 p) => new(middle.x + p.x * scale, middle.y - p.y * scale, 0f);

            foreach (var surface in layout.surfaces)
            {
                if (CityLayoutPlanner.Area(surface.poly) < 6f) continue;
                Handles.color = surface.color;
                Handles.DrawAAConvexPolygon(surface.poly.Select(P).ToArray());
            }
            foreach (var box in layout.boxes)
            {
                if (box.kind == CityBoxKind.Ground || box.kind == CityBoxKind.Skyline || box.hidden) continue;
                if (box.kind == CityBoxKind.Prop && box.size.x * box.size.z < 4f) continue;
                var corners = Footprint(box);
                Handles.color = box.kind switch
                {
                    CityBoxKind.Building => Color.Lerp(box.color, Color.black, 0.25f),
                    CityBoxKind.Wall => new Color(0.75f, 0.74f, 0.7f),
                    CityBoxKind.Portal => new Color(0.95f, 0.75f, 0.15f),
                    _ => Color.Lerp(box.color, Color.white, 0.2f),
                };
                Handles.DrawAAConvexPolygon(corners.Select(P).ToArray());
            }
            if (showLanes)
            {
                Handles.color = new Color(1f, 1f, 1f, 0.35f);
                foreach (var lane in layout.lanes) Handles.DrawLine(P(lane.start), P(lane.end));
            }
            if (showZones)
            {
                if (layout.hideout != null) Disc(P(layout.hideout.at), layout.hideout.radius * scale, new Color(0.95f, 0.25f, 0.2f, 0.5f));
                foreach (var e in layout.escapes) Disc(P(e.at), e.radius * scale, new Color(0.25f, 1f, 0.4f, 0.5f));
            }
            if (showLoot)
                foreach (var p in layout.loot) Disc(P(p), Mathf.Max(3f, 2.5f * scale), new Color(1f, 0.8f, 0.15f));
            if (showSpawns)
            {
                foreach (var p in layout.copSpawns) Disc(P(Flat(p)), Mathf.Max(2.5f, 2f * scale), new Color(0.3f, 0.5f, 1f));
                foreach (var p in layout.robberSpawns) Disc(P(Flat(p)), Mathf.Max(2.5f, 2f * scale), new Color(1f, 0.35f, 0.3f));
                foreach (var p in layout.hiderSpawns) Disc(P(Flat(p)), Mathf.Max(2f, 1.4f * scale), new Color(0.3f, 0.95f, 0.95f, 0.8f));
                foreach (var p in layout.respawns) Disc(P(Flat(p)), Mathf.Max(1.6f, 1.2f * scale), new Color(1f, 1f, 1f, 0.7f));
            }
        }

        static Vector2 Flat(CityPose p) => new(p.position.x, p.position.z);

        static void Disc(Vector3 at, float radius, Color color)
        {
            Handles.color = color;
            Handles.DrawSolidDisc(at, Vector3.forward, radius);
        }

        static Vector2[] Footprint(CityBox box)
        {
            var f = new Vector2(Mathf.Sin(box.yaw * Mathf.Deg2Rad), Mathf.Cos(box.yaw * Mathf.Deg2Rad));
            return CityLayoutPlanner.Quad(new Vector2(box.center.x, box.center.z), f, box.size.z, box.size.x);
        }

        // ---------- the city in the scene ----------

        void BuildPreview(bool frame)
        {
            if (!definition) return;
            var go = GameObject.Find(PreviewName);
            if (!go)
            {
                go = new GameObject(PreviewName) { hideFlags = HideFlags.DontSave };
                go.transform.position = CityGenMaps.WorldPosition;
                var added = go.AddComponent<CityGenerator>();
                added.BuildOnLoad = false;
            }
            var generator = go.GetComponent<CityGenerator>();
            generator.Definition = definition;
            generator.SetLootBag(CityGenMaps.LootBag, PrototypeBuilder.CityPaletteMaterial());
            CityGenArt.Use();
            var built = generator.Generate();
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags |= HideFlags.DontSave;
            status = $"Önizleme: {built?.boxes.Count ?? 0} parça";
            if (frame && SceneView.lastActiveSceneView)
            {
                float reach = Mathf.Max(built.outerX, built.outerZ);
                SceneView.lastActiveSceneView.Frame(new Bounds(go.transform.position, new Vector3(reach * 2f, 60f, reach * 2f)), false);
            }
        }

        static void RemovePreview()
        {
            var go = GameObject.Find(PreviewName);
            if (!go) return;
            var generator = go.GetComponent<CityGenerator>();
            if (generator) generator.Clear();
            DestroyImmediate(go);
        }
    }

    /// <summary>Lets the editor show the party models (ArenaKit's art) outside play mode, with the city palette.</summary>
    static class CityGenArt
    {
        static PartyArt art;

        public static void Use()
        {
            if (!art)
            {
                var go = new GameObject("CityGenArt") { hideFlags = HideFlags.HideAndDontSave };
                art = go.AddComponent<PartyArt>();
                var so = new SerializedObject(art);
                so.FindProperty("palette").objectReferenceValue = PrototypeBuilder.CityPaletteMaterial();
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            ArenaKit.EditorArt = art;
        }

        public static void Release()
        {
            if (ArenaKit.EditorArt == art) ArenaKit.EditorArt = null;
            if (art) Object.DestroyImmediate(art.gameObject);
            art = null;
        }
    }
}
