using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cities
{
    /// <summary>What a city is dressed in, by role; the planner only knows sizes, so models can be swapped here without code.</summary>
    [CreateAssetMenu(menuName = "Car Party/City Generator/City Kit", fileName = "CityKit")]
    public class CityKit : ScriptableObject
    {
        [Serializable]
        public class Building
        {
            public GameObject model;
            [Tooltip("The model's own box: width along the street, height, depth (its pivot in the middle).")]
            public Vector3 size = new(10f, 12f, 11f);
            [Tooltip("The blocks whose rows it stands in.")]
            public BlockKind[] rows = Array.Empty<BlockKind>();
            [Tooltip("How often it is tried first against the others.")]
            public float weight = 1f;
            [Tooltip("The model's mesh in other colours; one is picked for each house. Empty: as modelled.")]
            public Mesh[] looks = Array.Empty<Mesh>();
            [Tooltip("Air units stand on its roof.")]
            public bool flatRoof;
        }

        [Serializable]
        public class Thing
        {
            public PropKind kind;
            public GameObject model;
            [Tooltip("The model's box (its pivot in the middle).")]
            public Vector3 size = Vector3.one;
            [Tooltip("The box a car runs into; zero: nothing to run into.")]
            public Vector3 solid = Vector3.one;
            [Tooltip("Closing speed (m/s) that knocks it loose; 0: it never moves.")]
            public float breakSpeed;
            [Tooltip("kg once loose.")]
            public float mass = 60f;
            [Tooltip("Its knock (CarParty.Audio.ImpactSound).")]
            public int sound;
            [Tooltip("What it shatters into, in the model's own space (the model's mesh cut into its loose parts); empty: it comes loose whole.")]
            public Mesh[] pieces = Array.Empty<Mesh>();
        }

        public Material palette;
        public Material water;
        [Tooltip("The houses' glass, drawn with CarParty/Building Facade: rooms behind the panes, lit at random.")]
        public Material glass;
        public List<Building> buildings = new();
        public Building police, hideout, school, mosque, petrol;

        public List<Thing> things = new();

        [Tooltip("The game's car models (CarModelLibrary): the parked cars are dressed in them as Park It dresses its own (TrafficCar.Dress, Mesh LOD copies). None: no parked cars.")]
        public ScriptableObject carLibrary;

        [Tooltip("Trees with the pivot at the foot.")]
        public GameObject[] trees = Array.Empty<GameObject>();
        [Tooltip("Height range the trees are given (m).")]
        public Vector2 treeHeight = new(6f, 9f);
        public float[] treeModelHeights = Array.Empty<float>();
        [Tooltip("Broad-leaved trees for pavements, medians and yards.")]
        public GameObject[] streetTrees = Array.Empty<GameObject>();
        public float[] streetTreeModelHeights = Array.Empty<float>();

        [Tooltip("Bushes at the foot of park trees (pivot at the foot, about a metre high).")]
        public GameObject[] bushes = Array.Empty<GameObject>();
        [Tooltip("Clipped hedge lengths (pivot at the foot's middle, along +Z; 1 m high, 0.8 m thick), longest first.")]
        public Mesh[] hedges = Array.Empty<Mesh>();
        public float[] hedgeLengths = Array.Empty<float>();
        [Tooltip("The flora's sub-mesh materials: wood (palette), light leaves, deep leaves, blossom.")]
        public Material[] floraMaterials = Array.Empty<Material>();
        [Tooltip("A grass clump scattered over the grass (pivot at its root); its materials: light and deep blades.")]
        public Mesh grassClump;
        public Material[] grassMaterials = Array.Empty<Material>();
        [Tooltip("Grass clumps a square metre of grass gets.")]
        public float grassDensity = 0.12f;

        [Tooltip("Rocks along the water.")]
        public GameObject[] rocks = Array.Empty<GameObject>();

        public Thing Find(PropKind kind) => things.Find(t => t.kind == kind);
    }
}
