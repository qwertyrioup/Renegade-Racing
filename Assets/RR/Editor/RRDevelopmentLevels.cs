using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

public class RRDevelopmentLevels : EditorWindow
{
    private const string ResultPathKey = "RR.CampaignTests.ResultPath";

    [MenuItem("Renegade Racing/Development Level Selector")]
    private static void ShowSelector() => GetWindow<RRDevelopmentLevels>("Development Levels");

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Available development scenes", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Stop Play Mode to return to this selector.");
        for (int level = 1; level <= 18; level++)
        {
            string path = $"Assets/RR/Scenes/Level{level:00}.unity";
            bool available = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            using (new EditorGUI.DisabledScope(!available || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (!GUILayout.Button(available ? $"Play Level {level}" : $"Level {level} · pending generation")) continue;
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) continue;
                EditorSceneManager.OpenScene(path);
                EditorApplication.EnterPlaymode();
            }
        }
    }

    [MenuItem("Renegade Racing/Diagnostics/Run campaign Play Mode tests")]
    private static void RunCampaignTests() => RunTests(null);

    [MenuItem("Renegade Racing/Diagnostics/Drive all new campaign courses")]
    private static void DriveCampaign() => RunTests(new[] { "CampaignRaceTests.DriveCampaignFromStartingGrids" }, "Campaign-Routes");

    [MenuItem("Renegade Racing/Diagnostics/Attempt Storm Chasing full race")]
    private static void AttemptFullRace() =>
        RunTests(new[] { "LevelTwoGenerationTests.DriveStormChasingFromGridToFinish" }, "StormChasing-FullRace");

    [MenuItem("Renegade Racing/Diagnostics/Attempt Park Life full race")]
    private static void AttemptParkLife() =>
        RunTests(new[] { "LevelThreeGenerationTests.DriveParkLifeFromGridToFinish" }, "ParkLife-FullRace");

    [MenuItem("Renegade Racing/Diagnostics/Attempt Moonlighting full race")]
    private static void AttemptMoonlighting() =>
        RunTests(new[] { "LevelFourGenerationTests.DriveMoonlightingFromGridToFinish" }, "Moonlighting-FullRace");

    public static void RunTests(string[] tests, string resultName = "Campaign-PlayMode")
    {
        SessionState.SetString(ResultPathKey, $"Diagnostics/{resultName}.xml");
        var api = CreateInstance<TestRunnerApi>();
        api.RegisterCallbacks(new SaveResults());
        api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.PlayMode, testNames = tests }));
    }

    [InitializeOnLoadMethod]
    private static void RestoreResultCallback()
    {
        if (SessionState.GetString(ResultPathKey, "") != "")
            CreateInstance<TestRunnerApi>().RegisterCallbacks(new SaveResults());
    }

    private class SaveResults : ICallbacks
    {
        public void RunStarted(ITestAdaptor tests) { }
        public void TestStarted(ITestAdaptor test) { }
        public void TestFinished(ITestResultAdaptor result)
        {
            if (!result.Test.IsSuite)
                System.IO.File.AppendAllText("Diagnostics/Campaign-Test-Progress.txt", $"{result.Test.FullName} {result.TestStatus} {result.Message}\n");
        }

        public void RunFinished(ITestResultAdaptor result)
        {
            string path = SessionState.GetString(ResultPathKey, "");
            if (path == "") return;
            TestRunnerApi.SaveResultToFile(result, path);
            RRAutomationQueue.TestsFinished(result.PassCount, result.FailCount, path);
            SessionState.EraseString(ResultPathKey);
            Debug.Log($"Campaign tests: {result.PassCount} passed, {result.FailCount} failed. {path}");
        }
    }
}
