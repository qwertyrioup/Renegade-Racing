#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Level 5 only: enlarge rendered wheel sprites without modifying car body art,
/// wheel transforms, Rigidbody2D, collider radius, joints, or shared builders.
/// Safe to run more than once (updates existing visuals instead of multiplying).
/// </summary>
public static class RRLevel05WheelArtOnlyFix
{
    private const string Level05 = "Assets/RR/Scenes/Level05.unity";
    private const string VisualName = "RR05 Wheel Visual - ART ONLY";
    // Scene screenshots show the wheel image about 1/4 of the expected diameter.
    // Adjust this number if visual comparison with Level 4 requires refinement.
    private const float VisualMultiplier = 4.0f;

    [MenuItem("Renegade Racing/Level 05/Fix SMALL WHEELS (art only)")]
    private static void Repair()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Stop Play Mode", "Exit Play Mode before fixing the saved Level 5 scene.", "OK");
            return;
        }

        if (!File.Exists(Level05))
        {
            EditorUtility.DisplayDialog("Level 5 not found", "Expected: " + Level05, "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Level 5 wheel ART only",
            "Enlarge the visible front/rear wheel art in Level 5 to 4x its current size? " +
            "No car bodies, positions, collider radii, physics, or Levels 1-4 will be changed. " +
            "An on-disk scene backup is made first.", "Apply", "Cancel")) return;

        // First save user's current work in any other scene if Unity requires it.
        var scene = EditorSceneManager.OpenScene(Level05, OpenSceneMode.Single);
        if (!scene.IsValid()) throw new InvalidOperationException("Could not open " + Level05);

        string backupDirectory = Path.Combine("Diagnostics", "Level05WheelBackups");
        Directory.CreateDirectory(backupDirectory);
        string backup = Path.Combine(backupDirectory,
            "Level05_BEFORE_WHEEL_ART_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity");
        File.Copy(Level05, backup, true);

        int fixedCount = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (SpriteRenderer sprite in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sprite == null || sprite.sprite == null) continue;
                // An importer may disable a parent renderer in favor of a child
                // wheel visual. Do not bring that hidden parent back as a duplicate.
                if (!sprite.enabled && sprite.transform.Find(VisualName) == null) continue;
                if (sprite.gameObject.name == VisualName) continue;
                if (!IsWheelVisual(sprite.transform)) continue;

                Transform wheelVisual = sprite.transform.Find(VisualName);
                SpriteRenderer target;
                if (wheelVisual == null)
                {
                    GameObject go = new GameObject(VisualName);
                    wheelVisual = go.transform;
                    wheelVisual.SetParent(sprite.transform, false);
                    target = go.AddComponent<SpriteRenderer>();
                }
                else
                {
                    target = wheelVisual.GetComponent<SpriteRenderer>();
                    if (target == null) target = wheelVisual.gameObject.AddComponent<SpriteRenderer>();
                }

                // Exact same visual centre/rotation; only size changes.
                wheelVisual.localPosition = Vector3.zero;
                wheelVisual.localRotation = Quaternion.identity;
                wheelVisual.localScale = Vector3.one * VisualMultiplier;
                target.sprite = sprite.sprite;
                target.color = sprite.color;
                target.sharedMaterial = sprite.sharedMaterial;
                target.sortingLayerID = sprite.sortingLayerID;
                target.sortingOrder = sprite.sortingOrder;
                target.flipX = sprite.flipX;
                target.flipY = sprite.flipY;
                target.maskInteraction = sprite.maskInteraction;
                target.drawMode = SpriteDrawMode.Simple;
                target.enabled = true;
                sprite.enabled = false; // prevent a small duplicate wheel image
                fixedCount++;
            }
        }

        if (fixedCount == 0)
        {
            Debug.LogWarning("[RR LEVEL05 WHEELS] No suitable wheel art was found. Scene unchanged. Backup: " + backup);
            EditorUtility.DisplayDialog("No wheel art found", "No wheel SpriteRenderer matched; nothing was resized. Backup: " + backup, "OK");
            return;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[RR LEVEL05 WHEELS] Updated " + fixedCount +
                  " wheel sprites (VISUAL ONLY). Body sprites and all wheel physics unchanged. " +
                  "Backup: " + backup);
        EditorUtility.DisplayDialog("Level 5 wheel visuals fixed",
            "Updated " + fixedCount + " wheel sprites at 4x VISUAL size, without touching physics.\n" +
            "Backup: " + backup + "\n\nOpen Level05, then Play and inspect.", "OK");
    }

    private static bool IsWheelVisual(Transform t)
    {
        // A wheel renderer may be on the physics wheel root, or on the child
        // 'Original wheel art'/'Wheel art - ...' created by the importer.
        for (Transform current = t; current != null; current = current.parent)
        {
            string name = current.gameObject.name.ToLowerInvariant();
            if (name == VisualName.ToLowerInvariant()) return false;
            if (name == "rear wheel" || name == "front wheel" ||
                name.StartsWith("rear wheel (") || name.StartsWith("front wheel (") ||
                name.StartsWith("wheel art") || name == "original wheel art") return true;
            // Avoid matching unrelated assets elsewhere in the level.
            if (name.StartsWith("vehicle -") || name.StartsWith("rival ") ||
                name == "level05") return false;
        }
        return false;
    }
}
#endif
