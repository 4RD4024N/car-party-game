using System.Reflection;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Forgets CopsAndRobbersMode's per-map cached marker data when this map comes and goes</summary>
    public class CopsCappMapReset : MonoBehaviour
    {
        void Awake() => Forget();

        void OnDestroy() => Forget();

        static void Forget()
        {
            var mode = FindAnyObjectByType<CopsAndRobbersMode>(FindObjectsInactive.Include);
            if (!mode) return;
            Clear(mode, "navigation");
            Clear(mode, "water");
            Clear(mode, "hideout");
            Clear(mode, "hideoutKnown");
        }

        static void Clear(CopsAndRobbersMode mode, string name)
        {
            var field = typeof(CopsAndRobbersMode).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field != null) field.SetValue(mode, field.FieldType.IsValueType ? System.Activator.CreateInstance(field.FieldType) : null);
        }
    }
}
