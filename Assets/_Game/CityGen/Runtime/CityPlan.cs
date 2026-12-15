using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cities
{
    /// <summary>A street's middle line between two crossings.</summary>
    public sealed class CityRoad
    {
        public int id;
        public RoadKind kind;
        public List<Vector2> line;
        /// <summary>Only scenery: nobody drives here.</summary>
        public bool outside;
        /// <summary>The roads its ends stand on (streets that divide an area); -1 for arteries.</summary>
        public int onStart = -1, onEnd = -1;
        public float Half => RoadSizes.Half(kind);
        public Rect bounds;
        public float Length => CityGeometry.Length(line);
    }

    public sealed class CityBlock
    {
        public BlockKind kind;
        public bool outside;
        /// <summary>The street middles round it, counter-clockwise; <c>sides[i]</c> is the road from corner i to i+1.</summary>
        public List<Vector2> middles;
        public List<int> sides;
        /// <summary>The kerb line and, inside the pavement, the plot. Empty when the streets leave no room.</summary>
        public List<Vector2> kerb = new(), plot = new();
    }

    public struct CityBuilding
    {
        public CityKit.Building model;
        public Vector2 at;
        /// <summary>The way its front looks, at the street.</summary>
        public Vector2 front;
        public Vector3 size;
        public bool outside;
        /// <summary>The ground floor's height, and how far its foundation goes down from there.</summary>
        public float floor, foundation;
        public int look;
    }

    public struct CityWall
    {
        public Vector2 from, to;
        public float height, thickness;
        public int look;
    }

    public enum PropKind
    {
        Lamp, Tree, StreetTree, Fountain, Kiosk, BusStop, Bench, Simit, Hydrant, Dumpster, Planter, Playground, Gazebo, Ferry, Skyline, Container, RoofUnit, Lanterns, Parasol,
    }

    public struct CityParked
    {
        public Vector2 at, front;
        public int look;
    }

    public struct CityProp
    {
        public PropKind kind;
        public Vector2 at, front;
        public float height;
        public int variant;
        /// <summary>Its foot over the ground's height there (m); <see cref="CityPlan.Height"/> is not asked when <see cref="afloat"/>.</summary>
        public float lift;
        public bool afloat;
    }

    /// <summary>A closed street's end: a barrier across it.</summary>
    public struct CityBarrier
    {
        public Vector2 at, along;
        /// <summary>Towards the played side.</summary>
        public Vector2 inward;
        public float width;
    }

    /// <summary>A city as plain data (<see cref="CityPlanner"/>), metres from its middle.</summary>
    public sealed class CityPlan
    {
        public readonly List<CityRoad> roads = new();
        public readonly List<CityBlock> blocks = new();
        public readonly List<CityBuilding> buildings = new();
        public readonly List<CityWall> walls = new();
        public readonly List<CityProp> props = new();
        public readonly List<CityParked> parked = new();
        /// <summary>Planted strips down the middle of boulevards.</summary>
        public readonly List<List<Vector2>> medians = new();
        /// <summary>Planted islands where a crossing would be one wide sheet of asphalt.</summary>
        public readonly List<(Vector2 at, float radius)> islands = new();
        public CitySkeleton skeleton;

        public float Height(Vector2 p) => skeleton.Height(p);
        public readonly List<CityBarrier> barriers = new();
        public readonly List<Vector2> crossings = new();
        /// <summary>The land's outline, counter-clockwise, and the part of it that is shore.</summary>
        public readonly List<Vector2> land = new();
        public readonly List<List<Vector2>> shore = new();
        public Vector2 roundabout;
        public float roundaboutRadius, islandRadius;
        public readonly List<string> problems = new();
        public double milliseconds;

        /// <summary>The market's own streets, laid in stone.</summary>
        public HashSet<int> Cobbled()
        {
            var cobbled = new HashSet<int>();
            foreach (var block in blocks)
                if (block.kind == BlockKind.Market)
                    foreach (int id in block.sides)
                        if (roads[id].kind is RoadKind.Street or RoadKind.Lane && !roads[id].outside) cobbled.Add(id);
            return cobbled;
        }

        public int Hash()
        {
            unchecked
            {
                int h = 17;
                void Add(Vector2 p) => h = (h * 31 + Mathf.RoundToInt(p.x * 100f)) * 31 + Mathf.RoundToInt(p.y * 100f);
                foreach (var r in roads) { h = h * 31 + (int)r.kind; foreach (var p in r.line) Add(p); }
                foreach (var b in blocks) { h = h * 31 + (int)b.kind; foreach (var p in b.kerb) Add(p); }
                foreach (var b in buildings) Add(b.at);
                return h;
            }
        }
    }
}
