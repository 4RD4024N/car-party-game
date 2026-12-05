using System.Collections.Generic;
using UnityEngine;

namespace CarParty.CityGen
{
    public enum CityDistrict { Downtown, Residential, Industrial, Park, CarPark, Plaza, Station, Hideout }

    public enum CityBoxKind { Building, Prop, Wall, Skyline, Ground, Portal }

    /// <summary>Yaw 0 faces +Z; positions are local to the city's middle.</summary>
    public struct CityPose
    {
        public Vector3 position;
        public float yaw;

        public CityPose(Vector2 at, Vector2 forward)
        {
            position = new Vector3(at.x, 0f, at.y);
            yaw = Mathf.Atan2(forward.x, forward.y) * Mathf.Rad2Deg;
        }

        public Quaternion Rotation => Quaternion.Euler(0f, yaw, 0f);
    }

    /// <summary>A box with a collider (or not), shown as the art key's model when there is one.</summary>
    public sealed class CityBox
    {
        public string name, art;
        public CityBoxKind kind;
        /// <summary>Local, y at the box's middle.</summary>
        public Vector3 center;
        public Vector3 size;
        public float yaw;
        public Color color;
        public bool collider = true, cylinder, hidden;
        /// <summary>The model's box when it is bigger than the collider (posts, trunks); zero: the box itself.</summary>
        public Vector3 look;
        /// <summary>Shown instead when the art key has no model.</summary>
        public CityBox fallback;
    }

    /// <summary>A flat convex polygon (x, z) at a height, drawn without a collider.</summary>
    public sealed class CitySurface
    {
        public Vector2[] poly;
        public float y;
        public Color color;
    }

    public sealed class CityBlock
    {
        public int i, j;
        /// <summary>Its four crossings, counter-clockwise from above: SW, SE, NE, NW.</summary>
        public readonly int[] nodes = new int[4];
        public readonly Vector2[] corners = new Vector2[4];
        /// <summary>Sides S, E, N, W (corner k to k+1): a street runs there; false where it was merged with its partner.</summary>
        public readonly bool[] street = new bool[4];
        public int partner = -1;
        public CityDistrict district;

        public Vector2 Center => (corners[0] + corners[1] + corners[2] + corners[3]) * 0.25f;
    }

    public sealed class CityEdge
    {
        public int a, b;
        public bool border, removed;
    }

    public sealed class CityLane
    {
        public int from, to;
        public Vector2 start, end, dir;
        public float length;
    }

    public sealed class CityZone
    {
        public Vector2 at;
        public float radius;
        public float yaw;
    }

    /// <summary>A generated city as plain data (<see cref="CityLayoutPlanner"/>): streets, traffic lanes, blocks, every box and surface, and the modes' points.</summary>
    public sealed class CityLayout
    {
        public int seed;
        public string title;
        public float halfX, halfZ, outerX, outerZ;

        public readonly List<Vector2> nodes = new();
        public readonly List<int> degree = new();
        public readonly List<CityEdge> edges = new();
        public readonly List<CityLane> lanes = new();
        public readonly List<List<int>> outLanes = new();
        public readonly List<CityBlock> blocks = new();

        public readonly List<CitySurface> surfaces = new();
        public readonly List<CityBox> boxes = new();
        public readonly List<CityPose> parkedCars = new();

        public Vector2 station;
        public readonly List<CityPose> copSpawns = new();
        public readonly List<CityPose> robberSpawns = new();
        public readonly List<CityPose> hiderSpawns = new();
        public readonly List<CityPose> respawns = new();
        public readonly List<Vector2> loot = new();
        public CityZone hideout;
        public readonly List<CityZone> escapes = new();
        public readonly List<Vector2> nav = new();

        public readonly List<string> warnings = new();
        public double milliseconds;

        public int BuildingCount => boxes.FindAll(b => b.kind == CityBoxKind.Building).Count;
    }
}
