using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class RRCustomLevelsBuilder
{
    private const string Root="Assets/RR/EnvironmentPacks/";
    private static double next;
    static RRCustomLevelsBuilder() { EditorApplication.update+=Poll; }
    private static void Poll()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.timeSinceStartup<next)return;
        next=EditorApplication.timeSinceStartup+1;
        const string job="Diagnostics/custom-levels-build.job";
        if(!File.Exists(job))return;
        File.Delete(job);
        try { Build();File.WriteAllText("Diagnostics/custom-levels-build-status.txt","Completed six custom scenes"); }
        catch(Exception e) {File.WriteAllText("Diagnostics/custom-levels-build-status.txt",e.ToString());Debug.LogException(e);}
    }

    public static void Build()
    {
        // Retain the prototype source for history, but prevent its broad importer
        // from touching the now-protected Rainy Dirt scenes or replacing Red Canyon.
        throw new InvalidOperationException("The six-level prototype builder is retired. Use Renegade Racing > Red Canyon to build ONLY Levels 19-21. Levels 22-24 are protected.");
    }

    private static void ImportArt()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach(string path in Directory.GetFiles(Root,"*.png",SearchOption.AllDirectories))
        {
            var imp=AssetImporter.GetAtPath(path.Replace('\\','/')) as TextureImporter;
            if(!imp)continue;
            imp.textureType=TextureImporterType.Sprite;imp.spriteImportMode=SpriteImportMode.Single;
            imp.spritePixelsPerUnit=100;imp.alphaIsTransparency=true;imp.mipmapEnabled=false;
            imp.textureCompression=TextureImporterCompression.Uncompressed;imp.maxTextureSize=2048;
            imp.wrapMode=path.Contains("soil_repeat")?TextureWrapMode.Mirror:TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }
    }

    private static void BuildScene(string json,RRCustomTrackData d)
    {
        // Read the approved scene, then move ONLY independent vehicle/camera/control
        // instances to an empty scene. The source scene is closed WITHOUT saving.
        var source=EditorSceneManager.OpenScene("Assets/RR/Scenes/Level01.unity",OpenSceneMode.Single);
        var player=UnityEngine.Object.FindAnyObjectByType<RRVehicleController>();
        var hud=UnityEngine.Object.FindAnyObjectByType<RRCameraAndHUD>();
        var controls=UnityEngine.Object.FindAnyObjectByType<RRMobileControls>();
        var templates=UnityEngine.Object.FindObjectsByType<RRReplayGhost>(FindObjectsSortMode.None).OrderBy(g=>g.name).Take(6).ToArray();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        foreach(var root in new[]{player.transform.root.gameObject,hud.transform.root.gameObject,controls.transform.root.gameObject})
            SceneManager.MoveGameObjectToScene(root,scene);
        foreach(var ghost in templates)SceneManager.MoveGameObjectToScene(ghost.transform.root.gameObject,scene);
        EditorSceneManager.CloseScene(source,true);
        SceneManager.SetActiveScene(scene);
        string biome=d.biome=="desert"?"Desert":"RainyDirt", folder=Root+biome;
        Directory.CreateDirectory(folder+"/Generated");
        var track=new GameObject(d.display_name+" - custom source track").AddComponent<RRCustomTrack>();
        track.design=AssetDatabase.LoadAssetAtPath<TextAsset>(json.Replace('\\','/'));track.player=player;track.hud=hud;
        track.checkpointXs=d.checkpoints.Select(c=>c.x).ToArray();
        Func<float,float> height=x=>RRCustomTrack.Evaluate(d.terrain.knots,x);
        Vector2 shift=new Vector2(d.start.x,height(d.start.x)+.65f)-player.body.position;
        player.transform.position+=(Vector3)shift;
        player.levelBottom=d.terrain.knots.Min(k=>k.y)-18;
        player.waterVolumes=Array.Empty<RRWaterVolume>();player.trackCampaignStunts=true;player.startDelay=4.5f;
        hud.levelIndex=d.level_number;hud.levelName=d.display_name;hud.coinTotal=d.coins.Length;
        hud.missionType="frontFlips";hud.missionLabel="FRONT FLIPS";hud.boxMission=false;hud.backWheelieMission=false;
        hud.minimapLength=d.finish.x-d.start.x;hud.followTarget=player.body.transform;
        var camera=hud.GetComponent<Camera>();camera.transform.position=new Vector3(d.start.x,height(d.start.x)+1,-10);
        camera.backgroundColor=biome=="Desert" ? (d.level_number==21?new Color(.68f,.38f,.22f):new Color(.30f,.66f,.86f)):new Color(.16f,.20f,.23f);
        var effects=player.GetComponent<RRVehicleEffects>();effects.asphaltDust=true;
        var main=effects.grass.main;main.startColor=biome=="Desert"?new Color(.64f,.43f,.20f):new Color(.22f,.15f,.09f);
        main.startSize=new ParticleSystem.MinMaxCurve(.025f,.07f);
        BuildGround(d,height,folder);
        BuildBackground(d,camera,folder);
        for(int i=0;i<d.checkpoints.Length;i++)
        {
            float x=d.checkpoints[i].x;
            var gate=Gate("Checkpoint "+(i+1),x,height(x),track);gate.checkpoint=i;
            string marker=biome=="Desert"?"markers/start_flag":"markers/checkpoint";
            Place(folder,marker,new Vector2(x,height(x)+1),1.5f,12);
        }
        Gate("Finish",d.finish.x,height(d.finish.x),track);
        Place(folder,"markers/"+(biome=="Desert"?"start_flag":"slippery_warning"),new Vector2(d.start.x-2,height(d.start.x)+.8f),1.3f,12);
        foreach(var coin in d.coins)
        {
            var go=new GameObject("Coin - original spin and pickup");
            go.transform.position=new Vector2(coin.x,height(coin.x)+coin.height_above_ground_m_proposed);
            go.AddComponent<SpriteRenderer>().sortingOrder=70;
            var c=go.AddComponent<CircleCollider2D>();c.isTrigger=true;c.radius=.30f;
            go.AddComponent<RRCoin>().useAuthoredSize=true;
        }
        foreach(var deco in d.decorations)
        {
            string category=deco.asset_id.Contains("finish") || deco.asset_id=="checkpoint" || deco.asset_id=="slippery_warning"?"markers/":"props/";
            float size=deco.asset_id=="finish_banner"?3:deco.asset_id.Contains("fence")?2.1f:deco.asset_id.Contains("puddle")?2.4f:.9f;
            float x=deco.x;var sr=Place(folder,category+deco.asset_id,new Vector2(x,height(x)),size,14);
            sr.transform.position+=Vector3.up*sr.bounds.extents.y;
            if(deco.asset_id.Contains("barrel") || deco.asset_id.Contains("fence") || deco.asset_id.Contains("tires"))
            {
                var c=sr.gameObject.AddComponent<BoxCollider2D>();c.isTrigger=true;
                var prop=sr.gameObject.AddComponent<RRCustomProp>();prop.track=track;prop.breakable=deco.asset_id.Contains("barrel") || deco.asset_id.Contains("fence");
            }
        }
        // Add scene-local visual ruts, moss/grass and small rocks, never teeth in the collider.
        for(float x=17;x<d.finish.x;x+=9.5f)
        {
            string art=biome=="Desert"?(x%3<1?"props/rocks":"props/grass"):"props/wet_grass";
            var sr=Place(folder,art,new Vector2(x,height(x)-.02f),biome=="Desert"?.35f:.45f,62);
            sr.transform.position+=Vector3.up*sr.bounds.extents.y;
        }
        BuildWeather(d,track,camera,folder);
        for(int i=0;i<templates.Length;i++)
        {
            var old=templates[i];var rival=old.gameObject.AddComponent<RRCustomRival>();
            rival.track=track;rival.gridX=d.start.x+1.7f+i*1.3f;rival.cruiseSpeed=5.7f+i*.32f;
            rival.rearWheel=old.rearWheel;rival.frontWheel=old.frontWheel;rival.rearRadius=old.rearRadius;rival.frontRadius=old.frontRadius;
            rival.engineClip=old.engineClip;rival.engineRadius=old.engineRadius;rival.engineVolume=old.engineVolume;
            rival.startDelay=player.startDelay+.15f*i;
            rival.bodyWidthPixels=old.bodyWidthPixels;rival.bodyHeightPixels=old.bodyHeightPixels;
            UnityEngine.Object.DestroyImmediate(old);
            rival.name="Custom route opponent "+(i+1);
            foreach(var sr in rival.GetComponentsInChildren<SpriteRenderer>())sr.sortingOrder=20+i;
            rival.transform.position=new Vector2(rival.gridX,height(rival.gridX)+.6f);
        }
        EditorSceneManager.SaveScene(scene,d.target_scene);
    }

    private static RRCustomGate Gate(string name,float x,float y,RRCustomTrack track)
    {
        var obj=new GameObject(name);obj.transform.position=new Vector2(x,y+2);
        var col=obj.AddComponent<BoxCollider2D>();col.isTrigger=true;col.size=new Vector2(.6f,20);
        var gate=obj.AddComponent<RRCustomGate>();gate.track=track;return gate;
    }
    private static SpriteRenderer Place(string folder,string art,Vector2 point,float width,int order)
    {
        var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(folder+"/Art/"+art+".png");
        if(!sprite)throw new FileNotFoundException("Missing new environment art: "+folder+"/Art/"+art);
        var sr=new GameObject(art).AddComponent<SpriteRenderer>();sr.sprite=sprite;sr.sortingOrder=order;
        sr.transform.position=point;sr.transform.localScale=Vector3.one*(width/sprite.bounds.size.x);return sr;
    }
    private static void BuildGround(RRCustomTrackData d,Func<float,float> height,string folder)
    {
        int n=Mathf.CeilToInt(d.terrain.track_length_meters_approx/.25f)+1;
        var surface=new Vector2[n];var vertices=new Vector3[n*2];var uv=new Vector2[n*2];var tris=new int[(n-1)*6];
        float bottom=d.terrain.knots.Min(k=>k.y)-30;
        for(int i=0;i<n;i++)
        {
            float x=d.terrain.track_length_meters_approx*i/(n-1f),y=height(x);surface[i]=new Vector2(x,y);
            vertices[i*2]=surface[i];vertices[i*2+1]=new Vector3(x,bottom);
            uv[i*2]=new Vector2(x/2,y/2);uv[i*2+1]=new Vector2(x/2,bottom/2);
            if(i==n-1)continue;
            int t=i*6,v=i*2;tris[t]=v;tris[t+1]=v+2;tris[t+2]=v+1;tris[t+3]=v+1;tris[t+4]=v+2;tris[t+5]=v+3;
        }
        var mesh=new Mesh {vertices=vertices,uv=uv,triangles=tris};mesh.RecalculateBounds();mesh.RecalculateNormals();
        string path=folder+"/Generated/"+d.level_id+"-ground.asset";SaveAsset(mesh,path);
        var road=new GameObject("Terrain - ALL solid original road polygons");
        road.AddComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        var renderer=road.AddComponent<MeshRenderer>();renderer.sortingOrder=60;
        var material=new Material(Shader.Find("RR/TexturedTerrain"));material.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"/Art/terrain/soil_repeat.png");
        material.SetColor("_BaseColor",d.biome=="desert"?Color.white:new Color(.58f,.62f,.65f));
        string matPath=folder+"/Generated/"+d.level_id+"-ground.mat";SaveAsset(material,matPath);renderer.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(matPath);
        var collider=road.AddComponent<EdgeCollider2D>();collider.points=surface;
        // New scene-local material only; original road materials are never edited.
        var physics=new PhysicsMaterial2D("Custom ground") {friction=.8f,bounciness=0};
        string physicsPath=folder+"/Generated/"+d.level_id+"-ground.physicsMaterial2D";SaveAsset(physics,physicsPath);
        collider.sharedMaterial=AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(physicsPath);
        var line=road.AddComponent<LineRenderer>();line.positionCount=n;line.SetPositions(surface.Select(v=>(Vector3)v).ToArray());
        line.widthMultiplier=d.biome=="desert"?.08f:.12f;line.sortingOrder=61;
        line.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(matPath);
        line.textureMode=LineTextureMode.Tile;line.startColor=line.endColor=d.biome=="desert"?new Color(.95f,.77f,.42f):new Color(.18f,.23f,.10f);
    }
    private static void SaveAsset(UnityEngine.Object obj,string path)
    {
        var existing=AssetDatabase.LoadMainAssetAtPath(path);
        if(existing) {EditorUtility.CopySerialized(obj,existing);UnityEngine.Object.DestroyImmediate(obj);EditorUtility.SetDirty(existing);}
        else AssetDatabase.CreateAsset(obj,path);
    }
    private static void Layer(Camera camera,string path,float factor,float anchor,float width,float height,int order,Color tint)
    {
        var layer=new GameObject("Custom parallax "+Path.GetFileNameWithoutExtension(path)).AddComponent<RRCustomParallax>();
        layer.cameraToFollow=camera;layer.sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);layer.factor=factor;layer.verticalAnchor=anchor;
        layer.width=width;layer.height=height;layer.order=order;layer.tint=tint;
    }
    private static void BuildBackground(RRCustomTrackData d,Camera camera,string folder)
    {
        if(d.biome=="desert")
        {
            Color tint=d.level_number==20?new Color(.85f,.59f,.45f):d.level_number==21?new Color(1,.68f,.43f):Color.white;
            Layer(camera,folder+"/Art/backgrounds/cloud_bank_wide.png",.025f,2.5f,22,3,-90,new Color(1,1,1,.85f));
            Layer(camera,folder+"/Art/backgrounds/parallax_far_dune.png",.07f,-.6f,32,2.8f,-80,tint);
            Layer(camera,folder+"/Art/backgrounds/parallax_mid_dune.png",.15f,-1.2f,26,3,-70,tint);
            Layer(camera,folder+"/Art/backgrounds/parallax_near_dune.png",.28f,-2,24,3.4f,-60,tint);
        }
        else
        {
            Layer(camera,folder+"/Art/backgrounds_storm_hills_reference_strip.png",.06f,-.4f,35,6,-80,new Color(.7f,.75f,.8f,1));
            Layer(camera,folder+"/Art/weather/light_storm_cloud.png",.1f,2,13,4,-70,new Color(.7f,.75f,.8f,.8f));
            Layer(camera,folder+"/Art/weather/heavy_storm_cloud.png",.2f,3.1f,18,3.5f,-60,new Color(.7f,.75f,.8f,.75f));
        }
    }
    private static void BuildWeather(RRCustomTrackData d,RRCustomTrack track,Camera camera,string folder)
    {
        var weather=new GameObject("Custom atmosphere").AddComponent<RRCustomWeather>();weather.track=track;weather.rainy=d.biome!="desert";
        if(!weather.rainy)return;
        weather.splashArt=AssetDatabase.LoadAssetAtPath<Sprite>(folder+"/Art/weather/mud_splash.png");
        weather.rainNear=Rain(folder,"Near heavy rain",140*d.weather.storm_intensity,15,1.2f,82);
        weather.rainFar=Rain(folder,"Far rain",180*d.weather.storm_intensity,9,.7f,-40);
        foreach(var puddle in d.puddles)
            for(float x=puddle.from_x;x<puddle.to_x;x+=2)
                Place(folder,"props/muddy_puddle",new Vector2(x,RRCustomTrack.Evaluate(d.terrain.knots,x)+.02f),2.3f,63);
        var ambient=new GameObject("Custom rain ambience").AddComponent<AudioSource>();
        ambient.clip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RR/Audio/rain.mp3");ambient.loop=true;ambient.volume=.16f;
    }
    private static ParticleSystem Rain(string folder,string name,float rate,float speed,float size,int order)
    {
        var ps=new GameObject(name).AddComponent<ParticleSystem>();var m=ps.main;
        m.startLifetime=1.5f;m.startSpeed=0;m.startSize3D=true;m.startSizeX=.012f*size;m.startSizeY=.42f*size;
        m.maxParticles=500;m.simulationSpace=ParticleSystemSimulationSpace.World;m.startColor=new Color(.72f,.82f,.9f,.42f);
        var e=ps.emission;e.rateOverTime=rate;var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(35,1,1);
        var velocity=ps.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;velocity.x=-2;velocity.y=-speed;
        var r=ps.GetComponent<ParticleSystemRenderer>();r.sortingOrder=order;
        string matPath=folder+"/Generated/rain.mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if(!mat) {mat=new Material(Shader.Find("Sprites/Default"));AssetDatabase.CreateAsset(mat,matPath);}
        r.sharedMaterial=mat;return ps;
    }
}
