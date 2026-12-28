using System;
using System.IO;
using UnityEditor;
using UnityEngine;

// Small, local project API for reproducible scene generation and Unity Test Runner jobs.
// It deliberately accepts no scripts, shell commands, arbitrary paths or external URLs.
[InitializeOnLoad]
public static class RRAutomationQueue
{
    [Serializable] private class Job
    {
        public string id, command, resultName;
        public string[] testNames;
    }

    private static double nextCheck;
    static RRAutomationQueue() => EditorApplication.update += Poll;

    private static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextCheck || EditorApplication.isCompiling ||
            EditorApplication.isPlayingOrWillChangePlaymode) return;
        nextCheck = EditorApplication.timeSinceStartup + .5;
        const string path = "Diagnostics/editor-automation-job.json";
        if (!File.Exists(path)) return;
        Job job;
        try { job = JsonUtility.FromJson<Job>(File.ReadAllText(path)); }
        catch (Exception) { return; } // Ignore a writer's incomplete JSON until the next update.
        if (job == null || !Guid.TryParse(job.id, out var identifier)) return;
        if (SessionState.GetString("RR.Automation.Refreshed", "") != job.id)
        {
            SessionState.SetString("RR.Automation.Refreshed", job.id);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            return; // Dispatch on a later editor update, after any resulting compilation/domain reload.
        }
        Directory.CreateDirectory("Diagnostics/EditorJobs");
        string archive = "Diagnostics/EditorJobs/" + identifier.ToString("D") + ".json";
        if (!File.Exists(archive)) File.Move(path, archive);
        if (SessionState.GetString("RR.Automation.Last", "") == job.id) return;
        SessionState.SetString("RR.Automation.Last", job.id);
        SessionState.SetString("RR.Automation.Active", job.id);
        try
        {
            switch (job.command)
            {
                case "rebuild":
                    RRCampaignMaintenance.Rebuild();
                    Status(job.id, "completed", "Rebuilt Levels 2-18");
                    break;
                case "tests":
                    if (string.IsNullOrEmpty(job.resultName) || job.resultName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                        throw new ArgumentException("A plain result filename is required.");
                    Status(job.id, "running", job.resultName);
                    RRDevelopmentLevels.RunTests(job.testNames, job.resultName);
                    break;
                case "sceneryMetrics":
                    RRCampaignArt.WriteSceneryMetrics();
                    Status(job.id, "completed", "Diagnostics/scenery-sprite-metrics.csv");
                    break;
                case "scenerySceneMetrics":
                    RRCampaignArt.WriteSceneSceneryMetrics();
                    Status(job.id, "completed", "Diagnostics/scenery-scene-metrics.csv");
                    break;
                case "repairScenery":
                    RRCampaignMaintenance.RepairLevelOneScenery();
                    RRCampaignArt.WriteSceneSceneryMetrics();
                    Status(job.id, "completed", "Repaired Level 1 tree/pole/cable frame sizes; audited all 18 scenes");
                    break;
                case "repairAllVisuals":
                    RRCampaignMaintenance.RepairAllWorldVisuals();
                    Status(job.id, "completed", "Repaired static artwork and original terrain/vector fills in all 18 levels");
                    break;
                default: throw new ArgumentException("Unknown project automation command.");
            }
        }
        catch (Exception error) { Status(job.id, "failed", error.ToString()); Debug.LogException(error); }
    }

    internal static void TestsFinished(int passed, int failed, string path)
    {
        string id = SessionState.GetString("RR.Automation.Active", "");
        if (id != "") Status(id, failed == 0 ? "completed" : "failed", $"{passed} passed, {failed} failed. {path}");
    }

    private static void Status(string id, string state, string detail)
        => File.WriteAllText("Diagnostics/editor-automation-status.json", JsonUtility.ToJson(new Result { id = id, state = state, detail = detail }, true));

    [Serializable] private class Result { public string id, state, detail; }
}
