#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Repairs only the *art* dimensions in Level05.unity.
/// JPEXS exported many car body PNGs at 8x their Flash dimensions,
/// whereas the wheels were already normalized to Flash radius by the builder.
/// The result was a 4x body with correctly sized, tiny-looking wheels.
/// This tool deliberately NEVER scales a Rigidbody2D, collider, wheel or car root.
/// </summary>
public static class RRLevel05VisualScaleRepair
{
    private const string LevelScene = "Assets/RR/Scenes/Level05.unity";
    private const float FlashPixelsPerUnityUnit = 100f;
    private const string PlayerVisualName = "Level05 - Correct Size Body Art";

    [MenuItem("Renegade Racing/Level 05/Fix Car Visual Sizes (Scene Only)")]
    public static void Repair()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Level 05 art repair", "Stop Play mode first, then run the command again.", "OK");
            return;
        }
        if (!File.Exists(LevelScene))
        {
            EditorUtility.DisplayDialog("Level 05 scene missing", "Expected: " + LevelScene + "\nBuild Level 5 first.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // First preserve the EXACT saved scene, outside Assets to avoid importing it.
        string backups = Path.Combine("Diagnostics", "SceneBackups");
        Directory.CreateDirectory(backups);
        string backupFile = Path.Combine(backups,
            "Level05_BeforeVisualScaleRepair_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity");
        File.Copy(LevelScene, backupFile, false);

        Scene scene = EditorSceneManager.OpenScene(LevelScene, OpenSceneMode.Single);
        int rivals = 0, skipped = 0;
        foreach (RRReplayGhost ghost in UnityEngine.Object.FindObjectsByType<RRReplayGhost>(
            FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            SpriteRenderer body = FindBodyRenderer(ghost.transform);
            if (body == null || body.sprite == null || ghost.bodyWidthPixels <= 0)
            {
                skipped++;
                continue;
            }

            // Scale only the non-physics sprite child, leaving the wheels and their
            // positions alone. Idempotent: target dimensions don't compound.
            float desiredWidth = ghost.bodyWidthPixels / FlashPixelsPerUnityUnit;
            float visualWidth = body.sprite.bounds.size.x;
            if (visualWidth <= 0.0001f) { skipped++; continue; }
            float ratio = desiredWidth / visualWidth;
            Undo.RecordObject(body.transform, "Correct Level 05 rival body art size");
            Vector3 previous = body.transform.localScale;
            body.transform.localScale = new Vector3(
                Mathf.Sign(previous.x == 0 ? 1f : previous.x) * ratio,
                Mathf.Sign(previous.y == 0 ? 1f : previous.y) * ratio,
                previous.z == 0 ? 1f : previous.z);
            EditorUtility.SetDirty(body.transform);
            rivals++;
            Debug.Log($"[RR LEVEL05 ART] {ghost.name}: body {visualWidth:F3} m sprite width -> {desiredWidth:F3} m; " +
                      $"wheel radii remain {ghost.rearRadius / FlashPixelsPerUnityUnit:F3} / " +
                      $"{ghost.frontRadius / FlashPixelsPerUnityUnit:F3} m.");
        }

        int players = 0;
        foreach (RRVehicleController car in UnityEngine.Object.FindObjectsByType<RRVehicleController>(
            FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (car.body == null || car.car == null || car.car.width <= 0) continue;
            SpriteRenderer original = car.body.GetComponent<SpriteRenderer>();
            if (original == null || original.sprite == null) continue;

            // Player body has Rigidbody2D + PolygonCollider2D, so NEVER scale
            // its Transform: make a child sprite and hide only the oversized sprite.
            Transform existing = car.body.transform.Find(PlayerVisualName);
            GameObject display;
            if (existing == null)
            {
                display = new GameObject(PlayerVisualName);
                Undo.RegisterCreatedObjectUndo(display, "Create Level 05 correctly sized body artwork");
                display.transform.SetParent(car.body.transform, false);
            }
            else display = existing.gameObject;

            var output = display.GetComponent<SpriteRenderer>();
            if (output == null) output = Undo.AddComponent<SpriteRenderer>(display);
            Undo.RecordObject(output, "Configure Level 05 player artwork");
            output.sprite = original.sprite;
            output.color = original.color;
            output.sharedMaterial = original.sharedMaterial;
            output.sortingLayerID = original.sortingLayerID;
            output.sortingOrder = original.sortingOrder;
            output.flipX = original.flipX;
            output.flipY = original.flipY;
            output.enabled = true;

            float desiredWidth = car.car.width / FlashPixelsPerUnityUnit;
            float ratio = desiredWidth / Mathf.Max(0.0001f, output.sprite.bounds.size.x);
            Undo.RecordObject(display.transform, "Scale Level 05 player artwork only");
            display.transform.localPosition = Vector3.zero;
            display.transform.localRotation = Quaternion.identity;
            display.transform.localScale = new Vector3(ratio, ratio, 1);
            Undo.RecordObject(original, "Hide oversized Level 05 player artwork");
            original.enabled = false;
            EditorUtility.SetDirty(original);
            EditorUtility.SetDirty(output);
            players++;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[RR LEVEL05 ART] COMPLETE. Resized {rivals} rival bodies and {players} player body visuals. " +
                  $"Skipped {skipped} rivals with missing art. NO wheels/colliders/joints/physics/shared scripts modified. " +
                  "Backup: " + backupFile);
        EditorUtility.DisplayDialog("Level 05 visual sizing repaired",
            $"Adjusted {rivals} rival body visuals and {players} player visual.\n" +
            "Wheel size, anchors, colliders, physics and Levels 1-4 were not changed.\n\n" +
            "Scene backup: " + backupFile + "\n\nPress Play to check Level 5.", "OK");
    }

    private static SpriteRenderer FindBodyRenderer(Transform root)
    {
        foreach (Transform child in root)
        {
            if (!child.name.StartsWith("Body - ", StringComparison.Ordinal)) continue;
            SpriteRenderer renderer = child.GetComponent<SpriteRenderer>();
            if (renderer != null) return renderer;
        }
        return null;
    }
}
#endif
