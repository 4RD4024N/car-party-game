using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Fx;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.EditorTools
{
    /// <summary>Smashable decor (MapSmashables) must be able to fly when a car hits it, so it is kept out of static batching:
    /// the flag comes off as each scene is built or entered in play mode, before Unity batches. The scene files are not changed.</summary>
    sealed class SmashableBatching : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            var found = new List<(Transform item, ImpactSound sound, float mass)>();
            foreach (var root in scene.GetRootGameObjects()) MapSmashables.Collect(root.transform, found);
            foreach (var (item, _, _) in found)
            {
                if (!MapSmashables.TrySize(item, out _, false)) continue;
                foreach (var t in item.GetComponentsInChildren<Transform>(true))
                {
                    var flags = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                    if ((flags & StaticEditorFlags.BatchingStatic) == 0) continue;
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
                }
            }
        }
    }
}
