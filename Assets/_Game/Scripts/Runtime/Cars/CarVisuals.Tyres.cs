using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    // which tread and sidewall a tyre wears (Resources/Tyres, drawn by ArtSource/Tyres/gen_tyres.py); the shader wraps them round the axle
    public partial class CarVisuals
    {
        enum TyreKind { Road, Sport, Touring, Classic, Terrain, Slick }

        // by the library model's name; any other car is on road tyres
        static readonly Dictionary<string, TyreKind> ModelTyres = new()
        {
            ["sedan"] = TyreKind.Touring, ["mercedes-w124"] = TyreKind.Touring, ["saloon-80s"] = TyreKind.Touring, ["patrol-sedan"] = TyreKind.Touring, ["interceptor"] = TyreKind.Sport,
            ["van"] = TyreKind.Touring, ["mitsubishi-l300"] = TyreKind.Touring, ["pickup-w470"] = TyreKind.Touring,
            ["sedan-sports"] = TyreKind.Sport, ["hatchback-sports"] = TyreKind.Sport, ["race-future"] = TyreKind.Sport,
            ["lamborghini-countach"] = TyreKind.Sport, ["porsche-911"] = TyreKind.Sport, ["porsche-992"] = TyreKind.Sport,
            ["s13-coupe"] = TyreKind.Sport, ["s1-quattro"] = TyreKind.Sport, ["rally-sedan"] = TyreKind.Sport, ["rally-hatch"] = TyreKind.Sport, ["rally-wedge"] = TyreKind.Sport, ["roadster-90s"] = TyreKind.Sport, ["coupe-g22"] = TyreKind.Sport, ["muscle-s197"] = TyreKind.Sport,
            ["coupe-fd"] = TyreKind.Sport, ["coupe-r34"] = TyreKind.Sport, ["coupe-a80"] = TyreKind.Sport, ["coupe-v10"] = TyreKind.Sport, ["hyper-v12"] = TyreKind.Sport, ["gt-v8"] = TyreKind.Sport, ["hatch-80s"] = TyreKind.Sport,
            ["dodge-charger-1969"] = TyreKind.Classic, ["pony-60s"] = TyreKind.Classic, ["muscle-70"] = TyreKind.Classic, ["muscle-66"] = TyreKind.Classic, ["pickup-c10"] = TyreKind.Classic, ["fiat-126p-mavi"] = TyreKind.Classic,
            ["suv"] = TyreKind.Terrain, ["truck"] = TyreKind.Terrain, ["lada-niva"] = TyreKind.Terrain, ["creature"] = TyreKind.Terrain, ["pickup-p703"] = TyreKind.Terrain, ["pickup-an120"] = TyreKind.Terrain,
            ["race"] = TyreKind.Slick,
        };

        // the garage's tyres in KitSlot.Tyre order: road, whitewall, off-road, slick, red line
        static readonly TyreKind[] KitTyres = { TyreKind.Road, TyreKind.Classic, TyreKind.Terrain, TyreKind.Slick, TyreKind.Road };

        // tiles round the tyre; an off-road tile is two shoulder blocks long
        const float TreadTiles = 7f, TerrainTiles = KitWheels.Blocks / 2f;

        static readonly int TreadMapId = Shader.PropertyToID("_TreadMap"), WallMapId = Shader.PropertyToID("_WallMap"), ShapeId = Shader.PropertyToID("_Shape"),
            PhaseId = Shader.PropertyToID("_Phase");
        static readonly Dictionary<string, Texture2D> TyreMaps = new();
        struct TyreShape
        {
            public TyreKind kind;
            public float half, bead, turn;
        }
        // measured once for each tyre mesh: every car of the model wears the same four
        static readonly Dictionary<(Mesh mesh, int slot, TyreKind asked, bool flipped), TyreShape> TyreShapes = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTyreShapes() => TyreShapes.Clear();

        static readonly List<Vector3> TyreVertices = new();
        static readonly List<int> TyreIndices = new();

        /// <summary>The tread and sidewall of a model's own tyre, on a Car Tyre material already on that renderer's slot.</summary>
        public static void WearModelTyre(Material tyre, Renderer renderer, int slot, string model, Vector3 carRight)
        {
            if (!renderer.TryGetComponent(out MeshFilter filter)) return;
            ShapeTyre(tyre, renderer, slot);
            WearTyre(tyre, filter.sharedMesh, slot, ModelTyres.TryGetValue(model, out var kind) ? kind : TyreKind.Road, renderer.transform, carRight);
        }

        static void WearTyre(Material tyre, Mesh mesh, int slot, TyreKind kind, Transform wheel, Vector3 carRight)
        {
            using var _ = TyresMarker.Auto();
            Vector4 hub = tyre.GetVector(HubId);
            if (!mesh || !mesh.isReadable || slot >= mesh.subMeshCount || hub.w <= 0f) return;
            Vector3 axle = tyre.GetVector(AxleId), centre = hub;
            // both sides' axles point to the car's right: the arrows of the tread then turn the same way
            bool flipped = Vector3.Dot(wheel.TransformDirection(axle), carRight) < 0f;
            if (flipped) axle = -axle;
            var key = (mesh, slot, kind, flipped);
            if (!TyreShapes.TryGetValue(key, out var shape)) TyreShapes[key] = shape = MeasureTyre(mesh, slot, kind, axle, centre, hub.w);
            if (shape.half <= 0f) return;
            kind = shape.kind;
            float half = shape.half, bead = shape.bead;

            var wall = kind switch
            {
                TyreKind.Sport or TyreKind.Slick => "Wall_sport",
                TyreKind.Classic => "Wall_classic",
                TyreKind.Terrain => "Wall_terrain",
                _ => "Wall_road",
            };
            var treadMap = TyreMap("Tread_" + kind.ToString().ToLowerInvariant());
            var wallMap = TyreMap(wall);
            if (!treadMap || !wallMap) return;
            tyre.SetVector(AxleId, axle);
            tyre.SetTexture(TreadMapId, treadMap);
            tyre.SetTexture(WallMapId, wallMap);
            // the drawn blocks lie on the modelled ones, which leave the drawing alone, and a slick has no groove; elsewhere a cut groove is plain and dark
            bool blocks = kind == TyreKind.Terrain;
            tyre.SetVector(ShapeId, new Vector4(half, bead / hub.w, blocks ? TerrainTiles : TreadTiles, blocks || kind == TyreKind.Slick ? 0f : 1f));
            // in the drawing the outer side's gap is a quarter tile on
            tyre.SetFloat(PhaseId, blocks ? shape.turn - 0.25f / TerrainTiles : 0f);
        }

        // half width and bead from the tyre itself, and whether grooves are cut into it
        static TyreShape MeasureTyre(Mesh mesh, int slot, TyreKind kind, Vector3 axle, Vector3 centre, float radius)
        {
            mesh.GetVertices(TyreVertices);
            mesh.GetIndices(TyreIndices, slot);
            float half = 0f, bead = radius;
            // a corner is in some six triangles
            var once = new List<int>();
            var met = new bool[TyreVertices.Count];
            foreach (int i in TyreIndices)
            {
                if (met[i]) continue;
                met[i] = true;
                once.Add(i);
            }
            foreach (int i in once)
            {
                Vector3 from = TyreVertices[i] - centre;
                float a = Vector3.Dot(from, axle);
                half = Mathf.Max(half, Mathf.Abs(a));
                bead = Mathf.Min(bead, (from - axle * a).magnitude);
            }
            if (half <= 0f) return default;
            bool middle = false, pairs = false;
            foreach (int i in once)
            {
                Vector3 from = TyreVertices[i] - centre;
                float a = Vector3.Dot(from, axle), r = (from - axle * a).magnitude / radius;
                if (r > 0.988f || r < 0.93f) continue;
                float x = Mathf.Abs(a) / half;
                middle |= x < 0.085f;
                pairs |= x > 0.085f && x < 0.24f;
            }
            // drawn grooves lie on the cut ones: three (one in the middle) or four
            if (middle && kind is (TyreKind.Sport or TyreKind.Touring)) kind = TyreKind.Road;
            else if (!middle && pairs && kind is (TyreKind.Road or TyreKind.Classic)) kind = TyreKind.Touring;
            return new TyreShape { kind = kind, half = half, bead = bead, turn = kind == TyreKind.Terrain ? GapTurn(axle, centre, half, radius) : 0f };
        }

        // where round the axle (turns, as CarTyre.shader counts them) a gap between the + side's modelled blocks is; 0 without any
        static float GapTurn(Vector3 axle, Vector3 centre, float half, float radius)
        {
            Vector3 t = Vector3.Cross(axle, Mathf.Abs(axle.y) < 0.9f ? Vector3.up : Vector3.right).normalized, b = Vector3.Cross(axle, t);
            Vector2 sum = Vector2.zero;
            foreach (int i in TyreIndices)
            {
                Vector3 from = TyreVertices[i] - centre;
                float a = Vector3.Dot(from, axle);
                if (a < 0.64f * half || a > 0.74f * half) continue;
                float r = (from - axle * a).magnitude / radius;
                if (r < 0.9f || r > 0.985f) continue;
                float angle = Mathf.Atan2(Vector3.Dot(from, b), Vector3.Dot(from, t)) * KitWheels.Blocks;
                sum += new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            return sum == Vector2.zero ? 0f : Mathf.Atan2(sum.y, sum.x) / (2f * Mathf.PI * KitWheels.Blocks);
        }

        static Texture2D TyreMap(string name)
        {
            if (!TyreMaps.TryGetValue(name, out var map) || !map) TyreMaps[name] = map = Resources.Load<Texture2D>("Tyres/" + name);
            return map;
        }
    }
}
