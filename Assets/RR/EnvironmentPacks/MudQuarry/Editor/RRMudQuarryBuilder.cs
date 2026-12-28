using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class RRMudQuarryBuilder
{
    public const string Root="Assets/RR/EnvironmentPacks/MudQuarry";
    public const string ScenePath="Assets/RR/Scenes/Custom/Level19_CanyonGateway.unity";
    [Serializable] class Profiles{public Profile[] items;}
    [Serializable] class Profile{public string name;public float aspect;public Point[] points;}
    [Serializable] class Point{public float u,v;}
    class Piece{public string name;public float x,y,width;public bool flip;public Vector2[] road;}
    static readonly List<Piece> pieces=new();
    static readonly List<RRRedCanyonCourse.Gap> gaps=new();
    static readonly List<RRCustomTrackData.Knot> knots=new();
    static readonly List<RRCustomTrackData.Puddle> wetZones=new();
    static Profiles profiles;
    static float cursor,ground;
    static double next;
    static RRMudQuarryBuilder()=>EditorApplication.update+=Poll;
    static void Poll()
    {
        if(EditorApplication.isCompiling||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.timeSinceStartup<next)return;
        next=EditorApplication.timeSinceStartup+1;
        const string job="Diagnostics/MudQuarry/build.request";
        if(!File.Exists(job))return;
        try
        {
            string request=File.ReadAllText(job).Trim();
            if(SessionState.GetString("MudQuarry.Refreshed","")!=request)
            {SessionState.SetString("MudQuarry.Refreshed",request);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);return;}
            File.Delete(job);Build();File.WriteAllText("Diagnostics/MudQuarry/BuildStatus.txt","Completed "+request);
        }
        catch(Exception ex){File.WriteAllText("Diagnostics/MudQuarry/BuildStatus.txt",ex.ToString());Debug.LogException(ex);}
    }
    [MenuItem("Renegade Racing/Mud Quarry/Build ONLY Level 19")]
    public static void Build()
    {
        RRMudQuarryLevel01.Build();
    }
    public static void BuildLegacyLayout()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Exit Play Mode and save the active scene first.");
        Import();Layout();
        var data=new RRCustomTrackData
        {
            level_number=19,level_id="Level19_CanyonGateway",display_name="Mud Quarry Rally",biome="mud_quarry",difficulty="medium",
            target_scene=ScenePath,terrain=new RRCustomTrackData.Terrain{knots=knots.ToArray(),track_length_meters_approx=cursor},
            start=new RRCustomTrackData.Position{x=5.8f},finish=new RRCustomTrackData.Position{x=cursor-6},
            checkpoints=new[]{new RRCustomTrackData.Position{x=70},new RRCustomTrackData.Position{x=126},new RRCustomTrackData.Position{x=180}},
            coins=Enumerable.Range(0,Mathf.FloorToInt((cursor-18)/5)).Select(i=>new RRCustomTrackData.Coin{x=16+i*5,height_above_ground_m_proposed=1.3f}).ToArray(),
            puddles=wetZones.ToArray()
        };
        string json=Root+"/Data/Level19_MudQuarry.json";File.WriteAllText(json,JsonUtility.ToJson(data,true));AssetDatabase.ImportAsset(json);
        var scene=EditorSceneManager.OpenScene(ScenePath);
        var player=Object.FindAnyObjectByType<RRVehicleController>();var hud=Object.FindAnyObjectByType<RRCameraAndHUD>();
        var controls=Object.FindAnyObjectByType<RRMobileControls>();var track=Object.FindAnyObjectByType<RRCustomTrack>();
        var course=Object.FindAnyObjectByType<RRRedCanyonCourse>();
        var rivals=Object.FindObjectsByType<RRRedCanyonRival>(FindObjectsSortMode.None).OrderBy(x=>x.name).ToArray();
        var cone=Object.FindObjectsByType<RRTrafficCone>(FindObjectsSortMode.None).First();cone.transform.SetParent(null,true);
        var keep=new HashSet<GameObject>(new[]{player.transform.root.gameObject,hud.transform.root.gameObject,controls.transform.root.gameObject,track.transform.root.gameObject,cone.gameObject});
        foreach(var r in rivals)keep.Add(r.transform.root.gameObject);
        foreach(var go in scene.GetRootGameObjects())if(!keep.Contains(go))Object.DestroyImmediate(go);
        foreach(Transform c in hud.transform.Cast<Transform>().ToArray())if(c.GetComponent<Renderer>())Object.DestroyImmediate(c.gameObject);
        foreach(var old in track.GetComponents<Component>())if(old is not Transform && old is not RRCustomTrack && old is not RRRedCanyonCourse)Object.DestroyImmediate(old);
        track.design=AssetDatabase.LoadAssetAtPath<TextAsset>(json);track.player=player;track.hud=hud;track.checkpointXs=data.checkpoints.Select(x=>x.x).ToArray();
        course.gaps=gaps.ToArray();course.gapFrom=course.gapTo=-1;course.bridgeFrom=bridgeStart;course.bridgeTo=bridgeEnd;
        course.stunts=gaps.Select((g,i)=>new RRRedCanyonCourse.StuntArea{id="quarry-jump-"+i,kind=i==1?"frontflip":"backflip",launch_x=g.start,landing_start=g.end,landing_end=g.end+8}).ToArray();
        Func<float,float> h=x=>RRCustomTrack.Evaluate(data.terrain.knots,x);
        player.transform.position+=(Vector3)(new Vector2(data.start.x,h(data.start.x)+.65f)-player.body.position);
        player.levelBottom=data.terrain.knots.Min(k=>k.y)-18;player.waterVolumes=Array.Empty<RRWaterVolume>();
        hud.levelIndex=19;hud.levelName=data.display_name;hud.coinTotal=data.coins.Length;hud.minimapLength=data.finish.x-data.start.x;
        hud.positionMissionTarget=3;hud.flipMissionTarget=2;hud.missionType="frontFlips";hud.missionLabel="FRONT FLIPS";
        var camera=hud.GetComponent<Camera>();camera.backgroundColor=new Color(.30f,.65f,.90f);
        camera.transform.position=new Vector3(data.start.x,h(data.start.x)+1,-10);
        var terrain=new GameObject("Mud Quarry — gameplay foreground (world coordinates)");
        var physics=AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(Root+"/Generated/MudRoad.physicsMaterial2D");
        if(!physics){physics=new PhysicsMaterial2D("Mud quarry road"){friction=.8f,bounciness=0};AssetDatabase.CreateAsset(physics,Root+"/Generated/MudRoad.physicsMaterial2D");}
        for(int i=0;i<pieces.Count;i++)
        {
            var piece=pieces[i];var art=Sprite("Terrain/"+piece.name);
            var r=Place(art,new Vector2(piece.x+piece.width*.5f,piece.y+piece.width*art.rect.height/art.rect.width*.5f),piece.width,0,"Track "+i+" "+piece.name);
            r.flipX=piece.flip;r.transform.SetParent(terrain.transform,true);
            var edge=r.gameObject.AddComponent<EdgeCollider2D>();edge.sharedMaterial=physics;edge.edgeRadius=.015f;
            edge.points=piece.road.Select(p=>(Vector2)r.transform.InverseTransformPoint(p)).ToArray();
        }
        foreach(var piece in pieces.Skip(1))
        {
            float x=piece.road[0].x;
            if(gaps.Any(g=>Mathf.Abs(g.end-x)<.1f))continue;
            Place(Sprite("Decorations/15_Grey_Rock_Cluster"),new Vector2(x,h(x)-.7f),1.8f,2,"Natural rock seam dressing");
        }
        // A vertical start barrier, hidden behind the authored watchtower, is collision only.
        var wall=new GameObject("Original-style start wall").AddComponent<EdgeCollider2D>();wall.points=new[]{new Vector2(.2f,h(.2f)-1),new Vector2(.2f,h(.2f)+5)};wall.sharedMaterial=physics;
        Depth(camera,"01_Sky_Clouds_and_Snowy_Mountains",.045f,42,0,-120,0,0);
        Depth(camera,"02_Forest_Waterfalls_Cutout",.14f,36,-.8f,-100,0,0);
        Depth(camera,"03_Quarry_Industry_Cutout",.32f,28,-2.1f,-80,0,0);
        Dress(h,cursor,player);
        Flags(data.start.x-2,h(data.start.x),"Start");Flags(data.finish.x,h(data.finish.x),"Finish");
        for(int i=0;i<data.checkpoints.Length;i++)
        {
            float x=data.checkpoints[i].x;var sensor=Sensor("Original checkpoint "+i,x,h(x));var cp=sensor.AddComponent<RRCheckpoint>();cp.player=player;cp.position=new Vector2(x,h(x)+.65f);cp.angle=Angle(h,x);
            var observer=sensor.AddComponent<RRRedCanyonGateObserver>();observer.course=course;observer.checkpoint=i;
        }
        var finish=Sensor("Original finish",data.finish.x,h(data.finish.x));var gate=finish.AddComponent<RRFinishTrigger>();gate.player=player;gate.hud=hud;
        finish.AddComponent<RRRedCanyonGateObserver>().course=course;
        foreach(var c in data.coins)
        {
            var obj=new GameObject("Original coin");obj.transform.position=new Vector2(c.x,h(c.x)+c.height_above_ground_m_proposed);obj.AddComponent<SpriteRenderer>().sortingOrder=85;
            var trigger=obj.AddComponent<CircleCollider2D>();trigger.isTrigger=true;trigger.radius=.3f;obj.AddComponent<RRCoin>().useAuthoredSize=true;
        }
        foreach(float x in new[]{32f,73f,116f,174f})
        {
            var prop=Object.Instantiate(cone.gameObject);prop.name="Quarry barrel — original prop contact";var c=prop.GetComponent<RRTrafficCone>();c.player=player;c.hud=hud;
            prop.transform.localScale=Vector3.one;
            prop.transform.SetPositionAndRotation(new Vector3(x,h(x)+.24f),Quaternion.identity);
            foreach(var old in prop.GetComponentsInChildren<SpriteRenderer>())old.enabled=false;
            var r=new GameObject("Supplied quarry barrel artwork").AddComponent<SpriteRenderer>();r.transform.SetParent(prop.transform,false);
            r.sprite=Sprite("Decorations/13_Rusty_Oil_Barrels");r.sortingOrder=55;
            r.transform.localScale=Vector3.one*(.62f/r.sprite.bounds.size.x);
            c.solid.points=new[]{new Vector2(-.28f,-.23f),new Vector2(.28f,-.23f),new Vector2(.28f,.23f),new Vector2(-.28f,.23f)};
            foreach(var trigger in prop.GetComponentsInChildren<Collider2D>().Where(t=>t.isTrigger))
            {
                trigger.offset=Vector2.zero;
                if(trigger is CircleCollider2D circle)circle.radius=.38f;
                if(trigger is BoxCollider2D box)box.size=new Vector2(.65f,.55f);
                if(trigger is PolygonCollider2D polygon)polygon.points=c.solid.points;
            }
        }
        Object.DestroyImmediate(cone.gameObject);
        for(int i=0;i<rivals.Length;i++)
        {
            var r=rivals[i];r.course=course;r.gridX=8.3f+i*2.05f;r.cruiseSpeed=6.2f+i*.20f;r.startDelay=player.startDelay+i*.13f;
            r.transform.position=new Vector2(r.gridX,h(r.gridX)+.5f);
            int lowest=r.GetComponentsInChildren<SpriteRenderer>().Min(sr=>sr.sortingOrder);
            foreach(var sr in r.GetComponentsInChildren<SpriteRenderer>())sr.sortingOrder=sr.sortingOrder-lowest+60+i;
        }
        int playerLowest=player.GetComponentsInChildren<SpriteRenderer>().Min(sr=>sr.sortingOrder);
        foreach(var sr in player.GetComponentsInChildren<SpriteRenderer>())sr.sortingOrder=sr.sortingOrder-playerLowest+75;
        var fx=player.GetComponent<RRVehicleEffects>();fx.asphaltDust=false;
        var main=fx.grass.main;main.startColor=new Color(.31f,.13f,.055f);main.startSize=new ParticleSystem.MinMaxCurve(.05f,.11f);
        var mud=Material("MudDroplets",Shader.Find("Sprites/Default"));mud.mainTexture=Sprite("Effects/17_Mud_Splash").texture;
        EditorUtility.SetDirty(mud);
        fx.grass.GetComponent<ParticleSystemRenderer>().sharedMaterial=mud;
        for(int i=0;i<data.puddles.Length;i++)
        {
            var zone=data.puddles[i];float x=(zone.from_x+zone.to_x)*.5f;
            var puddleArt=Sprite("Effects/16_Reflective_Mud_Puddle");float width=zone.to_x-zone.from_x;
            float puddleHeight=width*puddleArt.rect.height/puddleArt.rect.width;
            var puddle=Place(puddleArt,new Vector2(x,h(x)-puddleHeight*.45f),width,12,"Reflective muddy puddle "+i);
            var splash=puddle.gameObject.AddComponent<RRMudQuarrySplash>();splash.player=player;splash.splash=Sprite("Effects/17_Mud_Splash");splash.fromX=zone.from_x;splash.toX=zone.to_x;splash.surfaceY=h(x);
        }
        RRMudQuarryFoundations.Apply();
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene,ScenePath);AssetDatabase.SaveAssets();
        File.WriteAllText("Diagnostics/MudQuarry/Layout.txt",$"Scene {ScenePath}\nLength {cursor:F2}; finish {data.finish.x:F2}; terrain pieces {pieces.Count}; jumps {gaps.Count}; bridge {bridgeStart:F2}–{bridgeEnd:F2}; original rivals {rivals.Length}; coins {data.coins.Length}\n"+string.Join("\n",gaps.Select(g=>$"Gap {g.start:F2}–{g.end:F2}")));
    }
    static float bridgeStart,bridgeEnd;
    static void Layout()
    {
        profiles=JsonUtility.FromJson<Profiles>(File.ReadAllText(Root+"/Data/SurfaceProfiles.json"));pieces.Clear();knots.Clear();gaps.Clear();wetZones.Clear();cursor=ground=0;
        wetZones.Add(new RRCustomTrackData.Puddle{from_x=13,to_x=18});
        Add("01_Muddy_Straight",7);Add("01_Muddy_Straight",7);Add("01_Muddy_Straight",7);
        Add("02_Muddy_Uphill",9);Add("02_Muddy_Uphill",9,true);Add("03_Muddy_Valley",11);Add("01_Muddy_Straight",9);
        Add("05_Jump_Takeoff_Ramp",9);Gap(1.8f,.35f);Add("06_Jump_Landing_Ramp",10);
        wetZones.Add(new RRCustomTrackData.Puddle{from_x=cursor+2,to_x=cursor+7});Add("01_Muddy_Straight",10);
        Add("02_Muddy_Uphill",10);Add("02_Muddy_Uphill",10,true);
        bridgeStart=cursor;Add("07_Wooden_Stone_Arch_Bridge",12);bridgeEnd=cursor;
        Add("03_Muddy_Valley",11);Add("04_Steep_Uphill",10);Add("01_Muddy_Straight",6.5f);Add("05_Jump_Takeoff_Ramp",12);Gap(2.8f,2.8f);Add("06_Jump_Landing_Ramp",12);
        wetZones.Add(new RRCustomTrackData.Puddle{from_x=cursor+2,to_x=cursor+7});Add("01_Muddy_Straight",10);Add("05_Jump_Takeoff_Ramp",10);Gap(2.3f,.55f);Add("06_Jump_Landing_Ramp",11);
        Add("03_Muddy_Valley",11);Add("01_Muddy_Straight",8);Add("01_Muddy_Straight",8);Add("01_Muddy_Straight",8);
    }
    static void Gap(float width,float drop)
    {gaps.Add(new RRRedCanyonCourse.Gap{start=cursor,end=cursor+width});cursor+=width;ground-=drop;}
    static void Add(string name,float width,bool flip=false)
    {
        Profile profile=profiles.items.FirstOrDefault(x=>x.name==name);
        if(profile==null)
        {
            // Authored bridge road centreline, below its railings, in source image proportions.
            profile=new Profile{name=name,aspect=784f/2260,points=Enumerable.Range(0,61).Select(i=>new Point{u=.02f+i*.96f/60,v=.20f+.055f*Mathf.Sin(Mathf.PI*i/60)}).ToArray()};
        }
        var p=flip?profile.points.Reverse().Select(a=>new Point{u=1-a.u,v=a.v}).ToArray():profile.points;
        float left=cursor-width*p[0].u,bottom=ground-width*p[0].v;
        var road=p.Select(a=>new Vector2(left+width*a.u,bottom+width*a.v)).ToArray();
        for(int i=0;i<road.Length;i++)
        {if(knots.Count>0&&road[i].x<=knots[^1].x+.001f)continue;knots.Add(new RRCustomTrackData.Knot{x=road[i].x,y=road[i].y});}
        pieces.Add(new Piece{name=name,x=left,y=bottom,width=width,flip=flip,road=road});cursor=road[^1].x;ground=road[^1].y;
    }
    static void Import()
    {
        Directory.CreateDirectory(Root+"/Generated");AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach(var file in Directory.GetFiles(Root+"/Art","*.png",SearchOption.AllDirectories))
        {
            var path=file.Replace('\\','/');var imp=(TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType=TextureImporterType.Sprite;imp.spriteImportMode=SpriteImportMode.Single;imp.spritePixelsPerUnit=100;imp.alphaIsTransparency=true;
            imp.mipmapEnabled=false;imp.textureCompression=TextureImporterCompression.Uncompressed;imp.maxTextureSize=path.Contains("Backgrounds")?8192:4096;
            imp.filterMode=FilterMode.Bilinear;imp.wrapMode=TextureWrapMode.Clamp;imp.SaveAndReimport();
            var android=imp.GetPlatformTextureSettings("Android");android.name="Android";android.overridden=true;android.maxTextureSize=4096;
            android.format=TextureImporterFormat.ASTC_6x6;android.compressionQuality=100;imp.SetPlatformTextureSettings(android);imp.SaveAndReimport();
        }
    }
    static Sprite Sprite(string name)
    {
        string category=name.StartsWith("07_")?"Structures/":"";
        var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/"+category+name+".png");
        if(!sprite&&name.StartsWith("Terrain/07_"))sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/Structures/07_Wooden_Stone_Arch_Bridge.png");
        if(!sprite)throw new FileNotFoundException(name);return sprite;
    }
    static SpriteRenderer Place(Sprite art,Vector2 centre,float width,int order,string name)
    {
        var r=new GameObject(name).AddComponent<SpriteRenderer>();r.sprite=art;r.sortingOrder=order;r.transform.position=centre;
        r.transform.localScale=Vector3.one*(width/(art.rect.width/art.pixelsPerUnit));return r;
    }
    static Material Material(string name,Shader shader)
    {
        string path=Root+"/Generated/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(shader);AssetDatabase.CreateAsset(m,path);}return m;
    }
    static void Depth(Camera camera,string name,float factor,float width,float y,int order,float white,float sky)
    {
        var layer=new GameObject(name+" — parallax").AddComponent<RRMudQuarryDepth>();layer.view=camera;layer.art=Sprite("Backgrounds/"+name);
        layer.factor=factor;layer.width=width;layer.centreY=y;layer.order=order;layer.material=Material(name,Shader.Find("RR/MudQuarryDepth"));
        layer.material.SetFloat("_RemoveWhite",white);layer.material.SetFloat("_RemoveSky",sky);EditorUtility.SetDirty(layer.material);
    }
    static float Angle(Func<float,float> h,float x)=>Mathf.Atan2(h(x+.1f)-h(x-.1f),.2f)*Mathf.Rad2Deg;
    static void Dress(Func<float,float> h,float length,RRVehicleController player)
    {
        foreach(float x in new[]{3f,57f,118f,184f,length-6})GroundProp("Structures/09_Wooden_Watchtower",x,h,2.2f,-10);
        foreach(float x in new[]{22f,72f,bridgeStart-1,bridgeEnd+1,145f,175f,length-10})GroundProp("Structures/10_Race_Floodlight_Tower",x,h,1.4f,-5);
        foreach(float x in new[]{14f,94f,165f})GroundProp("Structures/08_Lantern_Mine_Tunnel",x,h,5f,-20);
        for(float x=10;x<length-5;x+=22)GroundProp("Decorations/14_Quarry_Red_Banner",x,h,1.7f,-3);
        for(float x=24;x<length-5;x+=26)GroundProp("Decorations/11_Chevron_Race_Sign",x,h,1.2f,-2);
        for(float x=8;x<length;x+=14)
        {
            GroundProp("Decorations/15_Grey_Rock_Cluster",x,h,2.1f,-4,-.65f);
            GroundProp("Decorations/12_Offroad_Tire_Stack",x+2.7f,h,.8f,-3,-.2f);
        }
    }
    static void GroundProp(string name,float x,Func<float,float> h,float width,int order,float offset=0)
    {
        var sprite=Sprite(name);float height=width*sprite.rect.height/sprite.rect.width;
        Place(sprite,new Vector2(x,h(x)+height*.5f+offset),width,order,name);
    }
    static void Flags(float x,float y,string name)
    {
        Place(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/RR/Art/Scenery/flagPole.png"),new Vector2(x+.32f,y+1.28f),.09f,40,name+" pole");
        Place(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/RR/Art/Scenery/checkeredFlag.png"),new Vector2(x,y+2.20f),.64f,41,name+" checkered flag");
    }
    static GameObject Sensor(string name,float x,float y)
    {var go=new GameObject(name);go.transform.position=new Vector2(x,y+3);var c=go.AddComponent<BoxCollider2D>();c.isTrigger=true;c.size=new Vector2(.7f,22);return go;}
}
