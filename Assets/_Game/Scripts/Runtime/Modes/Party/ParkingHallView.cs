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
            Color color = state == 1 ? new Color(.04f, 1f, .18f) : state >= 2 ? new Color(1f, .035f, .015f) : new Color(.035f,.045f,.04f);
            properties ??= new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color);
            properties.SetColor("_EmissionColor", state == 0 ? Color.black : color * 2f);
            foreach (var renderer in Bays[index].indicators)
                if (renderer) renderer.SetPropertyBlock(properties);
        }
        void Awake() { for (int i=0;i<Bays.Length;i++) ShowState(i,0); }
    }
}
