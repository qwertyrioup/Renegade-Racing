using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RRCampaignMaintenance
{
    [MenuItem("Renegade Racing/Campaign/Repair visual layout in ALL 18 levels")]
    public static void RepairAllWorldVisuals()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        var report = new StringBuilder("# All-level visual repair\n\n| Level | Static sprites corrected | Terrain/vector fills corrected |\n|---|---|---|\n");
        for (int level = 1; level <= 18; level++)
        {
            var scene = EditorSceneManager.OpenScene($"Assets/RR/Scenes/Level{level:00}.unity");
            var xml = RRFlashLevelSource.Open(level);
            float origin = (float)xml.Element("objects").Element("playerCar").Attribute("y");
            var renderers = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).ToList();
            int spriteCount = 0;
            foreach (var source in xml.Element("sprites").Elements().Where(e =>
                (string)e.Attribute("className") is "sprite" or "flag"))
            {
                string gfx = (string)source.Attribute("gfx");
                if (string.IsNullOrEmpty(gfx)) continue; // Invisible ambient-sound anchors have no artwork.
                if (gfx is "background4d" or "lampostLight" || ((level == 1 || level >= 4) && gfx is "duck" or "trafficCone")) continue;
                var authored = new Vector2((float)source.Attribute("x"), origin - (float)source.Attribute("y")) / 100;
                RRFlashVisuals.SceneryLayout(source, origin, out var centre, out var size);
                var renderer = renderers.Where(r => r.name.StartsWith(gfx + " "))
                    .OrderBy(r => Mathf.Min(Vector2.Distance(r.transform.position, authored), Vector2.Distance(r.transform.position, centre))).FirstOrDefault();
                if (!renderer) throw new InvalidDataException($"Level {level}: missing scenery instance {gfx} at {authored}");
                if (renderer.GetComponent<Collider2D>()) throw new InvalidDataException("Cannot change scenery with a physics fixture: " + renderer.name);
                renderers.Remove(renderer);
                string[] animation = ((string)source.Attribute("animationSettings") ?? "").Split(',');
                int frame = animation.Length > 2 ? int.Parse(animation[2]) : 0;
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/RR/Art/FlashFrames/{gfx}-{frame}.png");
                if (!sprite) sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/RR/Art/Scenery/{gfx}.png");
                if (!sprite) throw new InvalidDataException("Missing source artwork " + gfx + " frame " + frame);
                renderer.sprite = sprite;
                renderer.flipX = renderer.flipY = false;
                var t = renderer.transform;
                t.position = new Vector3(centre.x, centre.y, t.position.z);
                t.rotation = Quaternion.Euler(0, 0, -(float)source.Attribute("angle"));
                var rectangle = sprite.rect.size / sprite.pixelsPerUnit;
                t.localScale = new Vector3(((bool)source.Attribute("reverse") ? -1 : 1) * size.x / rectangle.x, size.y / rectangle.y, 1);
                renderer.color = RRFlashLevelSource.Tint(source);
                spriteCount++;
            }
            var polygons = xml.Element("objects").Elements("vectorTerrain").Concat(xml.Element("sprites").Elements("vectorSprite")).ToArray();
            var terrain = GameObject.Find("Terrain - ALL solid original road polygons");
            int fills = 0;
            foreach (Transform tile in terrain.transform)
            {
                if (!tile.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                int index = int.Parse(tile.name.Split(' ')[0].Substring("Terrain_".Length)) - 1;
                RRFlashVisuals.Terrain(filter.sharedMesh, tile.GetComponent<MeshRenderer>(), polygons[index], origin);
                fills++;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            report.AppendLine($"| {level} | {spriteCount} | {fills} |");
            File.WriteAllText("Diagnostics/ALL_LEVELS_VISUAL_REPAIR.md", report.ToString());
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene("Assets/RR/Scenes/Level01.unity");
    }

    [MenuItem("Renegade Racing/Campaign/Repair Level 1 tree and cable scale")]
    public static void RepairLevelOneScenery()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        var scene = EditorSceneManager.OpenScene("Assets/RR/Scenes/Level01.unity");
        RepairOpenLevelOneScenery();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void RepairOpenLevelOneScenery()
    {
        var xml = RRFlashLevelSource.Open(1);
        float origin = (float)xml.Element("objects").Element("playerCar").Attribute("y");
        var renderers = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).ToList();
        foreach (var source in xml.Element("sprites").Elements().Where(e =>
            (string)e.Attribute("gfx") is "trees" or "telephonePole" or "telephoneCables"))
        {
            string gfx = (string)source.Attribute("gfx");
            RRFlashVisuals.SceneryLayout(source, origin, out var position, out var renderedSize);
            var renderer = renderers.Where(r => r.name.StartsWith(gfx + " "))
                .OrderBy(r => Vector2.Distance(r.transform.position, position)).FirstOrDefault();
            if (!renderer || Vector2.Distance(renderer.transform.position, position) > .01f)
                throw new InvalidDataException("Cannot match original scenery instance " + gfx + " at " + position);
            if (renderer.GetComponent<Collider2D>()) throw new InvalidDataException("Scenery repair must not scale a physics fixture.");
            renderers.Remove(renderer);
            var animation = ((string)source.Attribute("animationSettings") ?? "").Split(',');
            int frame = animation.Length > 2 ? int.Parse(animation[2]) : 0;
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/RR/Art/FlashFrames/{gfx}-{frame}.png");
            if (!sprite) throw new InvalidDataException("Missing original scenery frame " + gfx + " " + frame);
            renderer.sprite = sprite;
            renderer.flipX = false;
            renderer.flipY = false;
            renderer.transform.position = position;
            renderer.transform.rotation = Quaternion.Euler(0, 0, -(float)source.Attribute("angle"));
            // Use the original full frame rectangle, not the previous image's pixel dimensions.
            var size = sprite.rect.size / sprite.pixelsPerUnit;
            renderer.transform.localScale = new Vector3(((bool)source.Attribute("reverse") ? -1 : 1) *
                renderedSize.x / size.x, renderedSize.y / size.y, 1);
        }
    }

    [MenuItem("Renegade Racing/Campaign/Rebuild and audit levels 02-18")]
    public static void Rebuild()
        => RebuildFrom(2);

    [MenuItem("Renegade Racing/Campaign/Continue audit from level 10")]
    public static void ContinueFromTen() => RebuildFrom(10);

    private static void RebuildFrom(int first)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode before rebuilding.");
        RRCampaignArt.ConfigureImports();
        UpgradeLevelOneContacts();
        var report = new StringBuilder(first > 2 && File.Exists("Diagnostics/CAMPAIGN_GENERATION_AUDIT.md")
            ? File.ReadAllText("Diagnostics/CAMPAIGN_GENERATION_AUDIT.md") : "# Campaign generation audit\n\n| Level | Title | Road polygons | Coins | Rivals | Missing terrain meshes |\n|---|---|---|---|---|---|\n");
        for (int level = first; level <= 18; level++)
        {
            RRProjectBuilder.GenerateLevel(level);
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != $"Level{level:00}") throw new InvalidOperationException("Generation failed for " + level);
            var terrain = GameObject.Find("Terrain - ALL solid original road polygons");
            var colliders = terrain.GetComponentsInChildren<PolygonCollider2D>();
            foreach (var collider in colliders.Where(c => !c.GetComponent<MeshFilter>() || !c.GetComponent<MeshFilter>().sharedMesh))
            {
                // Reuse Unity's own decomposition when an original concave path defeats ear clipping.
                var mesh = collider.CreateMesh(false, false);
                if (!mesh || mesh.vertexCount == 0) throw new InvalidDataException("Unrenderable terrain " + level + " " + collider.name);
                mesh.hideFlags = HideFlags.None;
                mesh.name = "Original terrain " + level + " " + collider.name;
                mesh.uv = mesh.vertices.Select(v => new Vector2(v.x, v.y) * .55f).ToArray();
                string path = $"Assets/RR/Generated/terrain_L{level:00}_{collider.name.Split(' ')[0]}_decomposed.asset";
                var previous = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (previous) { EditorUtility.CopySerialized(mesh, previous); previous.hideFlags = HideFlags.None; UnityEngine.Object.DestroyImmediate(mesh); }
                else AssetDatabase.CreateAsset(mesh, path);
                var filter = collider.GetComponent<MeshFilter>();
                if (!filter) filter = collider.gameObject.AddComponent<MeshFilter>();
                filter.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                var renderer = collider.GetComponent<MeshRenderer>();
                if (!renderer) renderer = collider.gameObject.AddComponent<MeshRenderer>();
                string texture = collider.sharedMaterial.name.Contains("cave") ? "cave" :
                    collider.sharedMaterial.name.Contains("snow") ? "snow" :
                    collider.sharedMaterial.name.Contains("asphalt") ? "asphalt" : "mud";
                renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"Assets/RR/Generated/Terrain_{texture}_v02.mat");
                renderer.sortingOrder = 80;
                var sourceXml = RRFlashLevelSource.Open(level);
                var sourcePolygons = sourceXml.Element("objects").Elements("vectorTerrain")
                    .Concat(sourceXml.Element("sprites").Elements("vectorSprite")).ToArray();
                int sourceIndex = int.Parse(collider.name.Split(' ')[0].Substring("Terrain_".Length)) - 1;
                RRFlashVisuals.Terrain(filter.sharedMesh, renderer, sourcePolygons[sourceIndex],
                    (float)sourceXml.Element("objects").Element("playerCar").Attribute("y"));
            }
            var xml = RRFlashLevelSource.Open(level);
            report.AppendLine($"| {level} | {(string)xml.Attribute("title")} | {colliders.Length} | {UnityEngine.Object.FindObjectsByType<RRCoin>(FindObjectsSortMode.None).Length} | {UnityEngine.Object.FindObjectsByType<RRReplayGhost>(FindObjectsSortMode.None).Length} | {colliders.Count(c => !c.GetComponent<MeshFilter>())} |");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            File.WriteAllText("Diagnostics/CAMPAIGN_GENERATION_AUDIT.md", report.ToString());
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene("Assets/RR/Scenes/Level10.unity");
        Debug.Log("Campaign generation and mesh audit completed for Levels 2-18.");
    }

    private static void UpgradeLevelOneContacts()
    {
        var scene = EditorSceneManager.OpenScene("Assets/RR/Scenes/Level01.unity");
        RepairOpenLevelOneScenery();
        var player = UnityEngine.Object.FindAnyObjectByType<RRVehicleController>();
        var effects = player.GetComponent<RRVehicleEffects>();
        effects.perfect = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RR/Audio/perfect.mp3");
        effects.combo = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RR/Audio/combo.mp3");
        RRCampaignImporter.ConfigureGroundEffects(RRFlashLevelSource.Open(1), effects, 1);
        foreach (var body in new[] { player.body, player.rear.Body, player.front.Body })
        {
            var impact = body.GetComponent<RRAsphaltImpact>();
            if (!impact) impact = body.gameObject.AddComponent<RRAsphaltImpact>();
            impact.wheel = body != player.body;
            impact.effects = effects;
            impact.output = effects.effectsSound;
            impact.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RR/Audio/" + (impact.wheel ? "tireImpact" : "carImpact1") + ".mp3");
        }
        var coins = RRFlashLevelSource.Open(1).Element("objects").Elements("coin").ToArray();
        var original = RRFlashLevelSource.Open(1);
        foreach (var cone in UnityEngine.Object.FindObjectsByType<RRTrafficCone>(FindObjectsSortMode.None))
            RRCampaignImporter.ConfigureConeAudio(cone, original, original.Element("objects").Element("trafficCone"));
        foreach (var coin in UnityEngine.Object.FindObjectsByType<RRCoin>(FindObjectsSortMode.None))
        {
            coin.useAuthoredSize = true;
            coin.transform.localScale = Vector3.one;
            if (coin.TryGetComponent<CircleCollider2D>(out var circle)) UnityEngine.Object.DestroyImmediate(circle);
            if (!coin.TryGetComponent<BoxCollider2D>(out var box)) box = coin.gameObject.AddComponent<BoxCollider2D>();
            var source = coins[int.Parse(coin.name.Substring("Coin_".Length))];
            float border = 2 * (float)source.Attribute("border");
            box.isTrigger = true;
            box.size = new Vector2((float)source.Attribute("width") + border, (float)source.Attribute("height") + border) / 100;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
