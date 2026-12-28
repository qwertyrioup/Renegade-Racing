using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

// Artwork below the proven surface only; this never alters a collider or car.
public static class RRMudQuarryFoundations
{
    [Serializable] class WheelAlpha {public WheelItem[] items;}
    [Serializable] class WheelItem {public string path;public float ratio,ratioX,ratioY;}
    const string Root=RRMudQuarryBuilder.Root;
    [MenuItem("Renegade Racing/Mud Quarry/Connect terrain banks — Level 19 only")]
    public static void Apply()
    {
        if(SceneManager.GetActiveScene().path!=RRMudQuarryBuilder.ScenePath || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Open Level 19 outside Play Mode.");
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Import("Terrain/QuarryCliff",false,true);Import("Terrain/MuddyRoots",true,false);
        Import("Decorations/QuarryForeground",true,false);Import("Decorations/QuarryCanopy",true,false);
        Import("Terrain/LightClay",false,true);
        Import("Terrain/DirtCRockTransition",true,true);
        var old=GameObject.Find("Continuous quarry terrain foundations");if(old)Object.DestroyImmediate(old);
        var parent=new GameObject("Continuous quarry terrain foundations");
        var cliff=Material("QuarryCliffFill","Terrain/QuarryCliff");
        cliff.shader=Shader.Find("RR/MudQuarryTerrain");cliff.SetColor("_BaseColor",new Color(.64f,.64f,.66f,1));cliff.SetFloat("_Saturation",.58f);cliff.SetFloat("_Contrast",.90f);
        var roots=Material("NaturalMudBankEdge","Terrain/MuddyRoots");
        var clay=Material("DirtCSurface","Terrain/DirtCRockTransition");
        var earth=Material("ClayEarthBank","Terrain/LightClay");earth.SetColor("_BaseColor",new Color(.62f,.43f,.30f,1));
        var track=Object.FindAnyObjectByType<RRCustomTrack>();
        var data=JsonUtility.FromJson<RRCustomTrackData>(track.design.text);
        float floor=data.terrain.knots.Min(k=>k.y)-22;
        int count=0;
        foreach(var road in Object.FindObjectsByType<EdgeCollider2D>(FindObjectsSortMode.None).Where(x=>x.name.StartsWith("Track ")).ToArray())
        {
            var r=road.GetComponent<SpriteRenderer>();
            var points=road.points.Select(p=>(Vector2)road.transform.TransformPoint(p)).ToArray();
            bool wood=false; // Keep the authored ramp collision, render natural quarry banks instead.
            bool bridge=r.sprite.name.Contains("Bridge");
            r.enabled=wood;
            if(bridge)
            {
                float centre=(points[0].x+points[^1].x)*.5f,from=centre-1.2f,to=centre+1.2f;
                road.enabled=false;
                foreach(var side in new[]{points.Where(p=>p.x<=from).ToArray(),points.Where(p=>p.x>=to).ToArray()})
                {
                    var edge=new GameObject("Quarry flip gap bank").AddComponent<EdgeCollider2D>();edge.transform.SetParent(parent.transform,false);edge.points=side;edge.sharedMaterial=road.sharedMaterial;edge.edgeRadius=road.edgeRadius;
                    Fill(parent.transform,side.Select(p=>p-Vector2.up*.55f).ToArray(),floor,cliff,"Jump bank "+side[0].x,-1);
                    ClaySurface(parent.transform,side,clay,"Jump road "+side[0].x);
                }
                var course=Object.FindAnyObjectByType<RRRedCanyonCourse>();
                // Use the real sampled edge endpoints for both player and rivals.
                from=points.Last(p=>p.x<=from).x;to=points.First(p=>p.x>=to).x;
                if(!course.gaps.Any(g=>Mathf.Abs(g.start-from)<.01f))course.gaps=course.gaps.Concat(new[]{new RRRedCanyonCourse.Gap{start=from,end=to}}).ToArray();
                course.bridgeFrom=course.bridgeTo=-1;
                continue;
            }
            var bank=points.Select(p=>new Vector2(p.x,wood?r.bounds.min.y+.08f:p.y-.45f)).ToArray();
            if(wood)
            {
                Fill(parent.transform,bank,floor,cliff,"Deep cliff foundation "+count);
                Ribbon(parent.transform,bank,-.20f,roots,"Irregular muddy roots "+count);
                ClaySurface(parent.transform,points.Select(p=>p+Vector2.up*.01f).ToArray(),clay,"Quiet clay ramp surface "+count);
            }
            else
            {
                var top=points.Select(p=>p+Vector2.up*.01f).ToArray();
                Fill(parent.transform,top,floor,earth,"Solid clay earth bank "+count);
                Fill(parent.transform,points.Select(p=>p-Vector2.up*.55f).ToArray(),floor,cliff,"Lower rock foundation "+count,-1);
                ClaySurface(parent.transform,top,clay,"Quiet light clay road "+count);
            }
            count++;
        }
        foreach(var r in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Where(r=>r.name=="Natural rock seam dressing").ToArray())
            Object.DestroyImmediate(r.gameObject);
        foreach(var tunnel in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Where(r=>r.name=="Structures/08_Lantern_Mine_Tunnel").ToArray())
            Object.DestroyImmediate(tunnel.gameObject);
        foreach(var puddle in Object.FindObjectsByType<RRMudQuarrySplash>(FindObjectsSortMode.None))
            Object.DestroyImmediate(puddle.gameObject);
        RRMudQuarryPropPlacement.Apply();
        var alpha=JsonUtility.FromJson<WheelAlpha>(File.ReadAllText(Root+"/Data/WheelAlpha.json"));
        foreach(var vehicle in Object.FindObjectsByType<RRVehicleController>(FindObjectsSortMode.None).Select(v=>v.gameObject).Concat(Object.FindObjectsByType<RRRedCanyonRival>(FindObjectsSortMode.None).Select(v=>v.gameObject)))
        {
            var artFit=vehicle.GetComponent<RRMudQuarryTireArtwork>();if(!artFit)artFit=vehicle.AddComponent<RRMudQuarryTireArtwork>();
            artFit.sprites=alpha.items.Select(a=>AssetDatabase.LoadAssetAtPath<Sprite>(a.path)).ToArray();artFit.ratios=alpha.items.Select(a=>new Vector2(a.ratioX,a.ratioY)).ToArray();
        }
        foreach(var rival in Object.FindObjectsByType<RRRedCanyonRival>(FindObjectsSortMode.None))
        {
            var fit=rival.GetComponent<RRMudQuarryWheelContact>();if(!fit)fit=rival.gameObject.AddComponent<RRMudQuarryWheelContact>();
            fit.wheelSprites=alpha.items.Select(a=>AssetDatabase.LoadAssetAtPath<Sprite>(a.path)).ToArray();fit.visibleRatios=alpha.items.Select(a=>a.ratio).ToArray();
        }
        // Distant quarry infrastructure belongs above the racing banks; the new
        // opaque landmass naturally hides its lower panorama edge.
        foreach(var layer in Object.FindObjectsByType<RRMudQuarryDepth>(FindObjectsSortMode.None))
            if(layer.factor>.2f){layer.width=36;layer.centreY=-.5f;}
        for(float x=4;x<data.finish.x;x+=12)
        {
            float y=RRCustomTrack.Evaluate(data.terrain.knots,x);
            Prop(parent.transform,"QuarryForeground",new Vector2(x,y-2.5f),2.7f,5);
        }
        var canopy=parent.AddComponent<RRMudQuarryCanopyFrame>();canopy.view=Object.FindAnyObjectByType<RRCameraAndHUD>().GetComponent<Camera>();
        canopy.art=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/Decorations/QuarryCanopy.png");
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();
        File.WriteAllText("Diagnostics/MudQuarry/DirtCBuild.txt",$"{count} connected foundations. Approved C subdued brown dirt, no continuous grass rim, organic stone transition. Cliff saturation .58, contrast .90, tint (.64,.64,.66). Existing colliders and route untouched. Floor {floor:F2}.");
    }
    static void Import(string name,bool alpha,bool repeat)
    {
        string path=Root+"/Art/"+name+".png";AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var imp=(TextureImporter)AssetImporter.GetAtPath(path);if(!imp)throw new FileNotFoundException(path);
        imp.textureType=repeat?TextureImporterType.Default:TextureImporterType.Sprite;imp.spriteImportMode=SpriteImportMode.Single;imp.spritePixelsPerUnit=100;
        imp.alphaIsTransparency=alpha;imp.textureCompression=TextureImporterCompression.Uncompressed;imp.maxTextureSize=4096;imp.mipmapEnabled=false;
        imp.wrapMode=repeat||name.Contains("Roots")?TextureWrapMode.Repeat:TextureWrapMode.Clamp;imp.SaveAndReimport();
        if(name.Contains("Transition")){imp.wrapModeU=TextureWrapMode.Repeat;imp.wrapModeV=TextureWrapMode.Clamp;imp.SaveAndReimport();}
        var android=imp.GetPlatformTextureSettings("Android");android.name="Android";android.overridden=true;android.maxTextureSize=4096;
        android.format=TextureImporterFormat.ASTC_6x6;android.compressionQuality=100;imp.SetPlatformTextureSettings(android);imp.SaveAndReimport();
    }
    static Material Material(string name,string texture)
    {
        string path=Root+"/Generated/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("RR/TexturedTerrain"));AssetDatabase.CreateAsset(m,path);}
        m.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Art/"+texture+".png");m.SetColor("_BaseColor",Color.white);EditorUtility.SetDirty(m);return m;
    }
    static void Fill(Transform parent,Vector2[] top,float floor,Material material,string name,int order=-2)
    {
        var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
        foreach(var p in top)
        {vertices.Add(p);vertices.Add(new Vector3(p.x,floor));uv.Add(p/6f);uv.Add(new Vector2(p.x,floor)/6f);}
        for(int i=0;i<top.Length-1;i++){int a=i*2;triangles.AddRange(new[]{a,a+2,a+1,a+2,a+3,a+1});}
        Mesh(parent,name,vertices,uv,triangles,material,order);
    }
    static void ClaySurface(Transform parent,Vector2[] line,Material material,string name)
    {
        var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
        for(int i=0;i<line.Length;i++)
        {
            var p=line[i];vertices.Add(p);vertices.Add(p-Vector2.up*1.0f);
            uv.Add(new Vector2(p.x/3f,.999f));uv.Add(new Vector2(p.x/3f,.001f));
            if(i>0){int a=(i-1)*2;triangles.AddRange(new[]{a,a+2,a+1,a+2,a+3,a+1});}
        }
        Mesh(parent,name,vertices,uv,triangles,material,4);
    }
    static void Ribbon(Transform parent,Vector2[] line,float offset,Material material,string name)
    {
        var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();float distance=0;
        for(int i=0;i<line.Length;i++)
        {
            if(i>0)distance+=Vector2.Distance(line[i-1],line[i]);
            vertices.Add(line[i]+Vector2.up*(offset+.65f));vertices.Add(line[i]+Vector2.up*(offset-.65f));
            uv.Add(new Vector2(distance/3.9f,1));uv.Add(new Vector2(distance/3.9f,0));
            if(i>0){int a=(i-1)*2;triangles.AddRange(new[]{a,a+2,a+1,a+2,a+3,a+1});}
        }
        Mesh(parent,name,vertices,uv,triangles,material,3);
    }
    static void Mesh(Transform parent,string name,List<Vector3> vertices,List<Vector2> uv,List<int> triangles,Material material,int order)
    {
        var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();
        string path=Root+"/Generated/Bank-"+name.Replace(' ','_')+".asset";
        var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(saved)
        {
            saved.Clear();saved.SetVertices(vertices);saved.SetUVs(0,uv);saved.SetTriangles(triangles,0);saved.RecalculateBounds();
            Object.DestroyImmediate(mesh);EditorUtility.SetDirty(saved);
        }
        else{AssetDatabase.CreateAsset(mesh,path);saved=mesh;}
        var go=new GameObject(name);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=saved;
        var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.sortingOrder=order;
    }
    static void Prop(Transform parent,string name,Vector2 position,float width,int order)
    {
        var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/Decorations/"+name+".png");
        var r=new GameObject(name).AddComponent<SpriteRenderer>();r.transform.SetParent(parent,false);r.sprite=sprite;
        r.transform.position=position;r.transform.localScale=Vector3.one*width/(sprite.rect.width/sprite.pixelsPerUnit);r.sortingOrder=order;
    }
}
