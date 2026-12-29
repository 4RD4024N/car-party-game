using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Derby arena list (dirt oval, farm figure-8, colosseum, skate park).</summary>
    public partial class DerbyMode
    {
        const int Arenas = 4;
        const int FarmArena = 1;
        static readonly string[] ArenaNames = { "Toprak Arena", "Çiftlik Çamuru", ColosseumArenaName, "Kaykay Parkı" };
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.derby." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this arena (0 dirt, 1 farm, 2 colosseum, 3 skate park), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        protected override void BuildMap()
        {
            switch (Arena)
            {
                case FarmArena: BuildFarmEight(); break;
                case ColosseumArena: BuildColosseum(); break;
                case DerbySkateIndex: BuildDerbySkate(); break;
                default: BuildBowl(); break;
            }
        }

        GameObject Prop(string name, Vector3 at, Vector3 size, Color colour, float yaw, string art)
        {
            var go = ArenaKit.Box(root, name, at + Vector3.up * size.y * 0.5f, size, colour, Quaternion.Euler(0f, yaw, 0f), collider: false, art: art);
            if (!ArenaKit.HasModel(art)) go.SetActive(false);
            return go;
        }

        void Air(Vector3 sunAngles, Color sun, float strength, Color fog, float density, Color sky, Color ambientSky, Color ambientEquator,
            Color ambientGround, float ambient)
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            at.AddComponent<DriftAtmosphere>().Within(500f).ClearToSky()
                .Configure(sunAngles, sun, strength, fog, density, sky, ambientSky, ambientEquator, ambientGround, ambient);
        }
    }
}
