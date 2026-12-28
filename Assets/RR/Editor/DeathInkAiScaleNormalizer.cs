#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time, editor-only scene migration. Changes ONLY the root Transform scale
/// of RRReplayGhosts named Death Ink in the specified original levels.
/// Does not modify physics, player car, artwork, wheels, replay data or prefabs.
/// </summary>
public static class DeathInkAiScaleNormalizer
{
    private const float TargetScale = 0.5f;

    // Verified against RenegadeRacing-Cleaned(4).zip.
    private static readonly string[] TargetLevels =
    {
        "03", "05", "06", "08", "10", "11", "14", "15", "16", "17", "18"
    };

    [MenuItem("Renegade Racing/Vehicle Fixes/Set Death Ink AI Scale to 0.4 (All 11 Levels)")]
    public static void SetAllDeathInkAiScales()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Stop Play Mode", "Exit Play Mode before updating the level scenes.", "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        if (!EditorUtility.DisplayDialog(
                "Normalize Death Ink AI scale",
                "Set the local X and Y scale of the Death Ink AI replay car to 0.4 " +
                "in the 11 known levels? Only these AI objects will change. " +
                "The original scene files will be backed up outside Assets.",
                "Apply scale 0.4", "Cancel"))
            return;

        SceneSetup[] openedScenes = EditorSceneManager.GetSceneManagerSetup();
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string backupRoot = Path.Combine(projectRoot, "RR_Cleanup_State", "Backups",
            "DeathInkAiScale_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));

        int updatedCars = 0;
        int updatedLevels = 0;
        int alreadyCorrect = 0;
        int missingCars = 0;

        try
        {
            foreach (string level in TargetLevels)
            {
                string scenePath = "Assets/RR/Scenes/Level" + level + ".unity";
                string diskPath = Path.Combine(projectRoot,
                    scenePath.Replace('/', Path.DirectorySeparatorChar));

                if (!File.Exists(diskPath))
                {
                    Debug.LogWarning("[DeathInkScale] Missing scene: " + scenePath);
                    missingCars++;
                    continue;
                }

                EditorUtility.DisplayProgressBar("Death Ink AI scale migration",
                    "Inspecting Level " + level, (float)updatedLevels / TargetLevels.Length);

                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                int matchedInScene = 0;
                int changesInScene = 0;

                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (RRReplayGhost replay in root.GetComponentsInChildren<RRReplayGhost>(true))
                    {
                        if (!IsDeathInk(replay))
                            continue;

                        matchedInScene++;
                        Transform car = replay.transform;
                        Vector3 current = car.localScale;
                        if (Mathf.Approximately(current.x, TargetScale) &&
                            Mathf.Approximately(current.y, TargetScale))
                        {
                            alreadyCorrect++;
                            continue;
                        }

                        // X and Y only. Keep Z and all positions/rotations intact.
                        Undo.RecordObject(car, "Set Death Ink AI scale to 0.4");
                        car.localScale = new Vector3(TargetScale, TargetScale, current.z);
                        EditorUtility.SetDirty(car);
                        changesInScene++;
                        updatedCars++;
                        Debug.Log("[DeathInkScale] Level " + level + ": " + replay.name +
                                  " scale " + current + " -> " + car.localScale);
                    }
                }

                if (matchedInScene == 0)
                {
                    missingCars++;
                    Debug.LogWarning("[DeathInkScale] No Death Ink RRReplayGhost found in " + scenePath);
                }

                if (changesInScene > 0)
                {
                    // Back up this scene BEFORE saving modifications; do not place backups in Assets.
                    Directory.CreateDirectory(backupRoot);
                    File.Copy(diskPath, Path.Combine(backupRoot, "Level" + level + ".unity"), false);
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene))
                        throw new IOException("Unity could not save " + scenePath);
                    updatedLevels++;
                }
            }
        }
        catch (Exception exception)
        {
            Debug.LogError("[DeathInkScale] Stopped: " + exception);
            EditorUtility.DisplayDialog("Scale migration stopped",
                "An error occurred. See Unity Console. Backups of changed scenes are in:\n" + backupRoot,
                "OK");
            return;
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            EditorSceneManager.RestoreSceneManagerSetup(openedScenes);
        }

        AssetDatabase.Refresh();
        string result = "Updated " + updatedCars + " Death Ink AI car(s) in " + updatedLevels +
                        " scene(s). Already at 0.4: " + alreadyCorrect +
                        ". Levels missing a match: " + missingCars + ".";
        Debug.Log("[DeathInkScale] " + result + " Backups: " + backupRoot);
        EditorUtility.DisplayDialog("Death Ink AI scale complete", result, "OK");
    }

    private static bool IsDeathInk(RRReplayGhost replay)
    {
        string objectName = replay.gameObject.name;
        return objectName.IndexOf("death ink", StringComparison.OrdinalIgnoreCase) >= 0 ||
               objectName.IndexOf("death_ink", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
#endif
