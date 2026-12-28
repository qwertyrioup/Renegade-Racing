using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Level-local artwork only: original terrain assets and collision meshes stay shared/read-only.
public static class RRSelectedCrystalGround
{
    private const string Root = "Assets/RR/EnvironmentPacks/CrystalMine/Art/";

    [MenuItem("Renegade Racing/Crystal Mine/Apply selected dark indigo ground")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            SceneManager.GetActiveScene().path != "Assets/RR/Scenes/Custom/Level25_TheFirstShaft.unity")
            throw new InvalidOperationException("Open the saved First Shaft scene outside Play Mode.");
        var terrain = GameObject.Find("Terrain - ALL solid original road polygons");
        if (!terrain) throw new InvalidDataException("Original terrain root missing.");
        var rock = Import("DarkIndigoBasalt", false);
        var rim = Import("DarkIndigoRim", true);
        var fill = Material("DarkIndigoGround", rock);
        fill.mainTextureScale = Vector2.one;
        var edge = Material("DarkIndigoEdge", rim);
        // The strip occupies the middle of its transparent canvas.
        edge.mainTextureScale = new Vector2(1, .25f);
        edge.mainTextureOffset = new Vector2(0, .375f);
        int faces = 0, edges = 0;
        foreach (var mesh in terrain.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!mesh.sharedMaterial || !mesh.sharedMaterial.HasProperty("_MainTex") || !mesh.sharedMaterial.mainTexture) continue;
            string name = mesh.sharedMaterial.mainTexture.name;
            if (!name.Equals("cave", StringComparison.OrdinalIgnoreCase) && name != "LavenderSlate" && name != "DarkIndigoBasalt") continue;
            mesh.sharedMaterial = fill;
            faces++;
            foreach (var line in mesh.GetComponentsInChildren<LineRenderer>(true))
            {
                line.sharedMaterial = edge;
                line.widthMultiplier = .18f;
                line.textureScale = new Vector2(.5f, 1);
                edges++;
            }
        }
        EditorUtility.SetDirty(fill);
        EditorUtility.SetDirty(edge);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        File.WriteAllText("Diagnostics/CrystalMine/DarkIndigoBuild.txt",
            $"User screenshot selection: dark indigo fractured basalt with sparse purple crystals. Supersedes incorrectly applied pale C slate. Replaced {faces} rock faces and {edges} visual edge strips. Original meshes/colliders, physics, pickups, props, rivals and other levels unchanged.");
        if (faces == 0) throw new InvalidDataException("No cave ground faces matched.");
    }

    private static Texture2D Import(string name, bool alpha)
    {
        string path = Root + name + ".png";
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (!importer) throw new FileNotFoundException(path);
        importer.textureType = TextureImporterType.Default;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = 4096;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Bilinear;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.alphaIsTransparency = alpha;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Material Material(string name, Texture2D texture)
    {
        string path = Root + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find("RR/TexturedTerrain"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.mainTexture = texture;
        material.SetColor("_BaseColor", Color.white);
        return material;
    }
}
