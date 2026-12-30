using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using CarParty.TrackGen;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;
using static CarParty.ParkGen.EditorTools.ParkKit;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.ParkGen.EditorTools
{
    /// <summary>What is laid on the public road past a car park: its median, lines, signs across it, the traffic.</summary>
    public static class ParkRoad
    {
        /// <summary>A road's definition for the race tracks' generator without anything of a race about it; the land is a copy of a track's own.</summary>
        public static TrackDefinition Definition(string path, float half, string landOf, params Vector3[] line)
        {
            var definition = ParkBolu.Asset<TrackDefinition>(path);
            definition.closed = false;
            definition.controlPoints = line.Select(p => new TrackControlPoint { position = p, widthLeft = half, widthRight = half }).ToList();
            definition.bands = new TrackBandSettings { kerbMinTurn = 90f, kerbWidth = 0f, grassWidth = 2f, runoffMin = 0f, runoffMax = 0f, runoffPerSpeedSquared = 0f, asphaltRunoffAboveSpeed = 1000f };
            definition.barriers = new TrackBarrierSettings { enabled = false, concreteAroundStart = 0f, tyreWallMinRunoff = 1000f };
            definition.trackside = new TracksideSettings { enabled = false };
            definition.pit = new TrackPitSettings { enabled = false };
            definition.debris = new TrackDebrisSettings { enabled = false };
            definition.circuit = null;
            // no race here: only so the generator has nothing to say about its gates
            (definition.race.minGateSpacing, definition.race.maxGateSpacing) = (60f, 220f);
            var source = AssetDatabase.LoadAssetAtPath<TrackDefinition>($"Assets/_Game/TrackGen/Tracks/{landOf}.asset");
            definition.terrain = JsonUtility.FromJson<TrackTerrainSettings>(JsonUtility.ToJson(source.terrain));
            definition.terrain.flatZones = new List<TerrainFlatZone>();
            definition.biome = source.biome;
            return definition;
        }

        static Vector3 On(TrackSample s, float side, float up) => s.position + s.right * side + s.up * up;

        /// <summary>A cross-section drawn out along the road, from left to right over its top; a cell to each piece of it.</summary>
        public static void Extrude(Cells cells, TrackSample[] samples, (float side, float up)[] profile, Vector2Int[] cell, int from = 0, int to = -1)
        {
            for (int i = from; i < (to < 0 ? samples.Length - 1 : to); i++)
                for (int k = 0; k < profile.Length - 1; k++)
                {
                    var (p, q) = (profile[k], profile[k + 1]);
                    cells.Face(cell[k % cell.Length], On(samples[i], p.side, p.up), On(samples[i + 1], p.side, p.up), On(samples[i + 1], q.side, q.up), On(samples[i], q.side, q.up));
                }
        }

        /// <summary>A line painted along it; <paramref name="dash"/>: painted and whole length (m).</summary>
        public static void Line(Cells paint, TrackSample[] samples, float side, float wide, Vector2Int cell, Vector2? dash = null)
        {
            for (int i = 0; i < samples.Length - 1; i++)
                if (dash is not { } d || Mathf.Repeat(samples[i].distance, d.y) < d.x)
                    paint.Face(cell, On(samples[i], side - wide * 0.5f, PaintHeight), On(samples[i + 1], side - wide * 0.5f, PaintHeight), On(samples[i + 1], side + wide * 0.5f, PaintHeight), On(samples[i], side + wide * 0.5f, PaintHeight));
        }

        /// <summary>A gantry across the road near <paramref name="x"/>, two green boards with an arrow down to each lane.</summary>
        public static void Gantry(Transform root, TrackSample[] samples, float x, float leg, string assets, string mesh)
        {
            int near = Enumerable.Range(0, samples.Length).OrderBy(i => Mathf.Abs(samples[i].position.x - x)).First();
            var sign = new Shape();
            var at = samples[near].position;
            var turn = Quaternion.LookRotation(samples[near].tangent);
            foreach (int s in new[] { -1, 1 }) sign.Box(at + turn * new Vector3(s * leg, 3.6f, 0f), new Vector3(0.6f, 7.8f, 0.6f), Pale, turn, 0.4f);
            sign.Box(at + turn * new Vector3(0f, 7.2f, 0f), new Vector3(leg * 2f + 0.6f, 0.7f, 0.6f), Pale, turn, 0.4f);
            foreach (int s in new[] { 1, -1 })
            {
                var face = turn * Quaternion.Euler(0f, s > 0 ? 0f : 180f, 0f);
                var board = at + turn * new Vector3(s * 5.6f, 7.4f, -s * 0.4f);
                sign.Box(board, new Vector3(9f, 3f, 0.14f), Green, turn, 0.4f);
                sign.Box(board + turn * new Vector3(0f, 0f, -s * 0.05f), new Vector3(8.7f, 2.7f, 0.08f), new Color32(236, 238, 232, 255), turn, 0.4f);
                sign.Box(board + turn * new Vector3(0f, 0f, -s * 0.075f), new Vector3(8.5f, 2.5f, 0.08f), Green, turn, 0.4f);
                foreach (float off in new[] { -2f, 2f }) Sign(Symbol.Arrow, board + face * new Vector3(off, 0f, -0.13f), face * Vector3.left, Vector3.down, 1.7f, f => sign.Face(Cream, 0.4f, 0f, f));
            }
            Show(root, "Road sign", Keep(sign.Loose(mesh), assets), true, CoatBaker.Coat());
        }

        public static void Traffic(Transform root, IEnumerable<TrackSample> samples, GameObject[] trucks, params ParkTraffic.Lane[] lanes)
        {
            var go = new GameObject("Traffic");
            go.transform.SetParent(root, false);
            go.AddComponent<ParkTraffic>().Set(samples.Where((_, i) => i % 3 == 0).Select(s => s.position).ToArray(), lanes, AssetDatabase.LoadAssetAtPath<CarModelLibrary>("Assets/_Game/Art/CarKit/CarModelLibrary.asset"), trucks);
        }
    }
}
