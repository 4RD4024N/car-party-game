using System.Linq;
using System.Text;
using CarParty.CombatGen.EditorTools;
using CarParty.TrackGen;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.FrontGen.EditorTools
{
    /// <summary>How long the mine maps take to build, and that a plan worked out ahead gives the same map. -executeMethod CarParty.FrontGen.EditorTools.FrontLoadBench.Batch</summary>
    public static class FrontLoadBench
    {
        public static void Batch()
        {
            foreach (string name in new[] { "Desert", "Mountain" })
            {
                EditorSceneManager.OpenScene($"Assets/_Game/Scenes/Maps/Map_Mine_Gen_{name}.unity");
                var front = Object.FindObjectsByType<FrontGenerator>().First();
                foreach (bool ahead in new[] { false, false, true })
                {
                    if (ahead) MapAhead.Start(front.Definition, () => FrontGenerator.Work(front.Definition)).Wait();
                    BuildClock.Clear();
                    front.Generate();
                    var log = new StringBuilder($"[FrontLoadBench] {name}{(ahead ? ", worked out ahead" : "")}: {front.Milliseconds:0} ms");
                    foreach (var (step, ms) in BuildClock.Steps.OrderByDescending(s => s.ms).Take(8)) log.Append($" | {ms:0} {step}");
                    Debug.Log(log + " | " + MapLoadBench.Print(front.Root));
                }
            }
        }
    }
}
