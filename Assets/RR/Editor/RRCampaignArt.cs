using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal static class RRCampaignArt
{
    internal static void WriteSceneryMetrics()
    {
        var lines = new System.Collections.Generic.List<string> {
            "asset,rectWidth,rectHeight,ppu,boundsWidth,boundsHeight,boundsCenterX,boundsCenterY,pivotX,pivotY" };
        foreach (string path in Directory.GetFiles("Assets/RR/Art/FlashFrames", "*.png"))
        {
            string name = Path.GetFileName(path);
            if (!name.StartsWith("trees-") && !name.StartsWith("telephone")) continue;
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path.Replace('\\', '/'));
            lines.Add(FormattableString.Invariant($"{name},{sprite.rect.width},{sprite.rect.height},{sprite.pixelsPerUnit},{sprite.bounds.size.x},{sprite.bounds.size.y},{sprite.bounds.center.x},{sprite.bounds.center.y},{sprite.pivot.x},{sprite.pivot.y}"));
        }
        File.WriteAllLines("Diagnostics/scenery-sprite-metrics.csv", lines);
    }

    internal static void WriteSceneSceneryMetrics()
    {
        var previous = UnityEditor.SceneManagement.EditorSceneManager.GetSceneManagerSetup();
        var lines = new System.Collections.Generic.List<string> { "level,kind,name,asset,x,y,width,height,angle,flip" };
        try
        {
            for (int level = 1; level <= 18; level++)
            {
                var xml = RRFlashLevelSource.Open(level);
                float origin = (float)xml.Element("objects").Element("playerCar").Attribute("y");
                foreach (var e in xml.Element("sprites").Elements().Where(e =>
                    (string)e.Attribute("gfx") == "trees" || ((string)e.Attribute("gfx") ?? "").StartsWith("telephone")))
                    lines.Add(FormattableString.Invariant($"{level},source,{(string)e.Attribute("gfx")},,{(float)e.Attribute("x") / 100},{(origin - (float)e.Attribute("y")) / 100},{(float)e.Attribute("width") / 100},{(float)e.Attribute("height") / 100},{-(float)e.Attribute("angle")},{(bool)e.Attribute("reverse")}"));
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene($"Assets/RR/Scenes/Level{level:00}.unity");
                foreach (var r in UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
                {
                    if (!r.sprite) continue;
                    string path = AssetDatabase.GetAssetPath(r.sprite);
                    if (!r.name.Contains("trees") && !r.name.Contains("telephone") && !path.Contains("/trees") && !path.Contains("/telephone")) continue;
                    var size = r.sprite.rect.size / r.sprite.pixelsPerUnit;
                    var centre = r.transform.TransformPoint((r.sprite.rect.size / 2 - r.sprite.pivot) / r.sprite.pixelsPerUnit);
                    lines.Add(FormattableString.Invariant($"{level},unity,{r.name},{path},{centre.x},{centre.y},{size.x * Mathf.Abs(r.transform.lossyScale.x)},{size.y * Mathf.Abs(r.transform.lossyScale.y)},{r.transform.eulerAngles.z},{r.flipX ^ r.transform.lossyScale.x < 0}"));
                }
            }
        }
        finally { UnityEditor.SceneManagement.EditorSceneManager.RestoreSceneManagerSetup(previous); }
        File.WriteAllLines("Diagnostics/scenery-scene-metrics.csv", lines);
    }

    internal static Sprite Car(string gfx, int paint = 0)
    {
        int index = int.Parse(gfx.Substring(3));
        // The campaign builder keeps its Flash-faithful fallback art inside the
        // canonical gameplay-car tree.  Runtime scenes replace this fallback
        // with ModernVehicleVisuals, so this method must never point at the
        // removed CustomArt duplicate tree.
        string path = $"Assets/RR/Cars/Game/Original/FlashFallback/Bodies/car{index}.png";
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    internal static void Fit(SpriteRenderer renderer, Vector2 size)
    {
        if (!renderer.sprite) throw new InvalidDataException("Missing car art for " + renderer.name);
        var art = new GameObject("Enhanced body artwork");
        art.transform.SetParent(renderer.transform, false);
        art.transform.localScale = new Vector3(size.x / renderer.sprite.bounds.size.x,
            size.y / renderer.sprite.bounds.size.y, 1);
        var child = art.AddComponent<SpriteRenderer>();
        child.sprite = renderer.sprite;
        child.color = renderer.color;
        child.sortingOrder = renderer.sortingOrder;
        child.sharedMaterial = renderer.sharedMaterial;
        renderer.enabled = false;
    }

    internal static void ConfigureImports()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/RR/Cars/Game/Original/FlashFallback", "Assets/CustomArt/Enhanced/Environment", "Assets/RR/Art" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) continue;
            bool changed = importer.textureCompression != TextureImporterCompression.Uncompressed ||
                importer.mipmapEnabled || importer.npotScale != TextureImporterNPOTScale.None || importer.maxTextureSize < 4096;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 4096;
            importer.alphaIsTransparency = true;
            if (path.StartsWith("Assets/RR/Cars/Game/Original/FlashFallback") || path.Contains("/FlashFrames/"))
            {
                changed |= importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                // Flash fallback cars remain 8x, while neighboring extracted
                // atlas frames remain 2x. Keep their import scale explicit.
                bool enhancedCar = path.StartsWith("Assets/RR/Cars/Game/Original/FlashFallback") ||
                    System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path), @"^car\d+\.png$");
                float pixelsPerUnit = enhancedCar ? 800 : 200;
                changed |= importer.spritePixelsPerUnit != pixelsPerUnit;
                importer.spritePixelsPerUnit = pixelsPerUnit;
            }
            if (path.Contains("/Textures/"))
            {
                changed |= importer.wrapMode != TextureWrapMode.Repeat;
                importer.wrapMode = TextureWrapMode.Repeat;
                if (path.EndsWith("/cave.png"))
                {
                    changed |= importer.textureType != TextureImporterType.Sprite;
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                }
            }
            if (changed) importer.SaveAndReimport();
        }
    }
}
