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
            () => new GiantKitchenMap(),
            () => new TempleMap(),
            () => new FoundryMap(),
        };

        static int Arenas => Maps.Length;
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.spleef." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        int lastArena = -1;
        [Tooltip("Always this arena (0 Korsan Gemisi, 1 Uzay İstasyonu, 2 Dev Mutfak, 3 Antik Tapınak, 4 Dökümhane), to try one out; -1: another each time.")]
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
            /// <summary>A six-sided floor of hexagons (<see cref="HexCells"/>) in place of the square one; <see cref="CellArt"/> and <see cref="CellTurn"/> are not used then</summary>
            public virtual bool Hex => false;
            /// <summary>One square to the next on a square floor (m)</summary>
            public virtual float SquareCell => Mode.cellSize;
            /// <summary>Model key for every cell (an FBX in Art/Resources/Party), or null for a plain box</summary>
            public virtual string CellArt => null;
            public abstract Color CellColor(int x, int z);
            /// <summary>Default: a random quarter turn so the floor is no wallpaper</summary>
            public virtual Quaternion CellTurn(int x, int z) => Quaternion.Euler(0f, 90f * (int)(Mode.Hash(z, x) * 4f), 0f);
            /// <summary>Extra pieces on one cell (children of it, so they fall with it)</summary>
            public virtual void DressCell(GameObject cell, int x, int z) { }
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
            /// <summary>Multiplier on the time a cell takes to crumble (and to give way under a parked car); below 1 is faster</summary>
            public virtual float CrumbleShare(int cell) => 1f;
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

            /// <summary>The look the cells' models wear in place of the palette (one of the map's own shaders), or null for the palette</summary>
            public virtual Material CellLook => null;

            /// <summary>What a cell's broken pieces are drawn with; null: the cell's plain colour</summary>
            public virtual Material PieceLook => null;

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
                var palette = PartyArt.Instance ? PartyArt.Instance.Palette : null;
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
                    var m = PartyArt.Instance ? PartyArt.Instance.Palette : null;
                    if (!m) return null;
                    return m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.mainTexture;
                }
            }

            static readonly Dictionary<string, Material> looks = new();

            public static void WearCell(GameObject cell, Material look) => Wear(cell, look);
        }

        static readonly Color Iron = new(0.23f, 0.235f, 0.255f);

        readonly List<Material> sceneryMaterials = new();

        string CellArt => Current.CellArt;
        Quaternion CellTurn(int x, int z) => Current.CellTurn(x, z);
        Color CellColor(int x, int z) => Current.CellColor(x, z);

        void CarveFloor(PartyModeNet net)
        {
            if (!net.IsServer) return;
            for (int i = 0; i < CellCount; i++)
                if (Spot(i) is var (x, z) && Current.Carved(x, z)) net.SetCell(i, PartyModeNet.MakeCell(PartyModeNet.Gone, 0));
        }

        /// <summary>A map's rule takes a cell: it goes after <paramref name="warning"/> seconds (shown on every machine)</summary>
        void CrumbleCell(int index, float warning)
        {
            var net = PartyModeNet.Instance;
            if (net && net.IsServer && index >= 0 && index < CellCount) Crumble(index, net.ServerNow, warning);
        }

        int CellIndex(int x, int z) => x < 0 || z < 0 || x >= ArenaSide || z >= ArenaSide ? -1 : z * ArenaSide + x;

        bool CellSolid(int index)
        {
            var net = PartyModeNet.Instance;
            return net && index >= 0 && index < CellCount && PartyModeNet.StateOf(net.Cell(index)) == PartyModeNet.Solid;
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
