using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor;
using UnityEngine;

// Visual-only translations of FlxBox2dLoadLevel.createSprites and
// FlxBox2dUtil.CreateMovieClipFromVectors. No collision or vehicle parameters.
internal static class RRFlashVisuals
{
    private static readonly Dictionary<string, Vector2> BitmapSizes = new Dictionary<string, Vector2>();
    private static readonly Dictionary<string, Material> EdgeMaterials = new Dictionary<string, Material>();

    internal static void SceneryLayout(XElement source, float origin, out Vector2 centre, out Vector2 size)
    {
        float width = (float)source.Attribute("width"), height = (float)source.Attribute("height");
        float nativeWidth = (float?)source.Attribute("gfxWidth") ?? width;
        float nativeHeight = (float?)source.Attribute("gfxHeight") ?? height;
        float renderedHeight = nativeHeight * width / nativeWidth;
        centre = new Vector2((float)source.Attribute("x"), origin - (float)source.Attribute("y") - (renderedHeight - height) / 2) / 100;
        size = new Vector2(width, renderedHeight) / 100;
    }

    private static Vector2 BitmapSize(string gfx)
    {
        if (BitmapSizes.TryGetValue(gfx, out var size)) return size;
        string image = Directory.GetFiles("OriginalFlash/Extracted/images", $"*_gfx.{gfx}_gfx.{gfx}.png").FirstOrDefault();
        if (image != null)
        {
            byte[] bytes = File.ReadAllBytes(image);
            int Read(int i) => bytes[i] << 24 | bytes[i + 1] << 16 | bytes[i + 2] << 8 | bytes[i + 3];
            size = new Vector2(Read(16), Read(20));
        }
        else
        {
            string folder = Directory.GetDirectories("OriginalFlash/Extracted/sprites", $"*_gfx.{gfx}_gfx.{gfx}").FirstOrDefault();
            if (folder == null) throw new InvalidDataException("Missing original bitmap dimensions for " + gfx);
            var svg = XDocument.Load(Path.Combine(folder, "1.svg")).Root;
            float Read(string key) => float.Parse(((string)svg.Attribute(key)).Replace("px", ""), CultureInfo.InvariantCulture);
            size = new Vector2(Read("width"), Read("height"));
        }
        BitmapSizes.Add(gfx, size);
        return size;
    }

    internal static void Terrain(Mesh mesh, MeshRenderer renderer, XElement source, float origin)
    {
        string gfx = (string)source.Attribute("gfx");
        var vertices = mesh.vertices;
        if (!string.IsNullOrEmpty(gfx))
        {
            Vector2 bitmap = BitmapSize(gfx);
            float scale = (float?)source.Attribute("textureScale") ?? 1;
            mesh.uv = vertices.Select(v => new Vector2(v.x * 100 / (bitmap.x * scale),
                1 - (origin - v.y * 100) / (bitmap.y * scale))).ToArray();
        }
        else
        {
            // Flash's LINEAR gradient is evaluated in its createGradientBox, including
            // line padding; empty gfx means a color fill, never a fallback mud texture.
            var points = new[] { source }.Concat(source.Elements("node")).ToArray();
            float pad = ((float?)source.Attribute("lineSize") ?? 0) / 2;
            float minX = points.Min(p => (float)p.Attribute("x")) - pad;
            float minY = points.Min(p => (float)p.Attribute("y")) - pad;
            float width = points.Max(p => (float)p.Attribute("x")) + pad - minX;
            float height = points.Max(p => (float)p.Attribute("y")) + pad - minY;
            float angle = ((float?)source.Attribute("fillAngle") ?? 0) * Mathf.Deg2Rad;
            mesh.uv = vertices.Select(v => new Vector2(.5f + Mathf.Cos(angle) * ((v.x * 100 - minX) / width - .5f) +
                Mathf.Sin(angle) * ((origin - v.y * 100 - minY) / height - .5f), 0)).ToArray();
            string colors = (string)source.Attribute("fillColors"), ratios = (string)source.Attribute("fillRatios");
            string path = "Assets/RR/Generated/SourceFill-" + Hash128.Compute(colors + ":" + ratios) + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("RR/SourceVectorFill"));
                AssetDatabase.CreateAsset(material, path);
            }
            string[] stops = colors.Split(','), positions = ratios.Split(',');
            if (stops.Length > 3) throw new InvalidDataException("Unsupported source gradient stop count.");
            material.SetFloat("_StopCount", stops.Length);
            var fractions = Vector4.zero;
            for (int i = 0; i < stops.Length; i++)
            {
                uint argb = unchecked((uint)Convert.ToUInt64(stops[i].Substring(2), 16));
                material.SetVector("_Stop" + i, new Vector4((argb >> 16 & 255) / 255f,
                    (argb >> 8 & 255) / 255f, (argb & 255) / 255f, (argb >> 24) / 255f));
                fractions[i] = positions.Length > i && !string.IsNullOrWhiteSpace(positions[i])
                    ? float.Parse(positions[i], CultureInfo.InvariantCulture) / 255 : i;
            }
            material.SetVector("_Ratios", fractions);
            EditorUtility.SetDirty(material);
            renderer.sharedMaterial = material;
        }
        EditorUtility.SetDirty(mesh);
        RebuildEdges(renderer.transform, source, origin, renderer.sortingOrder + 1);
    }

    private static Material EdgeMaterial(string gfx)
    {
        if (EdgeMaterials.TryGetValue(gfx, out var cached) && cached) return cached;
        string original = Directory.GetFiles("OriginalFlash/Extracted/images", $"*_gfx.{gfx}_gfx.{gfx}.png").Single();
        string path = "Assets/RR/Art/SurfaceEdges/" + gfx + ".png";
        Directory.CreateDirectory("Assets/RR/Art/SurfaceEdges");
        if (!File.Exists(path)) File.Copy(original, path);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();
        string materialPath = "Assets/RR/Generated/SourceEdge-" + gfx + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material)
        {
            material = new Material(Shader.Find("RR/TexturedTerrain"));
            AssetDatabase.CreateAsset(material, materialPath);
        }
        // Keep enhanced edge art when it is an edge strip, not the similarly named
        // full snow terrain image. UV repetition still uses original pixel dimensions.
        var enhanced = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/CustomArt/Enhanced/Environment/Textures/" + gfx + ".png");
        Vector2 native = BitmapSize(gfx);
        material.mainTexture = enhanced && Mathf.Abs(enhanced.width / (float)enhanced.height - native.x / native.y) < .01f
            ? enhanced : AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        EditorUtility.SetDirty(material);
        EdgeMaterials[gfx] = material;
        return material;
    }

    private static void RebuildEdges(Transform tile, XElement source, float origin, int order)
    {
        foreach (var old in tile.GetComponentsInChildren<LineRenderer>())
        {
            if (old.GetComponent<Collider2D>()) throw new InvalidDataException("An edge stroke must not own collision geometry.");
            UnityEngine.Object.DestroyImmediate(old.gameObject);
        }
        string[] textures = ((string)source.Attribute("lineTextures") ?? "").Split(',');
        float thickness = (float?)source.Attribute("lineSize") ?? 0;
        if (thickness <= 0 || textures.All(string.IsNullOrEmpty)) return;
        float scale = (float?)source.Attribute("lineTextureScale") ?? 1;
        var points = new[] { source }.Concat(source.Elements("node"))
            .Select(p => new Vector2((float)p.Attribute("x"), origin - (float)p.Attribute("y")) / 100).ToList();
        if (points[0] == points[^1]) points.RemoveAt(points.Count - 1);
        for (int i = 0; i < points.Count; i++)
        {
            Vector2 a = points[i], b = points[(i + 1) % points.Count];
            Vector2 direction = b - a;
            if (direction.sqrMagnitude < .00000001f) continue;
            float angle = Mathf.Repeat(Mathf.Atan2(-direction.y, direction.x) * Mathf.Rad2Deg, 360);
            int sector = Mathf.Min(textures.Length - 1, (int)(angle / (360f / textures.Length)));
            string gfx = textures[sector];
            if (string.IsNullOrEmpty(gfx)) continue;
            var edge = new GameObject("Original source edge " + i + " " + gfx);
            edge.transform.SetParent(tile, false);
            var line = edge.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = 2;
            line.SetPosition(0, a);
            line.SetPosition(1, b);
            line.widthMultiplier = thickness / 100;
            line.textureMode = LineTextureMode.Tile;
            line.textureScale = new Vector2(100 / (BitmapSize(gfx).x * scale), 1 / scale);
            line.sortingOrder = order;
            line.sharedMaterial = EdgeMaterial(gfx);
        }
    }
}
