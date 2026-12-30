using System;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Mall parking geometry, target order and occupancy lamps</summary>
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
        [Tooltip("Every bay's lamp in one mesh; empty: each bay has lamps of its own (indicators).")]
        public ParkBayLamps Lamps;
        static readonly Color Idle = new(.1f, .13f, .2f);
        MaterialPropertyBlock properties;
        byte[] displayed;

        public void ShowState(int index, byte state)
        {
            if (index < 0 || index >= Bays.Length) return;
            if (displayed == null || displayed.Length != Bays.Length)
            { displayed = new byte[Bays.Length]; Array.Fill(displayed, byte.MaxValue); }
            if (displayed[index] == state) return;
            displayed[index] = state;
            // green: park here; red: just taken; unlit slate otherwise, so a lot full of lamps stays calm (docs/ART_DIRECTION.md)
            Color color = state == 1 ? new Color(.04f, 1f, .18f) : state == 0 ? Idle : new Color(1f, .035f, .015f);
            if (Lamps)
            {
                Lamps.Show(index, color, state != 0);
                return;
            }
            properties ??= new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color);
            properties.SetColor("_EmissionColor", state == 0 ? Color.black : color * 2f);
            foreach (var renderer in Bays[index].indicators)
                if (renderer) renderer.SetPropertyBlock(properties);
        }
        void Awake()
        {
            for (int i=0;i<Bays.Length;i++) ShowState(i,0);
            AddCeiling();
            LabelSigns();
        }

        // entrance sign was baked in one language; follow the settings language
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

        // ceiling meshes have no collider (bar a few thin triangles), so thrown cars left the building:
        // invisible slab over the floor (x -22.5..67.5, z -69..23) below the lowest ceiling fixtures (5.25 m), 2 m thick vs tunnelling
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
