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
        Rect box;
        int boxed;
        public Rect Box
        {
            get
            {
                if (boxed != kerb.Count) (box, boxed) = (CityGeometry.Bounds(kerb), kerb.Count);
                return box;
            }
        }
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
        /// <summary>What a car runs into is this high (m), when that is more than what is seen: a low garden edge nobody jumps.</summary>
        public float solid;
    }

    /// <summary>A trodden way over the grass, or a track cars take: earth, its edges ragged.</summary>
    public sealed class CityTrail
    {
        public List<Vector2> line;
        public float half;
    }

    public enum PropKind
    {
        Lamp, Tree, StreetTree, Fountain, Kiosk, BusStop, Bench, Simit, Hydrant, Dumpster, Planter, Playground, Gazebo, Ferry, Skyline, Container, RoofUnit, Lanterns, Parasol,
        // prefabs of the city's own (CityPropKit): their pivot at the foot, their front along +Z
        LampDouble, Signal, Gate, Booth, ParkingSign, PayMachine, WorkSign, Sand,
        // models the game had
        StopSign, Billboard, Jersey, Cone, Excavator, Crane, SiteFrame, Goal, Floodlight,
        // the kit asset holds these by number: new ones go last
        Bollard, GardenGate, MenuBoard, Bin, Bush, Boulder, PoliceSign, Flag, Spoil, Bricks, Pipes,
    }

    /// <summary>What a line of fence is made of (<see cref="CityKit.fences"/>): panels a car tears loose.</summary>
    public enum FenceKind { Chain, ChainHigh, Hoarding }

    /// <summary>A pedestrian crossing at a street's end; its stop line, lights and signs, the lines before it and the gap in the median all go by it.</summary>
    public struct CityCrosswalk
    {
        public int road;
        public bool fromStart;
        /// <summary>From that end of the road to its middle (m).</summary>
        public float s;
        public Vector2 at;
        /// <summary>The way cars come up to it, at the crossing.</summary>
        public Vector2 toward;
        public bool lights;
        /// <summary>The crossing's place in <see cref="CityPlan.junctions"/>, or -1.</summary>
        public int junction;
    }

    public struct CityFence
    {
        public Vector2 from, to;
        public FenceKind kind;
    }

    /// <summary>A way in over the pavement, from the plot's edge to the kerb.</summary>
    public struct CityDriveway
    {
        public Vector2 from, to;
        public float width;
        /// <summary>Its own four corners, where it is a piece of a wide way over a slanting kerb; null: square across.</summary>
        public Vector2[] corners;
        /// <summary>The pavement itself comes down to the street there (<see cref="CityMeshBuilder"/>); else asphalt is laid over it.</summary>
        public bool dropped;
    }

    /// <summary>A place to stand a car: a car park's stall, or a bay at the kerb (<see cref="kerb"/>: the way to it).</summary>
    public struct CityStall
    {
        public Vector2 at, front;
        public Vector2 kerb;
        /// <summary>The side of Hırsız Polis that starts here; its nose is to the way out.</summary>
        public CitySide side;
    }

    public enum CitySide { None, Police, Robbers }

    /// <summary>Ground made level for what stands on it, running into the slope around it.</summary>
    public sealed class CityPad
    {
        readonly List<Vector2> edge;
        readonly float level, grade;
        readonly Rect box;

        public CityPad(List<Vector2> edge, float level, float grade)
        {
            (this.edge, this.level, this.grade) = (edge, level, grade);
            Vector2 min = edge[0], max = edge[0];
            foreach (var p in edge) (min, max) = (Vector2.Min(min, p), Vector2.Max(max, p));
            box = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        public float Height(Vector2 p, float ground)
        {
            if (CityGeometry.Beyond(box, p, grade)) return ground;
            // the pavement round it is level too
            float far = CityGeometry.Inside(edge, p) ? 0f : Mathf.Max(0f, CityGeometry.Distance(p, edge, true) - 3f);
            return far >= grade - 3f ? ground : Mathf.Lerp(level, ground, Mathf.SmoothStep(0f, 1f, far / (grade - 3f)));
        }
    }

    public struct CityParked
    {
        public Vector2 at, front;
        public int look;
        /// <summary>A patrol car, its lights going unless <see cref="quiet"/>.</summary>
        public bool police, quiet;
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

    public enum CityEnd { Police, RoadWorks }

    /// <summary>A closed street's end: something that is in the way there, before a row of concrete blocks from house to house.</summary>
    public struct CityBarrier
    {
        public CityEnd kind;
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
        public readonly List<CityCrosswalk> crosswalks = new();
        /// <summary>Crossings with traffic lights.</summary>
        public readonly List<Vector2> junctions = new();
        public readonly List<CityFence> fences = new();
        public readonly List<CityDriveway> driveways = new();
        /// <summary>Stalls of car parks and bays at kerbs, painted whether a car stands there or not.</summary>
        public readonly List<CityStall> stalls = new();
        /// <summary>Dug-up ground.</summary>
        public readonly List<List<Vector2>> dug = new();
        /// <summary>Where lorries drive through a building site: its wheel ruts.</summary>
        public readonly List<(Vector2 from, Vector2 to)> tracks = new();
        /// <summary>Football pitches, corner by corner; the goals stand on the sides 1-2 and 3-0.</summary>
        public readonly List<Vector2[]> pitches = new();
        /// <summary>From a garden's gate to the front door.</summary>
        public readonly List<CityDriveway> walks = new();
        /// <summary>Planted ground, laid over a plot: front gardens, and the green middle of a block.</summary>
        public readonly List<List<Vector2>> beds = new(), greens = new();
        /// <summary>Paving round a house that stands on a lawn.</summary>
        public readonly List<List<Vector2>> aprons = new();
        public readonly List<CityTrail> trails = new();
        /// <summary>Bare earth under trees and tables.</summary>
        public readonly List<(Vector2 at, float radius)> earths = new();
        public CitySkeleton skeleton;

        /// <summary>No grass grows there: trodden earth.</summary>
        public bool Bare(Vector2 p)
        {
            foreach (var (at, radius) in earths)
                if ((p - at).sqrMagnitude < radius * radius * 0.8f) return true;
            foreach (var trail in trails)
                if (CityGeometry.Distance(p, trail.line) < trail.half) return true;
            return false;
        }

        public bool OnBlock(Vector2 p)
        {
            foreach (var block in blocks)
                if (block.kerb.Count > 2 && !CityGeometry.Beyond(block.Box, p, 0f) && CityGeometry.Inside(block.kerb, p)) return true;
            return false;
        }

        /// <summary>The crosswalk at that end of a road; s is 0 where it has none.</summary>
        public CityCrosswalk Crosswalk(CityRoad road, bool fromStart) => crosswalks.Find(c => c.road == road.id && c.fromStart == fromStart && c.s > 0f);

        public float Height(Vector2 p)
        {
            float y = skeleton.Height(p);
            foreach (var pad in pads) y = pad.Height(p, y);
            return y;
        }

        /// <summary>Level ground under the police station and the hideout.</summary>
        public readonly List<CityPad> pads = new();
        public readonly List<CityBarrier> barriers = new();
        public readonly List<Vector2> crossings = new();
        /// <summary>The land's outline, counter-clockwise, and the part of it that is shore.</summary>
        public readonly List<Vector2> land = new();
        public readonly List<List<Vector2>> shore = new();
        public Vector2 roundabout;
        public float roundaboutRadius, islandRadius;
        public readonly List<string> problems = new();
        public double milliseconds;

        HashSet<int> cobbledRoads;
        /// <summary><see cref="Cobbled"/>, once the blocks have their kinds.</summary>
        public HashSet<int> CobbledRoads => cobbledRoads ??= Cobbled();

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
