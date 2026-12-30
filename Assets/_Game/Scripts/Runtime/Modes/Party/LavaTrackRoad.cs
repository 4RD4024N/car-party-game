using System.Collections.Generic;
using System.Threading.Tasks;
using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>A generated map's road on this machine: its legs are worked out on another thread as the cars come up to them, the planks of its bridges fall as the lava
    /// comes near, and the far mountains go along with the camera.</summary>
    public sealed class LavaTrackRoad : LavaRoad
    {
        const int MostLegs = 60;
        // a plank lets go with the lava this far under it, shakes so long, and is gone so long after that
        const float LetsGo = 13f, Shakes = 0.7f, Falls = 2.5f;

        sealed class Plank
        {
            public GameObject go;
            public BoxCollider solid;
            public Pose home;
            public float gone;
        }

        readonly LavaRecipe recipe;
        readonly Dictionary<string, LavaTrackShape.Model> models = new();
        readonly Dictionary<int, Task<LavaTrackShape>> working = new();
        readonly Dictionary<int, List<Plank>> planks = new();
        readonly Stack<Plank> sparePlanks = new();
        readonly List<int> late = new();
        readonly MeshFilter deck;
        readonly DriveSurface wood;
        readonly Transform peaks;
        LavaTrack track;

        public LavaTrackRoad(Transform parent, Vector3 centre, LavaRecipe recipe) : base(parent, centre, "TrackRoad")
        {
            this.recipe = recipe;
            var look = LavaLook.Instance;
            rock = Themed("CarParty/Lava Climb Rock", recipe.rock);
            rock.SetVector(AxisId, centre);
            rock.SetFloat("_Facing", 1f);
            rock.SetColor("_Layer", recipe.layer);
            rock.SetColor("_Ash", recipe.ledge);
            rock.SetFloat("_CrackShare", recipe == LavaRecipe.Glacier ? 0f : 0.13f);
            if (recipe != LavaRecipe.Canyon) loose = Themed("CarParty/Lava Climb Rock", recipe.rock);
            rock.SetFloat("_Hex", recipe.columns ? 1f : 0f);
            // far off, beds of stone would be stripes
            distant = recipe == LavaRecipe.Glacier ? rock : new Material(rock) { name = "Distant" };
            if (recipe != LavaRecipe.Canyon) distant.SetColor("_Layer", Color.clear);
            if (recipe == LavaRecipe.Glacier)
            {
                distant.SetFloat("_Grain", 0.28f);
                rock = Themed("CarParty/Lava Ice", recipe.rock);
                rock.SetVector(AxisId, centre);
            }
            stream = Themed("CarParty/Lava Flow", LavaHot);
            stream.SetFloat(WidthId, LavaTrackShape.StreamHalf);
            stream.SetFloat("_FallWidth", LavaTrackShape.FallHalf);
            Material Of(string name, Color instead)
            {
                var made = look ? look.Paint(name) : null;
                return made ? new Material(made) : Painted(instead);
            }
            var found = look ? look.Road(recipe.road) : null;
            var paved = found ? new Material(found) : Painted(new Color(0.42f, 0.38f, 0.36f), Fx.MapPaint.Kind.Asphalt);
            var ground = recipe.ground == null ? rock : Of(recipe.ground, recipe.rock);
            var all = new List<Material> { paved, ground, Painted(EdgeLine), Painted(RailRed), Painted(OpenLine), stream };
            foreach (string paint in recipe.paints) all.Add(Of(paint, recipe.rockLight));
            materials = all.ToArray();
            foreach (string name in recipe.Models) Take(look, name);
            deck = look ? look.Piece(recipe.deck) : null;
            wood = DriveSurfaces.Registry ? DriveSurfaces.Registry.Find(recipe.deckSurface) : null;
            peaks = Scenery(recipe.backdrop);
            // beyond the last leg, or the road would run into one
            peaks.localScale = Vector3.one * recipe.backdropScale;
        }

        void Take(LavaLook look, string name)
        {
            if (models.ContainsKey(name)) return;
            var piece = look ? look.Piece(name) : null;
            if (!piece)
            {
                Debug.LogError($"[Lava] No model named {name}.");
                return;
            }
            var mesh = piece.sharedMesh;
            var with = piece.GetComponent<MeshRenderer>().sharedMaterials;
            var model = new LavaTrackShape.Model { vertices = mesh.vertices, colors = mesh.colors, run = mesh.uv2 };
            // the export's +y comes in as -z: turned, so that it is up the road and x to the right
            for (int i = 0; i < model.vertices.Length; i++) model.vertices[i] = new Vector3(-model.vertices[i].x, model.vertices[i].y, -model.vertices[i].z);
            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                string paint = with[i] ? with[i].name.Substring(with[i].name.LastIndexOf('_') + 1) : "";
                int own = System.Array.IndexOf(recipe.paints, paint), part = paint switch { "Rock" => LavaTrackShape.Rock, "White" => LavaTrackShape.Line, "Red" => LavaTrackShape.Red, "Stream" => LavaTrackShape.Lava, _ => own >= 0 ? LavaTrackShape.Painted + own : paint is "Wood" or "Iron" ? LavaTrackShape.Iron : -1 };
                if (part >= 0) model.parts.Add((part, mesh.GetTriangles(i)));
                else Debug.LogError($"[Lava] {name}: no place for the paint {paint}.");
            }
            models[name] = model;
        }

        protected override (int first, int last) Wanted(float lava, float highest)
        {
            int first = Mathf.Max(-2, LavaTrack.LegAt((lava - 3f) / LavaRoute.Grade)), last = LavaTrack.LegAt(Mathf.Max(lava, highest) / LavaRoute.Grade) + recipe.ahead;
            return (first, Mathf.Min(last, first + MostLegs - 1));
        }

        protected override int LegAt(float height) => LavaTrack.LegAt(height / LavaRoute.Grade);

        protected override int AtOnce => 2;

        LavaTrack Track => track != null && track.seed == seed ? track : track = LavaTrack.For(recipe, seed);

        protected override bool Ready(int n)
        {
            if (working.TryGetValue(n, out var work)) return work.IsCompleted;
            var on = Track;
            working[n] = Task.Run(() => LavaTrackShape.Leg(on, n, models));
            return false;
        }

        protected override List<Pose> Fill(int n, Mesh look, Mesh solid)
        {
            LavaTrackShape shape;
            // the last round's leg by the same number is no use
            if (working.Remove(n, out var work) && !work.IsFaulted && work.Result.Of == Track) shape = work.Result;
            else shape = LavaTrackShape.Leg(Track, n, models);
            shape.Into(look, solid);
            var here = planks[n] = new List<Plank>();
            foreach (var plank in shape.planks) here.Add(Lay(plank));
            return shape.rails;
        }

        protected override void Gone(int n)
        {
            if (!planks.Remove(n, out var here)) return;
            foreach (var plank in here)
            {
                plank.go.SetActive(false);
                sparePlanks.Push(plank);
            }
        }

        Plank Lay(LavaTrackShape.Plank at)
        {
            var plank = sparePlanks.Count > 0 ? sparePlanks.Pop() : MakePlank();
            plank.home = at.pose;
            plank.go.transform.localScale = new Vector3(at.wide, 1f, 1f);
            Whole(plank);
            return plank;
        }

        static void Whole(Plank plank)
        {
            plank.gone = 0f;
            plank.go.transform.SetLocalPositionAndRotation(plank.home.position, plank.home.rotation);
            plank.solid.enabled = true;
            plank.go.SetActive(true);
        }

        Plank MakePlank()
        {
            var go = new GameObject("BridgePlank");
            go.transform.SetParent(root, false);
            if (deck)
            {
                go.AddComponent<MeshFilter>().sharedMesh = deck.sharedMesh;
                var from = deck.GetComponent<MeshRenderer>().sharedMaterials;
                for (int i = 0; i < from.Length; i++) from[i] = from[i] && from[i].name.EndsWith("_" + recipe.paints[0]) ? materials[LavaTrackShape.Timber] : from[i] ? from[i] : materials[LavaTrackShape.Iron];
                go.AddComponent<MeshRenderer>().sharedMaterials = from;
            }
            var box = go.AddComponent<BoxCollider>();
            box.center = Vector3.down * 0.15f;
            box.size = new Vector3(1f, 0.3f, LavaTrackShape.PlankLong);
            if (wood) DriveSurfaceTag.Set(go, wood);
            return new Plank { go = go, solid = box };
        }

        protected override void After(float lava, float highest, bool atOnce)
        {
            foreach (var here in planks.Values)
                foreach (var plank in here) Hold(plank, lava);
            distant.SetFloat(LavaYId, baseY + lava);
            stream.SetFloat(LavaYId, baseY + lava);
            // what was worked out for a leg nobody came to
            var (first, last) = Wanted(lava, highest);
            late.Clear();
            foreach (var (n, work) in working)
                if ((n < first || n > last) && work.IsCompleted) late.Add(n);
            foreach (int n in late) working.Remove(n);
            var eye = Application.isPlaying ? Camera.main : null;
            var at = eye ? eye.transform.position - root.position : Vector3.zero;
            peaks.localPosition = new Vector3(at.x, lava, at.z);
        }

        static void Hold(Plank plank, float lava)
        {
            // the lava is back down: a new round
            if (plank.gone > 0f && plank.home.position.y - lava > LetsGo + 8f) Whole(plank);
            if (plank.gone <= 0f && plank.home.position.y - lava > LetsGo || plank.gone > Shakes + Falls) return;
            plank.gone += Time.deltaTime;
            float t = plank.gone, id = plank.home.position.x * 1.7f + plank.home.position.z;
            var tr = plank.go.transform;
            if (t < Shakes)
            {
                tr.localPosition = plank.home.position + plank.home.rotation * new Vector3(0f, Mathf.Sin(t * 47f + id) * 0.05f, 0f);
                tr.localRotation = plank.home.rotation * Quaternion.Euler(Mathf.Sin(t * 41f + id) * 1.4f, 0f, Mathf.Sin(t * 37f + id) * 1.8f);
                return;
            }
            plank.solid.enabled = false;
            float down = t - Shakes;
            tr.localPosition = plank.home.position + Vector3.down * (9f * down * down);
            tr.localRotation = plank.home.rotation * Quaternion.Euler(Mathf.Sin(id) * 70f * down, 0f, Mathf.Cos(id * 1.3f) * 90f * down);
            if (t > Shakes + Falls) plank.go.SetActive(false);
        }

        public override void Clear()
        {
            working.Clear();
            planks.Clear();
            sparePlanks.Clear();
            base.Clear();
        }
    }
}
