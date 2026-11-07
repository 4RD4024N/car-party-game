using System.Collections.Generic;
using System.Linq;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Kıyamet Stadyumu, sumo arena 05 (the "tiers" layout) rethemed as a ruined stadium: its model
    /// (Art/Arenas/SumoRuin.fbx, made by ArtSource/Maps/_build/SumoRuin.py) takes the place of SumoArenas.fbx's own
    /// ARENA_05_tiers node, keeping the node's name, place, starts and ring, so the arena set, its scene
    /// (Map_Sumo_05_tiers) and the modes see the same arena they always did. Then it is dressed: the four corner
    /// terraces that can collapse grouped under pivots with colliders, the rusted wrecks made heavy, the fires, the
    /// flickering floodlight and the scoreboard given their glow, crows round the mast and over the scoreboard, the
    /// smoky orange afternoon (<see cref="DriftAtmosphere"/>) and <see cref="SumoRuinArena"/> for the twist and the life.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const string SumoRuinModelPath = Root + "/Art/Arenas/SumoRuin.fbx";
        const string SumoRuinArena = "ARENA_05_tiers";
        const string SumoRuinScene = "Map_Sumo_05_tiers";
        const float SumoRuinWreckMass = 650f;

        /// <summary>
        /// Swaps the ruined stadium in for the SumoArenas model's ARENA_05_tiers node under <paramref name="sumoArenas"/>
        /// (the instantiated, set up SumoArenas root). Call right after it is instantiated, before the arena list is
        /// read from it (<see cref="BuildSumoArenas"/>). False (and nothing changed) without the model or the node.
        /// </summary>
        public static bool DressSumoRuin(Transform sumoArenas)
        {
            if (!sumoArenas) return false;
            var old = sumoArenas.Cast<Transform>().FirstOrDefault(t => t.name == SumoRuinArena);
            if (!old || !System.IO.File.Exists(SumoRuinModelPath)) return false;

            // One root node in the file: kept as a node (as SumoArenas' six are), not merged into the asset's root.
            if (AssetImporter.GetAtPath(SumoRuinModelPath) is ModelImporter importer && !importer.preserveHierarchy)
            {
                importer.preserveHierarchy = true;
                importer.SaveAndReimport();
            }
            var model = InstantiatePrefixedModel(SumoRuinModelPath, "SumoRuinModel", sumoArenas.position);
            var arena = model.transform.Cast<Transform>().FirstOrDefault(t => t.name == SumoRuinArena);
            if (!arena)
            {
                Debug.LogError($"[CarParty] {SumoRuinModelPath} has no {SumoRuinArena} node; the old arena stays.");
                Object.DestroyImmediate(model);
                return false;
            }
            int index = old.GetSiblingIndex();
            arena.SetParent(sumoArenas, false);
            arena.SetLocalPositionAndRotation(old.localPosition, old.localRotation);
            arena.localScale = old.localScale;
            Object.DestroyImmediate(old.gameObject);
            Object.DestroyImmediate(model);
            arena.SetSiblingIndex(index);

            DressSumoRuinArena(arena);
            return true;
        }

        /// <summary>
        /// The ruined stadium's scene lacks it (an older build of the arena) or the model is newer than the scene: the
        /// sumo maps want rebuilding (for <see cref="SumoMapsOutOfDate"/> to add in).
        /// </summary>
        public static bool SumoRuinOutOfDate()
        {
            string path = $"{MapsFolder}/{SumoRuinScene}.unity";
            if (!System.IO.File.Exists(SumoRuinModelPath) || !System.IO.File.Exists(path)) return false;
            if (!System.IO.File.ReadAllText(path).Contains("m_Name: SECT_ruin_1")) return true;
            return System.IO.File.GetLastWriteTimeUtc(SumoRuinModelPath) > System.IO.File.GetLastWriteTimeUtc(path);
        }

        static void DressSumoRuinArena(Transform arena)
        {
            var all = arena.GetComponentsInChildren<Transform>(true).ToList();
            Transform Named(string name) => all.FirstOrDefault(t => t && t.name == name);

            // Materials that glow (the palette stays on everything else).
            var flameMaterial = SumoRuinGlow("SumoRuinFlame", new Color(1f, 0.45f, 0.12f), new Color(1f, 0.42f, 0.1f) * 3.2f);
            var lensMaterial = SumoRuinGlow("SumoRuinFloodLens", new Color(1f, 0.93f, 0.75f), new Color(1f, 0.86f, 0.6f) * 3.5f);
            var screenMaterial = SumoRuinGlow("SumoRuinScreen", new Color(1f, 0.35f, 0.12f), new Color(1f, 0.32f, 0.1f) * 2.5f);

            // The rusted wrecks: heavy (a car shoves one, it doesn't fly).
            foreach (var t in all.Where(x => x.name.StartsWith("BRK_wreck")))
                if (t.TryGetComponent(out Rigidbody body))
                {
                    body.mass = SumoRuinWreckMass;
                    body.linearDamping = 0.3f;
                    body.angularDamping = 0.5f;
                }

            // The four corner terraces: each under a pivot at its centre (the floor piece's origin), moved by
            // SumoRuinArena, colliders on the floor, the corner block and the barrel (not on the litter).
            var sections = new List<Transform>();
            var flameLights = new List<Light>();
            var flames = new List<Transform>();
            for (int k = 1; k <= 4; k++)
            {
                var floor = Named($"SECT_ruin_{k}_floor");
                if (!floor) continue;
                var pivot = new GameObject($"SECT_ruin_{k}").transform;
                pivot.SetParent(arena, false);
                pivot.SetPositionAndRotation(floor.position, Quaternion.identity);
                var pieces = all.Where(t => t && t.parent == arena && t.name.StartsWith($"SECT_ruin_{k}_")).ToList();
                var flame = Named($"FX_ruin_flame_s{k}");
                if (flame) pieces.Add(flame);
                foreach (var piece in pieces)
                {
                    piece.SetParent(pivot, true);
                    string n = piece.name;
                    bool solid = n.EndsWith("_floor") || n.EndsWith("_block") || n.EndsWith("_barrel");
                    if (solid && piece.TryGetComponent(out MeshFilter filter) && filter.sharedMesh)
                        piece.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                    if (n.EndsWith("_tufts") || n.EndsWith("_decals") || n.EndsWith("_deco"))
                        if (piece.TryGetComponent(out Renderer r)) r.shadowCastingMode = ShadowCastingMode.Off;
                }
                // No body on the pivot, kinematic or not: the bots take only body-less colliders for solid ground
                // (BotDriver.FixedGroundUnder, SumoMode.FloorAt), and with one they saw no floor on the terraces and
                // stood still. The slab only moves for the few seconds of its fall.
                if (flame)
                {
                    flames.Add(flame);
                    flameLights.Add(SumoRuinLight(pivot, $"FireLight_{k}", LightType.Point, flame.GetComponent<Renderer>().bounds.center + Vector3.up * 0.6f,
                        Quaternion.identity, new Color(1f, 0.55f, 0.2f), 2.6f, 9f));
                }
                sections.Add(pivot);
            }

            // Every flame glows (the four on the terraces and those down on the old pitch).
            var smokeAt = new List<Vector3>();
            var smokeScale = new List<float>();
            foreach (var t in all.Where(x => x && x.name.StartsWith("FX_ruin_flame")))
            {
                if (t.TryGetComponent(out Renderer r))
                {
                    r.sharedMaterial = flameMaterial;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                if (!flames.Contains(t)) flames.Add(t);
                smokeAt.Add(arena.InverseTransformPoint(r ? r.bounds.center + Vector3.up * 0.4f : t.position));
                smokeScale.Add(0.45f);
            }
            foreach (var t in all.Where(x => x && x.name.StartsWith("MK_RUIN_SMOKE_")))
            {
                smokeAt.Add(arena.InverseTransformPoint(t.position));
                smokeScale.Add(1.7f);
            }

            // The leaning floodlight: its glass glows, a spot from its head onto the arena.
            var floodLights = new List<Light>();
            var floodGlows = new List<Renderer>();
            var lens = Named("FX_ruin_floodlens_1");
            if (lens && lens.TryGetComponent(out Renderer lensRenderer))
            {
                lensRenderer.sharedMaterial = lensMaterial;
                lensRenderer.shadowCastingMode = ShadowCastingMode.Off;
                floodGlows.Add(lensRenderer);
                Vector3 head = lensRenderer.bounds.center;
                Vector3 aim = arena.position + Vector3.up * 2f;
                floodLights.Add(SumoRuinLight(arena, "FloodLight", LightType.Spot, head, Quaternion.LookRotation(aim - head),
                    new Color(1f, 0.88f, 0.66f), 6f, 90f, 48f));
            }

            Renderer screen = null;
            var screenT = Named("FX_ruin_screen");
            if (screenT && screenT.TryGetComponent(out screen))
            {
                screen.sharedMaterial = screenMaterial;
                screen.shadowCastingMode = ShadowCastingMode.Off;
            }

            SumoRuinCrows(arena, all);

            // The smoky orange afternoon: a low sun through haze, the sky the colour of the smoke.
            var atmosphere = arena.gameObject.AddComponent<DriftAtmosphere>();
            atmosphere.Configure(new Vector3(24f, 238f, 0f), new Color(1f, 0.62f, 0.36f), 1.25f,
                new Color(0.66f, 0.44f, 0.31f), 0.0075f, new Color(0.8f, 0.52f, 0.34f),
                new Color(0.78f, 0.55f, 0.42f), new Color(0.66f, 0.47f, 0.36f), new Color(0.24f, 0.19f, 0.16f), 1f);
            atmosphere.Within(140f).ClearToSky();

            var life = arena.gameObject.AddComponent<SumoRuinArena>();
            life.Configure(sections.ToArray(), floodLights.ToArray(), floodGlows.ToArray(), flames.ToArray(), flameLights.ToArray(),
                screen, smokeAt.ToArray(), smokeScale.ToArray());

            Debug.Log($"[CarParty] Kıyamet Stadyumu dressed: {sections.Count} terraces, {flames.Count} fires, {smokeAt.Count} smoke columns, " +
                      $"{all.Count(t => t && t.name.StartsWith("BRK_wreck"))} wrecks");
        }

        // Crows: flocks wheeling round the floodlight mast and over the scoreboard (PortGulls), made from the
        // crow template in the model (body and two wings), which then goes.
        static void SumoRuinCrows(Transform arena, List<Transform> all)
        {
            var body = all.FirstOrDefault(t => t && t.name == "FX_ruin_crow_body");
            var wingL = all.FirstOrDefault(t => t && t.name == "FX_ruin_crow_wingL");
            var wingR = all.FirstOrDefault(t => t && t.name == "FX_ruin_crow_wingR");
            var spots = all.Where(t => t && t.name.StartsWith("MK_RUIN_CROWS_")).OrderBy(t => t.name).ToList();
            if (body && wingL && wingR)
            {
                // The model's crow looks along Blender +Y, which is the arena's back (its starts face along Blender -Y):
                // turned round, it flies along the flock's +Z.
                var turn = Quaternion.Euler(0f, 180f, 0f);
                Quaternion inArena(Transform t) => Quaternion.Inverse(arena.rotation) * t.rotation;
                Vector3 offset(Transform t) => arena.InverseTransformVector(t.position - body.position);
                var parent = new GameObject("Crows").transform;
                parent.SetParent(arena, false);
                int n = 0;
                foreach (var spot in spots)
                {
                    var flock = new GameObject("Flock").transform;
                    flock.SetParent(parent, false);
                    flock.position = spot.position;
                    flock.rotation = Quaternion.identity;
                    flock.localScale = Vector3.one * 1.6f;
                    for (int b = 0; b < 4; b++)
                    {
                        var bird = new GameObject("Crow").transform;
                        bird.SetParent(flock, false);
                        // The first two children are the wings (PortGulls flaps them about the bird's forward axis).
                        foreach (var wing in new[] { wingL, wingR })
                        {
                            var hinge = new GameObject("Wing").transform;
                            hinge.SetParent(bird, false);
                            hinge.localPosition = turn * offset(wing);
                            var mesh = Object.Instantiate(wing.gameObject, hinge).transform;
                            mesh.name = wing.name;
                            mesh.SetLocalPositionAndRotation(Vector3.zero, turn * inArena(wing));
                        }
                        var bodyCopy = Object.Instantiate(body.gameObject, bird).transform;
                        bodyCopy.name = body.name;
                        bodyCopy.SetLocalPositionAndRotation(Vector3.zero, turn * inArena(body));
                        foreach (var r in bird.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                        n++;
                    }
                    flock.gameObject.AddComponent<PortGulls>().Configure(9f + 3f * spots.IndexOf(spot), 5.5f);
                }
                Debug.Log($"[CarParty] Kıyamet Stadyumu: {n} crows in {spots.Count} flocks");
            }
            foreach (var t in new[] { body, wingL, wingR })
                if (t) Object.DestroyImmediate(t.gameObject);
        }

        static Light SumoRuinLight(Transform parent, string name, LightType type, Vector3 position, Quaternion rotation, Color color,
            float intensity, float range, float spotAngle = 30f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var light = go.AddComponent<Light>();
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            if (type == LightType.Spot) light.spotAngle = spotAngle;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.Auto;
            return light;
        }

        static Material SumoRuinGlow(string name, Color color, Color emission)
        {
            var material = CreateMaterial(name, color, 0.1f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
