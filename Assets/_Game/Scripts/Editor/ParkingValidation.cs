using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace CarParty.EditorTools
{
    [InitializeOnLoad] public static class ParkingValidation
    {
        const string Key="CarParty.ParkingTestsRunning";
        static ParkingValidation()=>TestRunnerApi.RegisterTestCallback(new Results());
        /// <summary>The mall looked over in one go: its preview captured, then its PlayMode test run (output/parking-unity).</summary>
        [MenuItem("Car Party/Maps/Parking/Check (Preview + PlayMode Test)", priority = 32)]
        public static void Check()
        {
            ParkingBaker.CapturePreview();
            Run();
        }

        public static void Run()
        {
            EditorApplication.ExecuteMenuItem("File/Save Project");SessionState.SetBool(Key,true);
            ScriptableObject.CreateInstance<TestRunnerApi>().Execute(new ExecutionSettings(new Filter{testMode=TestMode.PlayMode,testNames=new[]{"CarParty.Tests.ParkingMallIntegrationTests"}}));
        }
        class Results:ICallbacks
        {
            public void RunStarted(ITestAdaptor t){}
            public void TestStarted(ITestAdaptor t){}
            public void TestFinished(ITestResultAdaptor r){}
            public void RunFinished(ITestResultAdaptor r)
            {
                if(!SessionState.GetBool(Key,false))return;
                SessionState.SetBool(Key,false);Directory.CreateDirectory("output/parking-unity");
                TestRunnerApi.SaveResultToFile(r,"output/parking-unity/playmode-results.xml");
                File.WriteAllText("output/parking-unity/tests-result.txt",$"{DateTime.UtcNow:O}\n{r.ResultState}\nPassed {r.PassCount}; Failed {r.FailCount}\n{r.Message}");
                Debug.Log($"[CarParty] Parking PlayMode: {r.ResultState}, {r.PassCount} passed, {r.FailCount} failed.");
            }
        }
    }
}
