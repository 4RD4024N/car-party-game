using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>The roles a skin dresses. A piece asks for a role; the skin says which prefabs play it.</summary>
    public static class CombatRoles
    {
        public const string Cover = "cover";
        public const string ChokeGate = "choke-gate";
        public const string Ramp = "ramp";
        public const string BoostPad = "boost-pad";
        public const string ForkSign = "fork-sign";
        public const string GatePillar = "gate-pillar";
        public const string EdgeRock = "edge-rock";
        public const string Landmark = "landmark";
        public const string Railing = "railing";
        public const string Beam = "beam";
    }

    /// <summary>How the map's pieces look. One neutral skin today; themes later are more skins (assets), no code.</summary>
    public interface ICombatSkin
    {
        /// <summary>Prefabs for a role (empty: the piece's own fallback).</summary>
        IReadOnlyList<GameObject> For(string role);
    }

    [CreateAssetMenu(menuName = "Car Party/Combat Generator/Skin", fileName = "CombatSkin")]
    public class CombatSkin : ScriptableObject, ICombatSkin
    {
        [Serializable]
        public class Role
        {
            public string role;
            public List<GameObject> prefabs = new();
            [Tooltip("Placed at their own size, never stretched, no stones round them (tanks, logs, columns); off: sized like rocks.")]
            public bool asIs;
        }

        public List<Role> roles = new();

        public bool AsIs(string role)
        {
            foreach (var r in roles)
                if (r != null && r.role == role) return r.asIs;
            return false;
        }

        public IReadOnlyList<GameObject> For(string role)
        {
            foreach (var r in roles)
                if (r != null && r.role == role) return r.prefabs;
            return Array.Empty<GameObject>();
        }
    }
}
