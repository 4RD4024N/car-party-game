using System.Collections.Generic;
using CarParty.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>Rising lava's crater: a stepped temple of the sun, ramps between its levels, the crater's wall round it all and the lava sheet that climbs it.
    /// Plain boxes here are what the cars drive on; what is seen is <see cref="LavaLook"/></summary>
    public partial class LavaMode
    {
        static readonly Color TargetGreen = new(0.3f, 1f, 0.45f);
        static readonly Color LavaHot = new(1f, 0.5f, 0.1f);

        static readonly int HotId = Shader.PropertyToID("_Hot"), GlowId = Shader.PropertyToID("_Glow"), ScaleId = Shader.PropertyToID("_Scale"),
            SwirlId = Shader.PropertyToID("_Swirl"), CenterId = Shader.PropertyToID("_Center");

        Transform root, lavaSheet;
        Material lavaMaterial, peakGlow;
        Mesh lavaMesh;
        readonly List<Mesh> made = new();
        Light lavaLight;

        protected override bool BuildsMap => true;

        protected override void BuildMap()
        {
            root = ArenaKit.Root(Climb ? Recipe != null ? "LavaTrack" : "LavaClimb" : "LavaCrater");
            if (Climb)
            {
                road = Recipe is { } recipe ? new LavaTrackRoad(root, center, recipe) : new LavaClimbRoad(root, center);
                falling = new LavaClimbFalls(root, center, road.Rock);
                RefreshClimb(LevelHere(0f));
                BuildLava();
                ClimbAir();
                return;
            }
            var registry = Surfaces.DriveSurfaces.Registry;
            void Ground(GameObject go, string surface)
            {
                var found = registry ? registry.Find(surface) : null;
                if (found) Surfaces.DriveSurfaceTag.Set(go, found);
                else Debug.LogError($"[Lava] No drive surface named {surface}.");
            }

            const float foot = -8f;
            // the crater floor, then three ever smaller levels on it; each a solid block
            Ground(Block("Ground", GroundHalf, GroundTop, foot), "Stone");
            Ground(Block("Tier1", Tier1Half, Tier1Top, GroundTop - 1f), "Stone");
            Ground(Block("Tier2", Tier2Half, Tier2Top, Tier1Top - 1f), "Stone");
            Ground(Block("Peak", PeakHalf, PeakTop, Tier2Top - 1f), "Stone");

            // ramps: four up to the first level at the middle of its sides, four up to the second shifted along, two up to the peak
            for (int side = 0; side < 4; side++)
            {
                var outward = Quaternion.Euler(0f, side * 90f, 0f) * Vector3.forward;
                var along = Quaternion.Euler(0f, side * 90f, 0f) * Vector3.right;
                Ground(Ramp("Ramp1", 18.2f, outward * (Tier1Half + 17f), GroundTop, outward * Tier1Half, Tier1Top, 11f), "Concrete");
                Ground(Ramp("Ramp2", 14.4f, outward * (Tier2Half + 13f) + along * 9f, Tier1Top, outward * Tier2Half + along * 9f, Tier2Top, 9f), "Concrete");
                if (side % 2 == 0)
                    Ground(Ramp("Ramp3", 13f, outward * (PeakHalf + 11.5f) - along * 5f, Tier2Top, outward * PeakHalf - along * 5f, PeakTop, 7f), "Concrete");
            }

            // the crater wall: the lava runs in the ring between it and the floor, so it is there from the start
            const float wallTop = PeakTop + 6f, wallThick = 6f;
            foreach (float s in new[] { -1f, 1f })
            {
                float at = s * (CraterHalf + wallThick * 0.5f);
                Unseen("CraterWall", W(at, (wallTop + foot) * 0.5f, 0f), new Vector3(wallThick, wallTop - foot, CraterHalf * 2f + wallThick * 2f));
                Unseen("CraterWall", W(0f, (wallTop + foot) * 0.5f, at), new Vector3(CraterHalf * 2f, wallTop - foot, wallThick));
            }
            Unseen("CraterBed", W(0f, foot - 1f, 0f), new Vector3(CraterHalf * 2f + wallThick * 2f, 2f, CraterHalf * 2f + wallThick * 2f));
            Dress(wallTop);

            // the peak's goal: a green glowing ring on top
            peakGlow = ArenaKit.Glow(new Color(TargetGreen.r, TargetGreen.g, TargetGreen.b, 0.6f), 1.8f);
            foreach (float s in new[] { -1f, 1f })
            {
                Glowing(ArenaKit.Box(root, "PeakEdge", W(s * (PeakHalf - 0.35f), PeakTop + 0.04f, 0f), new Vector3(0.5f, 0.06f, PeakHalf * 2f - 0.2f), TargetGreen, collider: false));
                Glowing(ArenaKit.Box(root, "PeakEdge", W(0f, PeakTop + 0.04f, s * (PeakHalf - 0.35f)), new Vector3(PeakHalf * 2f - 0.2f, 0.06f, 0.5f), TargetGreen, collider: false));
            }

            BuildLava();
        }

        GameObject Block(string name, float half, float top, float bottom) =>
            Unseen(name, W(0f, (top + bottom) * 0.5f, 0f), new Vector3(half * 2f, top - bottom, half * 2f));

        GameObject Unseen(string name, Vector3 at, Vector3 size, Quaternion? rotation = null)
        {
            var box = ArenaKit.Box(root, name, at, size, Color.gray, rotation);
            box.GetComponent<Renderer>().enabled = false;
            return box;
        }

        /// <summary>A ramp from a spot on a lower level (its top height) up to the edge of a higher one, its top face flush with both</summary>
        GameObject Ramp(string piece, float modelled, Vector3 lowPlan, float lowY, Vector3 highPlan, float highY, float width)
        {
            const float thick = 2f;
            Vector3 low = W(lowPlan.x, lowY, lowPlan.z), high = W(highPlan.x, highY, highPlan.z);
            Vector3 way = high - low;
            // the foot runs a little into the lower level, so there is no step onto it
            low -= way.normalized * 0.8f;
            way = high - low;
            var rotation = Quaternion.LookRotation(way.normalized, Vector3.up);
            if (LavaLook.Instance) LavaLook.Instance.Lay(piece, low, rotation, new Vector3(1f, 1f, way.magnitude / modelled));
            return Unseen("Ramp", (low + high) * 0.5f - rotation * Vector3.up * (thick * 0.5f), new Vector3(width, thick, way.magnitude), rotation);
        }

        /// <summary>The temple's stones over the blocks, the crater's columns with a face pouring lava on each side, the volcano outside.</summary>
        void Dress(float wallTop)
        {
            var look = LavaLook.Instance;
            if (!look)
            {
                Debug.LogError("[Lava] No Resources/LavaLook; the crater is not drawn.");
                return;
            }
            float[] tops = { GroundTop, Tier1Top, Tier2Top, PeakTop };
            for (int level = 0; level < tops.Length; level++)
            {
                look.Lay("Top" + level, W(0f, tops[level], 0f));
                for (int side = 0; side < 4; side++) look.Lay("Side" + level, W(0f, tops[level], 0f), side * 90f);
            }
            look.Lay("Sun", W(0f, PeakTop, 0f));
            for (int side = 0; side < 4; side++)
                foreach (var piece in new[] { "Columns", "Head", "Fall" }) look.Lay(piece, W(0f, 0f, 0f), side * 90f);
            look.Draw(root, made);

            look.Lay("Cone", W(0f, 0f, 0f));
            look.Lay("Peaks", W(0f, 0f, 0f));
            // boulders thrown out round the rim, so it reads as a volcano from afar
            var rng = new System.Random(4407);
            for (int i = 0; i < 28; i++)
            {
                float a = i / 28f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.15f, size = 5f + (float)rng.NextDouble() * 7f;
                var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float beyond = 8f + (float)rng.NextDouble() * 14f, r = (CraterHalf + beyond) / Mathf.Max(Mathf.Abs(way.x), Mathf.Abs(way.z));
                look.Lay("Boulder" + i % 2, W(way.x * r, wallTop - 1.5f - (beyond - 5f) * 1.2f, way.z * r), Quaternion.Euler(i * 47f, i * 101f, i * 31f), Vector3.one * size);
            }
            look.Draw(root, made, true);
        }

        void Glowing(GameObject shape)
        {
            var renderer = shape.GetComponent<Renderer>();
            renderer.sharedMaterial = peakGlow;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        void BuildLava()
        {
            var shader = Shader.Find(Recipe != null ? "CarParty/Lava Sea" : "CarParty/Tron Caldera Edge");
            var go = new GameObject("LavaSheet");
            go.transform.SetParent(root, false);
            go.transform.position = W(0f, LevelHere(0f), 0f);
            lavaSheet = go.transform;

            // one flat grid over the whole crater (corners and middle get their own vertices, so the fog reads right far off)
            int cells = Climb ? 24 : 8;
            float half = Climb ? ClimbSheet : CraterHalf + 0.5f;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            for (int z = 0; z <= cells; z++)
                for (int x = 0; x <= cells; x++)
                {
                    vertices.Add(new Vector3(Mathf.Lerp(-half, half, x / (float)cells), 0f, Mathf.Lerp(-half, half, z / (float)cells)));
                    uvs.Add(new Vector2(0f, Climb ? 0.42f : 0.8f));
                    colors.Add(Color.white);
                }
            for (int z = 0; z < cells; z++)
                for (int x = 0; x < cells; x++)
                {
                    int a = z * (cells + 1) + x, b = a + 1, c = a + cells + 1, d = c + 1;
                    triangles.AddRange(new[] { a, c, b, b, c, d });
                }
            lavaMesh = new Mesh { name = "LavaSheet" };
            lavaMesh.SetVertices(vertices);
            lavaMesh.SetUVs(0, uvs);
            lavaMesh.SetColors(colors);
            lavaMesh.SetTriangles(triangles, 0);
            lavaMesh.RecalculateNormals();
            lavaMesh.RecalculateBounds();
            made.Add(lavaMesh);
            go.AddComponent<MeshFilter>().sharedMesh = lavaMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            if (shader && Recipe != null) lavaMaterial = new Material(shader) { name = "LavaSheet" };
            else if (shader)
            {
                lavaMaterial = new Material(shader) { name = "LavaSheet" };
                lavaMaterial.SetColor(HotId, Climb ? new Color(1f, 0.3f, 0.03f) : LavaHot);
                lavaMaterial.SetFloat(GlowId, Climb ? 0.95f : 2.2f);
                lavaMaterial.SetFloat(ScaleId, Climb ? 14f : 3.2f);
                lavaMaterial.SetFloat(SwirlId, 0.01f);
                lavaMaterial.SetVector(CenterId, go.transform.position);
            }
            else
            {
                Debug.LogError("[Lava] The lava's shader was not found; it is drawn flat.");
                lavaMaterial = ArenaKit.Glow(new Color(LavaHot.r, LavaHot.g, LavaHot.b, 1f), 2f);
            }
            renderer.sharedMaterial = lavaMaterial;

            // the lava lights the levels' sides from below as it climbs
            var lightGo = new GameObject("LavaLight");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = Vector3.up * 3f;
            lavaLight = lightGo.AddComponent<Light>();
            lavaLight.type = LightType.Point;
            lavaLight.color = new Color(1f, 0.45f, 0.15f);
            lavaLight.range = 90f;
            lavaLight.intensity = 3f;
            lavaLight.shadows = LightShadows.None;
        }

        protected override void ClearMap()
        {
            ClearClimb();
            foreach (var m in made)
                if (m) Destroy(m);
            made.Clear();
            if (lavaMaterial) Destroy(lavaMaterial);
            if (peakGlow) Destroy(peakGlow);
            lavaMaterial = peakGlow = null;
            lavaMesh = null;
            lavaLight = null;
            if (root) Destroy(root.gameObject);
            root = null;
            lavaSheet = null;
        }

        void Update()
        {
            if (!lavaSheet) return;
            var gm = GameManager.Instance;
            bool live = gm && gm.IsSpawned && gm.Mode == this;
            float level = live ? Level : LevelHere(0f);
            var at = W(0f, level, 0f);
            lavaSheet.position = at;
            if (road != null)
            {
                RefreshClimb(level);
                // the mountain hides a light in the middle: it goes along under the camera
                var eye = Camera.main;
                // a road that runs away takes its sea along: the melt is drawn on the world, so only the sheet's edge moves
                if (Recipe != null && eye) lavaSheet.position = new Vector3(eye.transform.position.x, at.y, eye.transform.position.z);
                if (lavaLight && eye) lavaLight.transform.position = new Vector3(eye.transform.position.x, at.y + 3f, eye.transform.position.z);
            }
            if (lavaMaterial && lavaMaterial.HasProperty(CenterId)) lavaMaterial.SetVector(CenterId, at);
            // the lava beats brighter while it climbs
            bool rising = live && !Climb && NextRise(LavaSeconds(), out _, out bool r) && r || live && Climb && LavaSeconds() > LavaClimbPath.LavaWait;
            float glow = rising ? 2.6f + 0.4f * Mathf.Sin(Time.time * 5f) : 2.2f;
            // by daylight, a sheet this wide washes out at the crater's glow
            if (Climb) glow *= 0.43f;
            if (lavaMaterial && lavaMaterial.HasProperty(GlowId)) lavaMaterial.SetFloat(GlowId, glow);
            if (lavaLight) lavaLight.intensity = rising ? 4f : 3f;
            if (peakGlow) ArenaKit.SetGlow(peakGlow, new Color(TargetGreen.r, TargetGreen.g, TargetGreen.b, 0.5f + 0.15f * Mathf.Sin(Time.time * 3f)), 1.8f);
        }
    }
}
