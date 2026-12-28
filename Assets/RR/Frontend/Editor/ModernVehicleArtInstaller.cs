using System;
using System.IO;
using System.Linq;
using RR.Frontend;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class ModernVehicleArtInstaller
{
    public const string GameRoot="Assets/RR/Cars/Game/Original";
    public const string GarageRoot="Assets/RR/Cars/Garage/Original";
    public static string SourceRoot=>GameRoot;
    const string Job="Diagnostics/GarageStore/RaceVisuals/import.request";
    // The clean project deliberately excludes OriginalFlash.  These values are
    // the verified original registry ordering and keep replay-car matching
    // stable without making the active art importer depend on archived source.
    static readonly System.Collections.Generic.Dictionary<string,int> CarTypes = new System.Collections.Generic.Dictionary<string,int>
    {
        {"car5",0},{"car4",1},{"car3",2},{"car2",3},{"car1",4},{"car6",5},
        {"car7",6},{"car8",7},{"car9",8},{"car10",9},{"car11",10},{"car12",11}
    };
    static ModernVehicleArtInstaller(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        if(!File.Exists(Job)||EditorApplication.isCompiling)return;
        if(EditorApplication.isPlaying){EditorApplication.ExitPlaymode();return;}
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Job);try{Import();File.WriteAllText("Diagnostics/GarageStore/RaceVisuals/import.result","PASS");}
        catch(Exception e){File.WriteAllText("Diagnostics/GarageStore/RaceVisuals/import.result",e.ToString());Debug.LogException(e);}
    }
    [Serializable] class Source{public ModernVehicleVisual[] items;}
    [Serializable] class Crop{public string id,car,skin;public float x,y,width,height;}
    [Serializable] class Crops{public Crop[] items;}
    [MenuItem("Renegade Racing/Garage/Apply Aligned Original Car Artwork")]
    public static void Import()
    {
        foreach(var file in Directory.GetFiles(SourceRoot,"*.png",SearchOption.AllDirectories))
        {
            AssetDatabase.ImportAsset(file);
            var importer=(TextureImporter)AssetImporter.GetAtPath(file);
            var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);
            if(importer.textureType==TextureImporterType.Sprite&&importer.spriteImportMode==SpriteImportMode.Single&&settings.spriteMeshType==SpriteMeshType.FullRect&&importer.spritePixelsPerUnit==100&&importer.alphaIsTransparency&&!importer.mipmapEnabled&&importer.textureCompression==TextureImporterCompression.Uncompressed&&importer.maxTextureSize==2048&&importer.filterMode==FilterMode.Bilinear&&importer.wrapMode==TextureWrapMode.Clamp)continue;
            settings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(settings);
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.spritePixelsPerUnit=100;
            importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.maxTextureSize=2048;importer.filterMode=FilterMode.Bilinear;importer.wrapMode=TextureWrapMode.Clamp;importer.SaveAndReimport();
        }
        var a=AssetDatabase.LoadAssetAtPath<GarageAssets>("Assets/RR/Cars/Garage/Resources/RRFrontend/GarageAssets.asset");
        string asset="Assets/RR/Cars/Garage/Resources/RRFrontend/ModernVehicleVisuals.asset";
        var catalog=AssetDatabase.LoadAssetAtPath<ModernVehicleVisualCatalog>(asset);
        if(!catalog){catalog=ScriptableObject.CreateInstance<ModernVehicleVisualCatalog>();AssetDatabase.CreateAsset(catalog,asset);}
        var rows=JsonUtility.FromJson<Source>(File.ReadAllText(SourceRoot+"/Config/aligned_arches.json"));
        var rects=JsonUtility.FromJson<Crops>(File.ReadAllText(SourceRoot+"/Config/aligned_wheel_rects.json"));
        var config=GarageCatalog.Load();
        foreach(var row in rows.items)
        {
            row.bodyGfx=config.Car(row.id).original_body_gfx;
            if(!CarTypes.TryGetValue(row.bodyGfx,out row.carType))throw new InvalidDataException("Unknown original body mapping: "+row.bodyGfx);
            row.bodies=config.Car(row.id).skins.Select(s=>new GarageSkinArt{key=s.id,sprite=AssetDatabase.LoadAssetAtPath<Sprite>(SourceRoot+"/Skins/"+row.id+"/"+s.id+".png")}).ToArray();
            row.previews=config.Car(row.id).skins.Select(s=>new GarageSkinArt{key=s.id,sprite=AssetDatabase.LoadAssetAtPath<Sprite>(GarageRoot+"/"+row.id+"/"+s.id+".png")}).ToArray();
            // The ten restyled supplied composites retain the earlier misplaced wheels.
            // Render their wheel-less bodies with measured independent wheels instead.
            row.assemblePreview=row.id!="morris"&&row.id!="littlefoot";
            row.rearWheel=Wheel(row.id,"rear",rects);row.frontWheel=Wheel(row.id,"front",rects);
            if(row.bodies.Any(s=>!s.sprite))throw new InvalidDataException("Missing body art: "+row.id);
        }
        catalog.cars=rows.items;
        const string material="Assets/RR/Cars/Game/Original/Style A aligned body.mat";
        catalog.bodyMaterial=AssetDatabase.LoadAssetAtPath<Material>(material);
        if(!catalog.bodyMaterial){catalog.bodyMaterial=new Material(Shader.Find("RR/AlignedVehicleBody"));AssetDatabase.CreateAsset(catalog.bodyMaterial,material);}
        a.modernVisuals=catalog;
        a.garagePreviews=catalog.cars.SelectMany(c=>c.bodies.Select(b=>new GarageSkinArt{key=GarageCatalog.SkinKey(c.id,b.key),sprite=c.Preview(b.key)??b.sprite})).ToArray();
        EditorUtility.SetDirty(catalog);EditorUtility.SetDirty(a);AssetDatabase.SaveAssets();
    }
    static Sprite Wheel(string car,string side,Crops rects)
    {
        string folder="Assets/RR/Cars/Game/Bindings/OriginalWheels";Directory.CreateDirectory(folder);string path=folder+"/"+car+"-"+side+".asset";
        var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);
        var crop=rects.items.First(c=>c.id==car+"/"+side);var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(SourceRoot+"/Wheels/"+car+"/"+side+".png");
        var rect=new Rect(crop.x,crop.y,crop.width,crop.height);
        if(sprite && sprite.texture==texture && sprite.rect==rect)return sprite;
        var replacement=Sprite.Create(texture,rect,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);replacement.name=car+" aligned "+side;
        if(sprite){EditorUtility.CopySerialized(replacement,sprite);UnityEngine.Object.DestroyImmediate(replacement);EditorUtility.SetDirty(sprite);}
        else{sprite=replacement;AssetDatabase.CreateAsset(sprite,path);}
        return sprite;
    }
}
