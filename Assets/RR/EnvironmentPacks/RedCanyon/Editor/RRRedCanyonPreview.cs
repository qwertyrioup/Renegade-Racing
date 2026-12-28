using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Read-only diagnostics for the Red Canyon courses: opens a built scene, puts a
// flat orthographic camera at chosen track positions and writes PNGs outside
// Assets. It never saves the scene or modifies any asset.
[InitializeOnLoad]
public static class RRRedCanyonPreview
{
    private const string Job = "Diagnostics/red-canyon-preview.job";
    private const string Output = "Diagnostics/RedCanyon/Preview";
    private static double next;

    static RRRedCanyonPreview() => EditorApplication.update += Poll;

    [MenuItem("Renegade Racing/Red Canyon/Capture preview screenshots (19-21)")]
    public static void CaptureAll()
    {
        for (int level = 19; level <= 21; level++) Capture(level);
    }

    private static void Poll()
    {
        if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + 1;
        if (!File.Exists(Job)) return;
        string request = File.ReadAllText(Job).Trim();
        File.Delete(Job);
        try
        {
            if (request == "all") CaptureAll();
            else Capture(int.Parse(request));
            File.WriteAllText("Diagnostics/red-canyon-preview-status.txt", "Completed " + request);
        }
        catch (Exception error)
        {
            File.WriteAllText("Diagnostics/red-canyon-preview-status.txt", error.ToString());
            Debug.LogException(error);
        }
    }

    private static void Capture(int number)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Exit Play Mode before capturing previews.");
        if (SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Save or discard the current scene before capturing previews.");
        string scenePath = Directory.GetFiles("Assets/RR/Scenes/Custom", $"Level{number}_*.unity").Single().Replace('\\', '/');
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        var track = UnityEngine.Object.FindAnyObjectByType<RRCustomTrack>();
        var hud = UnityEngine.Object.FindAnyObjectByType<RRCameraAndHUD>();
        if (!track || !hud) throw new InvalidOperationException("Scene is missing its custom track or HUD.");
        var data = JsonUtility.FromJson<RRCustomTrackData>(File.ReadAllText(AssetDatabase.GetAssetPath(track.design)));
        var camera = hud.GetComponent<Camera>();
        var previousPosition = camera.transform.position;
        float previousSize = camera.orthographicSize;
        var previousTarget = camera.targetTexture;
        Directory.CreateDirectory(Path.Combine(Output, "Level" + number));

        var samples = new List<(string label, float x, float size)>
        {
            ("a-start", 12, 6f),
            ("b-early", 44, 6f),
            ("c-mid1", 92, 7f),
            ("d-mid2", 138, 7f),
            ("e-mid3", 186, 7f),
            ("f-mid4", 232, 7f),
            ("g-mid5", 278, 7f),
            ("h-late", 320, 7f),
            ("i-finish", number == 19 ? 338 : number == 20 ? 388 : 448, 6f),
            ("j-wide", (data.start.x + data.finish.x) * .5f, 16f)
        };
        foreach (var sample in samples)
        {
            float y = RRCustomTrack.Evaluate(data.terrain.knots, sample.x) + 1.2f;
            camera.transform.position = new Vector3(sample.x, y, -10f);
            camera.orthographicSize = sample.size;
            Render(camera, Path.Combine(Output, "Level" + number,
                $"Level{number}_{sample.label}_x{sample.x:000}.jpg"));
        }
        camera.transform.position = previousPosition;
        camera.orthographicSize = previousSize;
        camera.targetTexture = previousTarget;
        Debug.Log($"[RR preview] Level {number}: {samples.Count} captures in {Output}/Level{number}");
    }

    private static void Render(Camera camera, string path)
    {
        const int width = 1600, height = 900;
        var target = new RenderTexture(width, height, 24);
        var active = RenderTexture.active;
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        image.Apply();
        File.WriteAllBytes(path, image.EncodeToJPG(92));
        camera.targetTexture = null;
        RenderTexture.active = active;
        UnityEngine.Object.DestroyImmediate(image);
        target.Release();
        UnityEngine.Object.DestroyImmediate(target);
    }
}
