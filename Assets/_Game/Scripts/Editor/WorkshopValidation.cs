using System;
using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace CarParty.EditorTools
{
    [InitializeOnLoad]
    public static class WorkshopValidation
    {
        static WorkshopValidation() => TestRunnerApi.RegisterTestCallback(new Results());

        /// <summary>The workshop looked over in one go: every layout captured and checked, then its PlayMode tests run.</summary>
        [MenuItem("Car Party/Maps/Workshop/Check (Layouts + PlayMode Tests)", priority = 32)]
        public static void Check()
        {
            WorkshopImporter.CaptureLayouts();
            Run();
        }

        public static void Run()
        {
            var api=ScriptableObject.CreateInstance<TestRunnerApi>();
            api.Execute(new ExecutionSettings(new Filter
            {
                testMode=TestMode.PlayMode,
                testNames=new[]{"CarParty.Tests.DynoSceneTests", "CarParty.Tests.DynoWorkshopIntegrationTests", "CarParty.Tests.PartyModeTests.Dyno_ReportedPowerCountsAndThreeMissesEndTheRun"},
            }));
        }

        class Results:ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }
            public void RunFinished(ITestResultAdaptor result)
            {
                Directory.CreateDirectory(WorkshopImporter.ReportFolder);
                TestRunnerApi.SaveResultToFile(result,WorkshopImporter.ReportFolder+"/playmode-results.xml");
                File.WriteAllText(WorkshopImporter.ReportFolder+"/tests-result.txt",$"{DateTime.UtcNow:O}\nPassed: {result.PassCount}; Failed: {result.FailCount}; Skipped: {result.SkipCount}\n{result.ResultState}\n{result.Message}\n");
                Debug.Log($"[CarParty] Dyno tests: {result.ResultState}, {result.PassCount} passed, {result.FailCount} failed.");
            }
        }
    }
}
