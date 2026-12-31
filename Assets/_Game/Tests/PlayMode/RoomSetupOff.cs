using CarParty.Core;
using NUnit.Framework.Interfaces;
using UnityEngine.TestRunner;

[assembly: TestRunCallback(typeof(CarParty.Tests.RoomSetupOff))]

namespace CarParty.Tests
{
    /// <summary>Test rooms start on the game's defaults and leave the player's own last room alone.</summary>
    public class RoomSetupOff : ITestRunCallback
    {
        public void RunStarted(ITest testsToRun) => RoomSetup.Off = true;
        public void RunFinished(ITestResult testResults) => RoomSetup.Off = false;
        public void TestStarted(ITest test) { }
        public void TestFinished(ITestResult result) { }
    }
}
