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
        }

        public Material palette;
        public Material water;
        public List<Building> buildings = new();
        public Building police, hideout, school, mosque, petrol;

        public List<Thing> things = new();

        [Tooltip("Cars left at the kerbs: whole cars as one light mesh, their wheels on y 0.")]
        public Mesh[] parked = Array.Empty<Mesh>();
        public Material parkedMaterial;

        [Tooltip("Trees with the pivot at the foot.")]
        public GameObject[] trees = Array.Empty<GameObject>();
        [Tooltip("Height range the trees are given (m).")]
        public Vector2 treeHeight = new(6f, 9f);
        public float[] treeModelHeights = Array.Empty<float>();
        [Tooltip("Broad-leaved trees for pavements, medians and yards.")]
        public GameObject[] streetTrees = Array.Empty<GameObject>();
        public float[] streetTreeModelHeights = Array.Empty<float>();

        [Tooltip("Rocks along the water.")]
        public GameObject[] rocks = Array.Empty<GameObject>();

        public Thing Find(PropKind kind) => things.Find(t => t.kind == kind);
    }
}
