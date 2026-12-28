using System;
using System.IO;
using System.Linq;
using RR.Frontend;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class GarageStyleAInstaller
{
    const string Job="Diagnostics/GarageStore/StyleA/import.request";
    static GarageStyleAInstaller(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        if(!File.Exists(Job)||EditorApplication.isCompiling)return;
        if(EditorApplication.isPlaying){EditorApplication.ExitPlaymode();return;}
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Job);
        try{Import();File.WriteAllText("Diagnostics/GarageStore/StyleA/import.result","PASS");}
        catch(Exception e){File.WriteAllText("Diagnostics/GarageStore/StyleA/import.result",e.ToString());Debug.LogException(e);}
    }
    [MenuItem("Renegade Racing/Garage/Import Style A Garage Previews Only")]
    public static void Import()
    {
        if(AssetDatabase.LoadAssetAtPath<ModernVehicleVisualCatalog>("Assets/RR/Cars/Garage/Resources/RRFrontend/ModernVehicleVisuals.asset")){ModernVehicleArtInstaller.Import();return;}
        const string root="Assets/RR/Cars/Garage/Original";
        foreach(var path in Directory.GetFiles(root,"*.png",SearchOption.AllDirectories))
        {
            AssetDatabase.ImportAsset(path);var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
            importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.maxTextureSize=4096;importer.filterMode=FilterMode.Bilinear;importer.wrapMode=TextureWrapMode.Clamp;importer.spritePixelsPerUnit=100;
            var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(settings);importer.SaveAndReimport();
        }
        var a=AssetDatabase.LoadAssetAtPath<GarageAssets>("Assets/RR/Cars/Garage/Resources/RRFrontend/GarageAssets.asset");
        var catalog=GarageCatalog.Load();
        // Never change cars[], native race skins[], prefabs, colliders or wheel transforms.
        a.garagePreviews=catalog.original_cars.SelectMany(c=>c.skins.Select(s=>new GarageSkinArt{key=GarageCatalog.SkinKey(c.id,s.id),sprite=AssetDatabase.LoadAssetAtPath<Sprite>(root+"/"+c.id+"/"+s.id+".png")})).ToArray();
        if(a.garagePreviews.Length!=72||a.garagePreviews.Any(p=>!p.sprite))throw new InvalidDataException("Incomplete Style A previews");
        EditorUtility.SetDirty(a);AssetDatabase.SaveAssets();
    }
}
