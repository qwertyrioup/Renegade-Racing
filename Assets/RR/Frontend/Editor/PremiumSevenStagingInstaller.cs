using System;
using System.IO;
using System.Linq;
using RR.Frontend;
using UnityEditor;
using UnityEngine;
[InitializeOnLoad]
public static class PremiumSevenStagingInstaller
{
    public const string CatalogPath="Assets/RR/Cars/Game/Premium/PremiumSevenReview.asset";
    const string Root="Assets/RR/Cars/Game/Premium/ProvisionalReview",Job="Diagnostics/GarageStore/PremiumSevenStaging/import.request";
    public static readonly string[] Approved={"desert_fang","crimson_viper","thunder_beast","iron_scorpion"};
    [Serializable] class Manifest{public Car[] cars;}
    [Serializable] class Car{public string id;public int[] source_resolution;public Skin[] skins;}
    [Serializable] class Skin{public string id,recommended_garage_and_safe_game_png,optional_separated_body_png;public int[] cropped_source_origin_px;public Wheel[] wheels;}
    [Serializable] class Wheel{public string side,png;public int[] center_px;public float radius_px;}
    [Serializable] class MenuRect{public string id;public float x,y,top,width,height;}
    [Serializable] class MenuRects{public MenuRect[] items;}
    static PremiumSevenStagingInstaller(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        if(!File.Exists(Job)||EditorApplication.isCompiling||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Job);try{Import();File.WriteAllText("Diagnostics/GarageStore/PremiumSevenStaging/import.result","PASS");}
        catch(Exception e){File.WriteAllText("Diagnostics/GarageStore/PremiumSevenStaging/import.result",e.ToString());Debug.LogException(e);}
    }
    [MenuItem("Renegade Racing/Garage/Stage Seven Approved Premium Illustrations")]
    public static void Import()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach(var path in Directory.GetFiles(Root,"*.png",SearchOption.AllDirectories))
        {
            var imp=(TextureImporter)AssetImporter.GetAtPath(path);imp.textureType=TextureImporterType.Sprite;imp.spriteImportMode=SpriteImportMode.Single;
            var settings=new TextureImporterSettings();imp.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;imp.SetTextureSettings(settings);
            imp.alphaIsTransparency=true;imp.mipmapEnabled=false;imp.textureCompression=TextureImporterCompression.Uncompressed;imp.maxTextureSize=2048;imp.filterMode=FilterMode.Bilinear;imp.wrapMode=TextureWrapMode.Clamp;imp.spritePixelsPerUnit=100;imp.SaveAndReimport();
        }
        var a=AssetDatabase.LoadAssetAtPath<GarageAssets>("Assets/RR/Cars/Garage/Resources/RRFrontend/GarageAssets.asset");
        var catalog=AssetDatabase.LoadAssetAtPath<PremiumSevenArtCatalog>(CatalogPath);
        if(!catalog){catalog=ScriptableObject.CreateInstance<PremiumSevenArtCatalog>();catalog.cars=Array.Empty<PremiumReviewCar>();AssetDatabase.CreateAsset(catalog,CatalogPath);}
        var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(Root+"/Data/approved_seven_manifest.json"));
        var menuRects=JsonUtility.FromJson<MenuRects>(File.ReadAllText(Root+"/Data/menu_frame_rects.json"));
        var rows=manifest.cars.Select(car=>
        {
            if(!Approved.Contains(car.id))throw new InvalidDataException("Unapproved premium design: "+car.id);
            var entry=a.Car(car.id);var previous=catalog.Car(car.id);
            var menuRect=menuRects.items.First(r=>r.id==car.id);
            return new PremiumReviewCar{id=car.id,width=car.source_resolution[0],height=car.source_resolution[1],fallbackBody=previous?.fallbackBody??entry.body,fallbackQuality=previous?.fallbackQuality??entry.qualityNote,fallbackBaked=previous?.fallbackBaked??entry.previewIncludesWheels,skins=car.skins.Select(s=>
            {
                var rear=s.wheels.First(w=>w.side=="rear");var front=s.wheels.First(w=>w.side=="front");
                return new PremiumReviewSkin{id=s.id,assembled=Assembled(car.id,s.id,s.recommended_garage_and_safe_game_png,menuRect),body=Sprite(s.optional_separated_body_png),rear=Sprite(rear.png),front=Sprite(front.png),rearCenter=new Vector2(rear.center_px[0],rear.center_px[1]),frontCenter=new Vector2(front.center_px[0],front.center_px[1]),rearRadius=rear.radius_px,frontRadius=front.radius_px,cropOrigin=new Vector2(s.cropped_source_origin_px[0]+menuRect.x,s.cropped_source_origin_px[1]+menuRect.top),fallback=previous?.Skin(s.id)?.fallback??a.Skin(car.id,s.id)};
            }).ToArray()};
        }).ToArray();
        if(rows.Length!=4||rows.Sum(c=>c.skins.Length)!=24)throw new InvalidDataException("Expected exactly four approved cars and twenty-four skins");
        catalog.cars=rows;catalog.bodyMaterial=a.modernVisuals.bodyMaterial;EditorUtility.SetDirty(catalog);Bind(a);AssetDatabase.SaveAssets();
    }
    static Sprite Sprite(string relative){var s=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/"+relative);if(!s)throw new InvalidDataException("Missing complete premium layer "+relative);return s;}
    static Sprite Assembled(string car,string skin,string source,MenuRect frame)
    {
        string folder="Assets/RR/Cars/Garage/Bindings/PremiumReview/"+car;Directory.CreateDirectory(folder);string path=folder+"/"+skin+".asset";
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/"+source);var rect=new Rect(frame.x,frame.y,frame.width,frame.height);
        var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);if(sprite&&sprite.texture==texture&&sprite.rect==rect)return sprite;
        var made=UnityEngine.Sprite.Create(texture,rect,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);made.name=car+" "+skin+" assembled staging";
        if(sprite){EditorUtility.CopySerialized(made,sprite);UnityEngine.Object.DestroyImmediate(made);EditorUtility.SetDirty(sprite);}else{sprite=made;AssetDatabase.CreateAsset(sprite,path);}
        return sprite;
    }
    public static void Bind(GarageAssets a)
    {
        var catalog=AssetDatabase.LoadAssetAtPath<PremiumSevenArtCatalog>(CatalogPath);if(!catalog)return;
        foreach(var c in catalog.cars)
        {
            var entry=a.Car(c.id);entry.body=c.Skin("default").assembled;entry.previewIncludesWheels=true;entry.qualityNote="Provisionally approved v5 assembled illustration. Gameplay staging review; not production approval.";
            foreach(var s in c.skins)a.skins.First(x=>x.key==GarageCatalog.SkinKey(c.id,s.id)).sprite=s.assembled;
        }
        EditorUtility.SetDirty(a);
    }
    [MenuItem("Renegade Racing/Garage/Restore Seven Premium Artwork Fallbacks")]
    public static void Restore()
    {
        var c=AssetDatabase.LoadAssetAtPath<PremiumSevenArtCatalog>(CatalogPath);if(!c)return;
        var a=AssetDatabase.LoadAssetAtPath<GarageAssets>("Assets/RR/Cars/Garage/Resources/RRFrontend/GarageAssets.asset");
        foreach(var row in c.cars){var entry=a.Car(row.id);entry.body=row.fallbackBody;entry.previewIncludesWheels=row.fallbackBaked;entry.qualityNote=row.fallbackQuality;foreach(var s in row.skins)a.skins.First(x=>x.key==GarageCatalog.SkinKey(row.id,s.id)).sprite=s.fallback;}
        EditorUtility.SetDirty(a);AssetDatabase.SaveAssets();
    }
}
