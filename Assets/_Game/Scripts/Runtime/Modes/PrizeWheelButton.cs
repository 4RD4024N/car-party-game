using System;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The part of the prize wheel's button a car meets.</summary>
    public class PrizeWheelButton : MonoBehaviour
    {
        public event Action<Collision> Hit;

        void OnCollisionEnter(Collision collision) => Hit?.Invoke(collision);
    }
}
