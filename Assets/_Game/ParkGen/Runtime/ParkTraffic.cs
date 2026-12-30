using System;
using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Modes;
using UnityEngine;

namespace CarParty.ParkGen
{
    /// <summary>Cars and trucks passing on a road beside a car park, for the look only: no colliders, each machine runs its own.</summary>
    public sealed class ParkTraffic : MonoBehaviour
    {
        /// <summary>One lane: how far right of the middle line, m/s (negative: against the line's direction) and how many are on it.</summary>
        [Serializable]
        public struct Lane
        {
            public float offset, speed;
            public int cars, trucks;
        }

        sealed class Ride
        {
            public Transform body;
            public Renderer[] looks;
            public float from, speed, offset;
            public bool shown = true;
        }

        [Tooltip("The road's middle line, local.")]
        [SerializeField] Vector3[] line = Array.Empty<Vector3>();
        [SerializeField] Lane[] lanes = Array.Empty<Lane>();
        [SerializeField] CarModelLibrary library;
        [SerializeField] GameObject[] trucks = Array.Empty<GameObject>();
        [Tooltip("Cars are not drawn past about this (m), nor this close to the road's ends.")]
        [SerializeField] float drawnTo = 260f, hidden = 25f;

        readonly List<Ride> rides = new();
        readonly List<Material> paints = new();
        float[] along = Array.Empty<float>();

        public void Set(Vector3[] line, Lane[] lanes, CarModelLibrary library, GameObject[] trucks) =>
            (this.line, this.lanes, this.library, this.trucks) = (line, lanes, library, trucks);

        void Start() => Fill();

        public void Fill()
        {
            if (line.Length < 2) return;
            along = new float[line.Length];
            for (int i = 1; i < line.Length; i++) along[i] = along[i - 1] + Vector3.Distance(line[i - 1], line[i]);
            var random = new System.Random(7);
            foreach (var lane in lanes)
            {
                int count = lane.cars + lane.trucks;
                for (int i = 0; i < count; i++)
                {
                    // the trucks spread among the cars
                    bool truck = lane.trucks > 0 && trucks.Length > 0 && (i + 1) * lane.trucks / count > i * lane.trucks / count;
                    var body = new GameObject(truck ? "Passing truck" : "Passing car").transform;
                    body.SetParent(transform, false);
                    if (truck) Instantiate(trucks[random.Next(trucks.Length)], body, false);
                    else if (library)
                    {
                        TrafficCar.Dress(body, library, library.Selectable(random.Next(library.Count)), TrafficSim.Palette[random.Next(TrafficSim.Palette.Length)], out _,
                            out var paint, drawnTo: drawnTo);
                        if (paint) paints.Add(paint);
                    }
                    float gap = along[^1] / count;
                    rides.Add(new Ride
                    {
                        body = body, looks = body.GetComponentsInChildren<Renderer>(true), speed = lane.speed, offset = lane.offset,
                        from = gap * (i + 0.6f * (float)random.NextDouble()),
                    });
                }
            }
            Place(0f);
        }

        void Update() => Place(Time.time);

        void Place(float time)
        {
            foreach (var ride in rides)
            {
                float length = along[^1], at = Mathf.Repeat(ride.from + ride.speed * time, length);
                bool shown = at > hidden && at < length - hidden;
                if (shown != ride.shown)
                {
                    ride.shown = shown;
                    foreach (var look in ride.looks) if (look) look.enabled = shown;
                }
                if (!shown) continue;
                int i = Array.BinarySearch(along, at);
                if (i < 0) i = ~i;
                i = Mathf.Clamp(i, 1, line.Length - 1);
                var ahead = (line[i] - line[i - 1]).normalized;
                var right = Vector3.Cross(Vector3.up, ahead).normalized;
                var p = Vector3.Lerp(line[i - 1], line[i], Mathf.InverseLerp(along[i - 1], along[i], at)) + right * ride.offset;
                ride.body.SetLocalPositionAndRotation(p, Quaternion.LookRotation(ride.speed < 0f ? -ahead : ahead));
            }
        }

        void OnDestroy()
        {
            foreach (var paint in paints) if (paint) Destroy(paint);
        }
    }
}
