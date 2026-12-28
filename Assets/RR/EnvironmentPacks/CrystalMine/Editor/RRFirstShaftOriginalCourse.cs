using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Level 25 reskins a matched original course and replay set. All original assets are read-only.
public static class RRFirstShaftOriginalCourse
{
    private const string ArtRoot = "Assets/RR/EnvironmentPacks/CrystalMine/Art/";
    private const string Destination = "Assets/RR/Scenes/Custom/Level25_TheFirstShaft.unity";

    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Save the active scene and exit Play Mode first.");
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var scene = EditorSceneManager.OpenScene("Assets/RR/Scenes/Level05.unity");
        var player = Object.FindAnyObjectByType<RRVehicleController>();
        var hud = Object.FindAnyObjectByType<RRCameraAndHUD>();
        var camera = hud.GetComponent<Camera>();
        hud.levelIndex = 25;
        hud.levelName = "The First Shaft";
        hud.positionMissionTarget = 3;
        hud.flipMissionTarget = 8;
        hud.missionType = "frontFlips";
        hud.missionLabel = "FRONT FLIPS";
        hud.boxMission = hud.backWheelieMission = false;
        hud.coinTotal = Object.FindObjectsByType<RRCoin>(FindObjectsSortMode.None).Length;

        foreach (var layer in Object.FindObjectsByType<RRParallaxLayer>(FindObjectsSortMode.None))
            Object.DestroyImmediate(layer.gameObject);
        foreach (Transform child in hud.transform.Cast<Transform>().ToArray())
            if (child.GetComponent<Renderer>()) Object.DestroyImmediate(child.gameObject);
        camera.backgroundColor = new Color(.035f, .02f, .065f);
        Layer(camera, "AmethystCavern", .16f, 18, 14, -100, Color.white);
        Layer(camera, "NearCavern", .38f, 42, 14, -45, Color.white);

        foreach (var sprite in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            if (sprite.sprite && sprite.sprite.name.StartsWith("grassLong", StringComparison.OrdinalIgnoreCase))
                Object.DestroyImmediate(sprite.gameObject);

        // Reuse authored alternatives and the original catch-up algorithm on its matching road.
        var rivals = Object.FindObjectsByType<RRReplayGhost>(FindObjectsSortMode.None).OrderBy(r => r.name).ToArray();
        foreach (var rival in rivals)
        {
            if (rival.GetType() != typeof(RRReplayGhost) || !rival.recording || !rival.recording2 || !rival.recording3)
                throw new InvalidDataException("An original course rival is missing its authored alternatives.");
            if (JsonUtility.FromJson<RRReplayData>(rival.recording.text).carType == 10)
                rival.recordingAuthoredScaleY = .5f;
            rival.useCatchup = true;
            rival.normalSpeed = new Vector2(1.02f, 1.12f);
            rival.playerAheadSpeed = new Vector2(1.10f, 1.22f);
            rival.playerBehindSpeed = new Vector2(.94f, 1.04f);
            rival.startDelay = player.startDelay;
        }

        Physics2D.SyncTransforms();
        var waters = Object.FindObjectsByType<RRWaterVolume>(FindObjectsSortMode.None).OrderBy(w => w.GetComponent<Collider2D>().bounds.min.x).ToArray();
        bool bridgePlaced = false;
        foreach (var water in waters)
        {
            var bounds = water.GetComponent<Collider2D>().bounds;
            float left = bounds.min.x, right = bounds.max.x, top = water.surfaceY;
            water.effects = null;
            var hazard = water.gameObject.AddComponent<RRCrystalHazard>();
            hazard.player = player;
            hazard.hud = hud;
            hazard.useOriginalLavaRecovery = true;
            hazard.impact = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RR/Audio/crack.mp3");
            int pieces = Mathf.Max(1, Mathf.CeilToInt(bounds.size.x / 1.25f));
            float spacing = bounds.size.x / pieces;
            float fillBottom = bounds.min.y;
            float rowDepth = .55f;
            int rows = Mathf.CeilToInt((top - fillBottom) / rowDepth);
            for (int row = 0; row < rows; row++)
            {
                for (int i = 0; i < pieces; i++)
                {
                    float width = Mathf.Min(1.6f, spacing * 1.35f);
                    float px = left + spacing * (i + .5f) + (row == 0 ? 0 : Mathf.Sin(i * 2.1f + row * 1.7f) * spacing * .16f);
                    float baseY = top - .25f - row * rowDepth + (row == 0 ? 0 : Mathf.Cos(i * 1.3f + row) * .12f);
                    var crystal = Place("CrystalDepositHD", new Vector2(px, baseY), width, -11);
                    crystal.flipX = (i + row) % 2 == 0;
                    AlignBase(crystal, baseY);
                }
            }
            // A single low suspended crossing sits inside the original first broad pit.
            // Its deck is below the recorded trajectories and leaves the pit's diamond hazard underneath.
            if (!bridgePlaced && left > 15 && bounds.size.x > 6)
            {
                var deck = Place("SuspendedBridge", new Vector2(bounds.center.x, top), bounds.size.x + .08f, 70);
                float inset = deck.bounds.size.y * 309 / deck.sprite.rect.height;
                deck.transform.position += Vector3.up * (top + .6f - (deck.bounds.max.y - inset));
                var edge = deck.gameObject.AddComponent<EdgeCollider2D>();
                edge.points = new[]
                {
                    (Vector2)deck.transform.InverseTransformPoint(new Vector2(left, top + .6f)),
                    (Vector2)deck.transform.InverseTransformPoint(new Vector2(right, top + .6f))
                };
                bridgePlaced = true;
            }
            water.gameObject.name = "Original lava fixture - crystal hazard";
        }
        player.waterVolumes = waters;
        foreach (var item in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray())
            if (item && item.name == "Original lava color gradient") Object.DestroyImmediate(item.gameObject);

        // Use original coin-route observations to find nearby road, avoiding ceiling or loop-top placement.
        int decorations = 0;
        foreach (var coin in Object.FindObjectsByType<RRCoin>(FindObjectsSortMode.None).OrderBy(c => c.transform.position.x))
        {
            if (decorations++ % 4 != 0) continue;
            var road = Physics2D.RaycastAll(coin.transform.position, Vector2.down, 3)
                .FirstOrDefault(h => !h.collider.isTrigger && !h.rigidbody && h.normal.y > .65f);
            if (!road.collider) continue;
            var deposit = Place("CrystalDepositHD", road.point, .85f, 28);
            AlignBase(deposit, road.point.y - .05f);
        }

        foreach (var impact in player.GetComponentsInChildren<RRAsphaltImpact>())
        {
            impact.effects = player.GetComponent<RRVehicleEffects>();
            impact.output = impact.effects.effectsSound;
        }

        RRCrystalMineSafety.Apply();
        if (!EditorSceneManager.SaveScene(scene, Destination)) throw new IOException("Could not save the course.");
        RRSelectedCrystalGround.Apply();
        if (!EditorBuildSettings.scenes.Any(s => s.path == Destination))
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(Destination, true)).ToArray();
        AssetDatabase.SaveAssets();
        File.WriteAllText("Diagnostics/CrystalMine/OriginalCourseBuild.txt",
            $"Source Level05 Stunt Caves. Rivals={rivals.Length}. Pit fixtures={waters.Length}. Suspended bridge={bridgePlaced}. Coins={hud.coinTotal}. Player={player.car.name}. Original finish trigger retained");
    }

    private static void Layer(Camera camera, string name, float factor, float width, float height, int order, Color tint)
    {
        var layer = new GameObject(name + " parallax").AddComponent<RRCustomParallax>();
        layer.cameraToFollow = camera;
        layer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtRoot + name + ".png");
        layer.factor = factor; layer.width = width; layer.height = height;
        layer.order = order; layer.tint = tint;
    }

    private static SpriteRenderer Place(string name, Vector2 position, float width, int order)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtRoot + name + ".png");
        if (!sprite) throw new InvalidDataException("Missing crystal mine art " + name);
        var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = order;
        renderer.transform.position = position;
        renderer.transform.localScale = Vector3.one * (width / sprite.bounds.size.x);
        return renderer;
    }

    private static void AlignBase(SpriteRenderer renderer, float y)
    {
        var texture = renderer.sprite.texture;
        var opaque = texture.GetPixels32();
        int firstRow = texture.height;
        for (int i = 0; i < opaque.Length; i++)
            if (opaque[i].a >= 180) firstRow = Mathf.Min(firstRow, i / texture.width);
        float localBase = (firstRow - renderer.sprite.pivot.y) / renderer.sprite.pixelsPerUnit;
        float baseY = renderer.transform.TransformPoint(new Vector3(0, localBase)).y;
        renderer.transform.position += Vector3.up * (y - baseY);
    }
}
