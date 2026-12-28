using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

// First Shaft only. Original levels, water fixtures and physics assets are not edited.
public static class RRCrystalMineSafety
{
    const string Art="Assets/RR/EnvironmentPacks/CrystalMine/Art/";
    public static void Apply()
    {
        var player=Object.FindAnyObjectByType<RRVehicleController>();
        if(!player || Object.FindAnyObjectByType<RRCameraAndHUD>().levelIndex!=25)
            throw new InvalidOperationException("Crystal mine safety is restricted to Level 25.");
        var material=AssetDatabase.LoadAssetAtPath<Material>(Art+"OpaqueMiddleScenery.mat");
        if(!material)
        {
            material=new Material(Shader.Find("RR/CrystalMineOpaqueScenery"));
            AssetDatabase.CreateAsset(material,Art+"OpaqueMiddleScenery.mat");
        }
        foreach(var layer in Object.FindObjectsByType<RRCustomParallax>(FindObjectsSortMode.None))
            if(layer.sprite && layer.sprite.name.StartsWith("NearCavern"))
            {layer.tint=Color.white;layer.material=material;}
        Physics2D.SyncTransforms();
        int count=0;
        var report="Opaque white-tinted cutout middle scenery. Immediate contact recovery (0.18 s cue), no lava immersion delay.\n";
        foreach(var water in Object.FindObjectsByType<RRWaterVolume>(FindObjectsSortMode.None))
        {
            var hazard=water.GetComponent<RRCrystalHazard>();
            if(!hazard)continue;
            water.enabled=false;
            hazard.useOriginalLavaRecovery=false;
            var polygon=water.GetComponent<PolygonCollider2D>();
            float originalTop=polygon.bounds.max.y;
            float tip=water.surfaceY+.48f;
            for(int path=0;path<polygon.pathCount;path++)
            {
                var points=polygon.GetPath(path);
                for(int i=0;i<points.Length;i++)
                {
                    Vector3 world=polygon.transform.TransformPoint(points[i]+polygon.offset);
                    if(world.y>=originalTop-.01f)
                    {
                        world.y=tip;
                        points[i]=(Vector2)polygon.transform.InverseTransformPoint(world)-polygon.offset;
                    }
                }
                polygon.SetPath(path,points);
            }
            report+=$"Pit {++count}: bounds {polygon.bounds}; surfaceY {water.surfaceY}; lethal tips {tip}\n";
        }
        player.waterVolumes=Array.Empty<RRWaterVolume>();
        var bridge=Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None)
            .FirstOrDefault(s=>s.name=="SuspendedBridge");
        if(bridge)
        {
            var old=bridge.GetComponent<EdgeCollider2D>();
            Vector2 a=bridge.transform.TransformPoint(old.points[0]);
            Vector2 b=bridge.transform.TransformPoint(old.points[1]);
            float gap=Mathf.Clamp((b.x-a.x)*.26f,1.6f,3.2f);
            float centre=(a.x+b.x)*.5f;
            float fraction=(centre-gap*.5f-a.x)/(b.x-a.x);
            MakeBridgeHalf(bridge,a,new Vector2(centre-gap*.5f,a.y),0,fraction,"Left");
            MakeBridgeHalf(bridge,new Vector2(centre+gap*.5f,b.y),b,1-fraction,fraction,"Right");
            Object.DestroyImmediate(bridge.gameObject);
            report+=$"Bridge kept as two bank decks; visible and physical central gap {gap:F2} at x {centre:F2}, deck y {a.y:F2}.\n";
        }
        File.WriteAllText("Diagnostics/CrystalMine/LethalDiamondBuild.txt",report);
    }
    static void MakeBridgeHalf(SpriteRenderer original,Vector2 a,Vector2 b,float start,float fraction,string side)
    {
        var source=original.sprite;
        var rect=source.rect;
        rect.x+=rect.width*start;rect.width*=fraction;
        string path=Art+"SuspendedBridge"+side+"Cut.asset";
        var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if(!sprite)
        {
            sprite=Sprite.Create(source.texture,rect,Vector2.one*.5f,source.pixelsPerUnit,0,SpriteMeshType.FullRect);
            AssetDatabase.CreateAsset(sprite,path);
        }
        var renderer=new GameObject("Suspended bridge "+side+" bank").AddComponent<SpriteRenderer>();
        renderer.sprite=sprite;renderer.sortingOrder=original.sortingOrder;
        renderer.transform.localScale=original.transform.lossyScale;
        float centrePixels=source.rect.width*(start+fraction*.5f)-source.pivot.x;
        renderer.transform.position=original.transform.TransformPoint(new Vector3(centrePixels/source.pixelsPerUnit,0,0));
        var edge=renderer.gameObject.AddComponent<EdgeCollider2D>();
        edge.points=new[]{(Vector2)renderer.transform.InverseTransformPoint(a),(Vector2)renderer.transform.InverseTransformPoint(b)};
    }
}
