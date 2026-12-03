using System;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Authored mall parking geometry, deterministic target order and occupancy lamps.</summary>
    public sealed class ParkingHallView : MonoBehaviour
    {
        [Serializable] public struct Bay
        {
            public Vector3 position, into;
            public Renderer[] indicators;
        }
        [Serializable] public struct StartPose { public Vector3 position, forward; }
        public Bay[] Bays = Array.Empty<Bay>();
        public StartPose[] Starts = Array.Empty<StartPose>();
        MaterialPropertyBlock properties;
        byte[] displayed;

        public void ShowState(int index, byte state)
        {
            if (index < 0 || index >= Bays.Length) return;
            if (displayed == null || displayed.Length != Bays.Length)
            { displayed = new byte[Bays.Length]; Array.Fill(displayed, byte.MaxValue); }
            if (displayed[index] == state) return;
            displayed[index] = state;
            Color color = state == 1 ? new Color(.04f, 1f, .18f) : new Color(1f, .035f, .015f);
            properties ??= new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color);
            properties.SetColor("_EmissionColor", color * 2f);
            foreach (var renderer in Bays[index].indicators)
                if (renderer) renderer.SetPropertyBlock(properties);
        }
        void Awake()
        {
            for (int i=0;i<Bays.Length;i++) ShowState(i,0);
            AddCeiling();
            LabelSigns();
        }

        // The entrance sign was baked in one language: it follows the language picked in the settings instead.
        void LabelSigns()
        {
            foreach (var text in GetComponentsInChildren<TextMesh>(true))
            {
                if (text.name != "EntranceLabel") continue;
                var loc = text.GetComponent<Localization.LocTextMesh>();
                if (!loc) loc = text.gameObject.AddComponent<Localization.LocTextMesh>();
                loc.Key = "sign.parking.entrance";
            }
        }

        // The hall's ceiling is a look only (its meshes have no collider but for a few thin triangles a fast car passes
        // through): a car thrown up in a crash left the building for the sky. An invisible slab over the whole floor
        // (x -22.5..67.5, z -69..23, the floor's own extent) just above the lowest things hanging from the ceiling (the
        // light diffusers and service pipes, from 5.25 m): 2 m thick, so even a fast car does not tunnel through it.
        const float CeilingBottom = 5.2f, CeilingThickness = 2f;
        static readonly Vector3 CeilingMin = new(-24f, 0f, -70.5f), CeilingMax = new(69f, 0f, 24.5f);

        void AddCeiling()
        {
            if (transform.Find("CeilingCollision")) return;
            var ceiling = new GameObject("CeilingCollision");
            ceiling.transform.SetParent(transform, false);
            ceiling.transform.localPosition = new Vector3((CeilingMin.x + CeilingMax.x) * 0.5f, CeilingBottom + CeilingThickness * 0.5f,
                (CeilingMin.z + CeilingMax.z) * 0.5f);
            ceiling.AddComponent<BoxCollider>().size = new Vector3(CeilingMax.x - CeilingMin.x, CeilingThickness, CeilingMax.z - CeilingMin.z);
            ceiling.AddComponent<Cameras.CameraPassThrough>();
        }
    }
}
