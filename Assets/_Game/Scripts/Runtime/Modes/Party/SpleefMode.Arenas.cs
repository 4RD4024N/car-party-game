using System.Collections.Generic;
using CarParty.Fx;
using CarParty.Modes.Hud;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The collapsing-floor arenas: each is a <see cref="Map"/> in its own SpleefMode.Map.*.cs, built in code on every machine</summary>
    public partial class SpleefMode
    {
        static readonly System.Func<Map>[] Maps =
        {
            () => new PirateShipMap(),
            () => new SpaceStationMap(),
            () => new TempleMap(),
            () => new FoundryMap(),
        };

        static int Arenas => Maps.Length;
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.spleef." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        int lastArena = -1;
        [Tooltip("Always this arena (0 Korsan Gemisi, 1 Uzay İstasyonu, 2 Antik Tapınak, 3 Dökümhane), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        Map map;
        int mapFor = -1;

        /// <summary>The arena of the current map choice, made once per choice</summary>
        Map Current
        {
            get
            {
                if (map == null || mapFor != Arena)
                {
                    map?.Dispose();
                    map = Maps[Arena]();
                    map.Mode = this;
                    mapFor = Arena;
                    floor = null;
                    pieceFloor = null;
                    chipFloor = null;
                }
                return map;
            }
        }

        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        /// <summary>One arena. Runs on every machine except <see cref="ServerTick"/> and <see cref="ServerBeginRound"/> (host only); visuals read the cells or <see cref="PartyModeNet.ServerNow"/>, never host-only fields</summary>
        abstract class Map
        {
            public SpleefMode Mode;

            /// <summary>The DriveSurface (by name, Resources/DriveSurfaces) the cells are for tyre sound, marks and dust; null: guessed from their names and colour</summary>
            public virtual string Ground => null;
            /// <summary>A car this far under the court is out (m)</summary>
            public virtual float FallDepth => Mode.fallDepth;
            /// <summary>The cells' shape, size and number (<see cref="SpleefMode.Hexagons"/> for a new arena): all the floor needs to know</summary>
            public virtual FloorPlan Layout => Mode.Hexagons;
            /// <summary>Small pieces along a block, about a tyre across each: what a car breaks out of the floor. At most 128 in a block (<see cref="FloorField"/>)</summary>
            public virtual int Split => 8;
            /// <summary>The floor's outline where it is not the blocks' own: true for a point (from the floor's middle) that has floor. Null: all of them</summary>
            public virtual System.Func<Vector3, bool> Stands => null;
            public abstract Color CellColor(int x, int z);
            /// <summary>How the pattern lies on a square block (degrees): a random quarter turn, so the floor is no wallpaper. A floor of hexagons has a paving of its own</summary>
            public virtual float CellTurn(int x, int z) => Layout.Hex ? 0f : 90f * (int)(Mode.Hash(z, x) * 4f);
            /// <summary>Which of the look's pictures a block wears</summary>
            public virtual int CellPicture(int x, int z) => 0;
            /// <summary>Things lying on one block, put under <paramref name="props"/>: each goes with the first piece under it that goes. <paramref name="top"/>: the block's middle, on the floor</summary>
            public virtual void DressCell(Transform props, Vector3 top, int x, int z) { }
            /// <summary>A cell missing from the start of every round</summary>
            public virtual bool Carved(int x, int z) => false;
            /// <summary>Everything that is not a cell: backdrop, light, sky. Under <see cref="Scenery"/>; colliders off</summary>
            public abstract void BuildScenery();
            /// <summary>Host, after the floor is reset and carved</summary>
            public virtual void ServerBeginRound(PartyModeNet net) { }
            /// <summary>Host, every playing frame: the map's own rule, crumbling cells through <see cref="SpleefMode.CrumbleCell"/></summary>
            public virtual void ServerTick(PartyModeNet net, double now) { }
            /// <summary>Every machine, every frame while the map is shown: motion and effects</summary>
            public virtual void Frame(PartyModeNet net, double now) { }
            /// <summary>Loc key of a one-line hint added to the rules, or null</summary>
            public virtual string TipKey => null;
            /// <summary>Big centre text while the map's own event is coming</summary>
            public virtual bool CenterText(double now, out HudText main, out HudText sub)
            {
                main = sub = default;
                return false;
            }
            /// <summary>Frees what the map made outside <see cref="Scenery"/> (materials are freed for you if made with <see cref="SpleefMode.Material"/>)</summary>
            public virtual void Dispose() { }

            /// <summary>The floor's look: one of the map's own shaders that knows SPLEEF_FLOOR (SpleefShared.hlsl), a material nothing else wears</summary>
            public virtual Material CellLook => null;

            /// <summary>How far each block glows by the map's own heat (0: not); null: no such rule</summary>
            public virtual float[] Heat => null;

            /// <summary>Dust a breaking block lets go</summary>
            public virtual Color DustColor => new(0.62f, 0.6f, 0.56f, 0.5f);

            /// <summary>Material of one of the map's own shaders (Resources/Shaders/Spleef*), kept and never destroyed; null when the shader is missing</summary>
            protected static Material Look(string shader, string name)
            {
                if (looks.TryGetValue(name, out var kept) && kept) return kept;
                var found = Shader.Find(shader);
                kept = found ? new Material(found) { name = name } : null;
                if (kept && Palette is { } palette && kept.HasProperty("_BaseMap")) kept.SetTexture("_BaseMap", palette);
                looks[name] = kept;
                return kept;
            }

            /// <summary>What the model (and everything under it) draws with the arena palette, it draws with <paramref name="look"/></summary>
            protected static void Wear(GameObject model, Material look)
            {
                if (!model || !look) return;
                var palette = ArenaKit.Palette;
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    var materials = r.sharedMaterials;
                    bool any = false;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        if (!materials[i] || materials[i] != palette) continue;
                        materials[i] = look;
                        any = true;
                    }
                    if (any) r.sharedMaterials = materials;
                }
            }

            /// <summary>The palette sheet the arena models are drawn with</summary>
            protected static Texture Palette
            {
                get
                {
                    var m = ArenaKit.Palette;
                    if (!m) return null;
                    return m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.mainTexture;
                }
            }

            static readonly Dictionary<string, Material> looks = new();

        }

        static readonly Color Iron = new(0.23f, 0.235f, 0.255f);

        readonly List<Material> sceneryMaterials = new();

        void CarveFloor(PartyModeNet net)
        {
            if (!net.IsServer) return;
            for (int i = 0; i < CellCount; i++)
            {
                var (x, z) = Floor.Spot(i);
                if (!Current.Carved(x, z)) continue;
                net.SetCell(i, PartyModeNet.MakeCell(PartyModeNet.Gone, 0));
                net.Floor.GoBlock(i, 0f);
            }
        }

        /// <summary>A map's rule takes a whole block: it goes after <paramref name="warning"/> seconds (shown on every machine)</summary>
        void CrumbleCell(int index, float warning)
        {
            var net = PartyModeNet.Instance;
            if (net && net.IsServer && index >= 0 && index < CellCount) CrumbleBlock(index, net.ServerNow, warning);
        }

        int CellIndex(int x, int z) => x < 0 || z < 0 || x >= ArenaSide || z >= ArenaSide ? -1 : z * ArenaSide + x;

        // most of the block still stands and no rule of the map is taking it
        bool CellSolid(int index)
        {
            var net = PartyModeNet.Instance;
            if (!net || !net.Floor.Ready || index < 0 || index >= CellCount) return false;
            int standing = 0, per = Pieces.Per;
            for (int i = index * per; i < (index + 1) * per; i++)
                if (net.Floor.Solid(i)) standing++;
            return standing * 3 >= per * 2;
        }

        float Hash(int x, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(z * 19349663) ^ (uint)(ArenaSide * 83492791);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (h & 0xffff) / 65536f;
            }
        }

        void BuildScenery() => Current.BuildScenery();

        void DisposeScenery()
        {
            map?.Dispose();
            foreach (var m in sceneryMaterials) if (m) Destroy(m);
            sceneryMaterials.Clear();
        }

        Material Material(Material m)
        {
            sceneryMaterials.Add(m);
            return m;
        }

        Transform Scenery(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        GameObject Prop(Transform parent, string name, Vector3 position, Vector3 size, Color color, Quaternion? rotation = null, string art = null,
            bool shadows = true)
        {
            var go = ArenaKit.Box(parent, name, position, size, color, rotation, collider: false, art: art);
            var c = go.GetComponent<Collider>();
            if (c) c.enabled = false;
            if (!shadows)
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        void Sheet(Transform parent, string name, float depth, float size, Color color, float brightness)
        {
            var go = Prop(parent, name, center - Vector3.up * depth, new Vector3(size, 0.5f, size), color, shadows: false);
            var material = ArenaKit.Glow(color, brightness);
            material.SetFloat("_ZWrite", 1f);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.GeometryLast;
            sceneryMaterials.Add(material);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.receiveShadows = false;
        }

        void Air(Vector3 sunAngles, Color sun, float strength, Color fog, float density, Color sky, Color ambientSky, Color ambientEquator,
            Color ambientGround, float ambient)
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            at.AddComponent<DriftAtmosphere>()
                .Configure(sunAngles, sun, strength, fog, density, sky, ambientSky, ambientEquator, ambientGround, ambient);
            at.GetComponent<DriftAtmosphere>().ClearToSky();
        }
    }
}
