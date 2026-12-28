using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cities
{
    /// <summary>Boulevard..Alley and Promenade are driven; Shore and Frame only close the land's outline.</summary>
    public enum RoadKind { Boulevard, Avenue, Street, Lane, Alley, Promenade, Shore, Frame }

    public enum BlockKind { Housing, Market, Centre, Outside, Shore, Park, Square, Police, Hideout, CarPark, School, Bazaar, Villas, Mosque, Petrol, Pitch, Site }

    public static class RoadSizes
    {
        /// <summary>Half the carriageway (m).</summary>
        public static float Half(RoadKind kind) => kind switch
        {
            RoadKind.Boulevard => 8.5f,
            RoadKind.Avenue => 6.5f,
            RoadKind.Street => 4.25f,
            RoadKind.Lane => 3.5f,
            RoadKind.Alley => 2.75f,
            RoadKind.Promenade => 4f,
            _ => 0f,
        };

        /// <summary>The pavement on each side (m); on the shore the quay's paved strip.</summary>
        public static float Walk(RoadKind kind) => kind switch
        {
            RoadKind.Boulevard => 3f,
            RoadKind.Avenue => 2.6f,
            RoadKind.Street => 1.8f,
            RoadKind.Lane => 1.4f,
            RoadKind.Alley => 0.5f,
            // a dirt road: the grass starts at its edge
            RoadKind.Promenade => 0.4f,
            RoadKind.Shore => 5f,
            _ => 0.5f,
        };

        public static bool Drivable(RoadKind kind) => kind < RoadKind.Shore;
        public static bool Artery(RoadKind kind) => kind <= RoadKind.Avenue;
    }

    /// <summary>A kind of city: its drawn arteries and shore (metres, x east, y north). What lies between is divided by the seed (<see cref="CityPlanner"/>).</summary>
    [CreateAssetMenu(menuName = "Car Party/City Generator/City Skeleton", fileName = "CitySkeleton")]
    public class CitySkeleton : ScriptableObject
    {
        [Serializable]
        public struct Node
        {
            public string name;
            public Vector2 at;
            [Tooltip("Beyond the ground that is played: streets there are only scenery.")]
            public bool outside;
        }

        [Serializable]
        public struct Road
        {
            public RoadKind kind;
            [Tooltip("Node names with spaces between; a smooth curve runs through them.")]
            public string through;
        }

        [Serializable]
        public struct District
        {
            public BlockKind kind;
            public Vector2 at;
        }

        [Serializable]
        public struct Special
        {
            public BlockKind kind;
            public Vector2 near;
            public float minArea, maxArea;
            [Tooltip("Streets leave it this much ground (m2 between their middles) where it stands; 0: it takes a block as it comes.")]
            public float reserve;
        }

        /// <summary>A rounded rise in the ground: its top's height and how far it spreads (m). Steepest is 0.6 * height / spread.</summary>
        [Serializable]
        public struct Hill
        {
            public Vector2 at;
            public float height, spread;
        }

        /// <summary>Something set down by hand: a landmark, a ship, the far shore.</summary>
        [Serializable]
        public struct Set
        {
            public PropKind kind;
            public Vector2 at, front;
            [Tooltip("Its foot's height; below -100 it stands on the ground.")]
            public float foot;
        }

        /// <summary>A wooden deck out over the water.</summary>
        [Serializable]
        public struct Pier
        {
            public Vector2 from, to;
            public float width;
        }

        [Serializable]
        public struct Fence
        {
            public Vector2 from, to;
        }

        public List<Node> nodes = new();
        public List<Road> roads = new();
        [Tooltip("An area between arteries takes the district of the nearest of these.")]
        public List<District> districts = new();
        [Tooltip("Blocks with a job, in the order they are picked.")]
        public List<Special> specials = new();
        [Tooltip("Where open ground (the shore) leaves the played area.")]
        public List<Fence> fences = new();
        public List<Hill> hills = new();
        public List<Set> sets = new();
        public List<Pier> piers = new();
        public string roundabout;
        public float roundaboutRadius = 18f, islandRadius = 9f;

        public float Height(Vector2 p)
        {
            float y = 0f;
            foreach (var hill in hills) y += hill.height * Mathf.Exp(-(p - hill.at).sqrMagnitude / (2f * hill.spread * hill.spread));
            return y;
        }
    }
}
