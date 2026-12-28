using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class RRThunderRidgeBuilder
{
    private const string Root="Assets/RR/EnvironmentPacks/ThunderRidge";
    private static readonly System.Collections.Generic.Dictionary<string,Vector2[]> Footprints=new();
    [Serializable] private class Extra {public float bridge_from,bridge_to,gap_from,gap_to;public float[] cones;public RRRedCanyonCourse.Gap[] gaps;public RRRedCanyonCourse.StuntArea[] stunts;}
    private static double next;
    static RRThunderRidgeBuilder()=>EditorApplication.update+=Poll;
    private static void Poll()
    {
        if(EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup<next)return;
        next=EditorApplication.timeSinceStartup+1;
        const string job="Diagnostics/thunder-ridge-build.job";
        if(!File.Exists(job))return;
        string request=File.ReadAllText(job).Trim();File.Delete(job);
        try
        {
            if(request=="open22")Open22();else if(request=="all")BuildAll();else if(request=="rockCleanup")RepairRockPlacement();else if(request=="desertPolish")PolishDesertSpray();else BuildOnly(int.Parse(request));
            File.WriteAllText("Diagnostics/thunder-ridge-build-status.txt","Completed "+request);
        }
        catch(Exception e){File.WriteAllText("Diagnostics/thunder-ridge-build-status.txt",e.ToString());Debug.LogException(e);}
    }
    [MenuItem("Renegade Racing/Thunder Ridge/Build ONLY Levels 22-24 (SAFE)")]
    public static void BuildAll(){for(int n=22;n<=24;n++)BuildOnly(n);}
    [MenuItem("Renegade Racing/Thunder Ridge/Open Level 22 - Thunder Ridge Intro")]
    public static void Open22()=>Open(22);
    [MenuItem("Renegade Racing/Thunder Ridge/Open Level 23 - Ridgebreaker Pass")]
    public static void Open23()=>Open(23);
    [MenuItem("Renegade Racing/Thunder Ridge/Open Level 24 - Storm Summit")]
    public static void Open24()=>Open(24);
    private static void Open(int number)
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Exit Play Mode and save/discard unsaved changes before opening a course.");
        EditorSceneManager.OpenScene(Directory.GetFiles("Assets/RR/Scenes/Custom",$"Level{number}_*.unity").Single().Replace('\\','/'));
    }
    [MenuItem("Renegade Racing/Thunder Ridge/Build Level 22 - Thunder Ridge Intro")]
    public static void Build22()=>BuildOnly(22);
    [MenuItem("Renegade Racing/Thunder Ridge/Build Level 23 - Ridgebreaker Pass")]
    public static void Build23()=>BuildOnly(23);
    [MenuItem("Renegade Racing/Thunder Ridge/Build Level 24 - Storm Summit")]
    public static void Build24()=>BuildOnly(24);

    public static void BuildOnly(int number)
    {
        if(number<22 || number>24)throw new InvalidOperationException("Thunder Ridge builder accepts ONLY 22, 23 and 24.");
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode first.");
        if(SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Save or discard your current unsaved scene first; the builder never saves a source scene.");
        string json=Directory.GetFiles(Root+"/Data",$"Level{number}_*.json").Single();
        var data=JsonUtility.FromJson<RRCustomTrackData>(File.ReadAllText(json));
        if(data.level_number!=number || data.target_scene!=$"Assets/RR/Scenes/Custom/{data.level_id}.unity" ||
            Path.GetFileName(data.level_id)!=data.level_id)throw new InvalidDataException("Unsafe custom scene destination.");
        Import();BuildScene(json,data,JsonUtility.FromJson<Extra>(File.ReadAllText(json)));
        var entries=EditorBuildSettings.scenes.Where(s=>!Enumerable.Range(22,3).Any(n=>s.path.StartsWith($"Assets/RR/Scenes/Custom/Level{n}_"))).ToList();
        foreach(int n in Enumerable.Range(22,3))
        {
            string[] scenes=Directory.GetFiles("Assets/RR/Scenes/Custom",$"Level{n}_*.unity");
            if(scenes.Length!=1)throw new InvalidOperationException("Expected one scene for custom level "+n);
            var entry=new EditorBuildSettingsScene(scenes[0].Replace('\\','/'),true);
            int before=entries.FindIndex(s=>Enumerable.Range(n+1,24-n).Any(l=>s.path.StartsWith($"Assets/RR/Scenes/Custom/Level{l}_")));
            if(before<0)entries.Add(entry);else entries.Insert(before,entry);
        }
        EditorBuildSettings.scenes=entries.ToArray();AssetDatabase.SaveAssets();
    }
    private static void Import()
    {
        Footprints.Clear();
        Directory.CreateDirectory(Root+"/Generated");AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach(string file in Directory.GetFiles(Root+"/Art","*.png",SearchOption.AllDirectories))
        {
            string path=file.Replace('\\','/');var imp=(TextureImporter)AssetImporter.GetAtPath(path);
            var settings=new TextureImporterSettings();imp.ReadTextureSettings(settings);
            if(imp.textureType==TextureImporterType.Sprite && imp.spritePixelsPerUnit==100 && imp.textureCompression==TextureImporterCompression.Uncompressed && settings.spriteMeshType==SpriteMeshType.FullRect && imp.filterMode==FilterMode.Bilinear)continue;
            imp.textureType=TextureImporterType.Sprite;imp.spriteImportMode=SpriteImportMode.Single;imp.spritePixelsPerUnit=100;
            imp.alphaIsTransparency=true;imp.mipmapEnabled=false;imp.maxTextureSize=2048;imp.textureCompression=TextureImporterCompression.Uncompressed;
            imp.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;imp.SetTextureSettings(settings);
            imp.filterMode=FilterMode.Bilinear;imp.npotScale=TextureImporterNPOTScale.None;
            imp.wrapMode=path.Contains("soil_repeat") || path.Contains("surface_strip") || path.Contains("wood_bridge.png") || path.Contains("bridge_fascia")?TextureWrapMode.Repeat:TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }
    }
    private static void BuildScene(string json,RRCustomTrackData d,Extra extra)
    {
        // Only READ the approved scene. Move reusable instances into a new scene,
        // and close the source without saving. No old scene or shared asset is edited.
        var source=EditorSceneManager.OpenScene("Assets/RR/Scenes/Level01.unity",OpenSceneMode.Single);
        var p=UnityEngine.Object.FindAnyObjectByType<RRVehicleController>();var hud=UnityEngine.Object.FindAnyObjectByType<RRCameraAndHUD>();
        var controls=UnityEngine.Object.FindAnyObjectByType<RRMobileControls>();
        var coneTemplate=UnityEngine.Object.FindObjectsByType<RRTrafficCone>(FindObjectsSortMode.None).First();
        coneTemplate.transform.SetParent(null,true);
        var rivals=UnityEngine.Object.FindObjectsByType<RRReplayGhost>(FindObjectsSortMode.None).OrderBy(x=>x.name).ToArray();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        foreach(var root in new[]{p.transform.root.gameObject,hud.transform.root.gameObject,controls.transform.root.gameObject,coneTemplate.gameObject})SceneManager.MoveGameObjectToScene(root,scene);
        foreach(var rival in rivals)SceneManager.MoveGameObjectToScene(rival.transform.root.gameObject,scene);
        EditorSceneManager.CloseScene(source,true);SceneManager.SetActiveScene(scene);
        foreach(Transform child in hud.transform.Cast<Transform>().ToArray())UnityEngine.Object.DestroyImmediate(child.gameObject);
        var track=new GameObject(d.display_name+" - new source geometry").AddComponent<RRCustomTrack>();
        track.design=AssetDatabase.LoadAssetAtPath<TextAsset>(json.Replace('\\','/'));track.player=p;track.hud=hud;track.checkpointXs=d.checkpoints.Select(c=>c.x).ToArray();
        var course=track.gameObject.AddComponent<RRRedCanyonCourse>();course.track=track;course.bridgeFrom=extra.bridge_from;course.bridgeTo=extra.bridge_to;course.gapFrom=extra.gap_from;course.gapTo=extra.gap_to;
        course.gaps=extra.gaps;course.stunts=extra.stunts;
        Func<float,float> height=x=>RRCustomTrack.Evaluate(d.terrain.knots,x);
        p.transform.position+=(Vector3)(new Vector2(d.start.x,height(d.start.x)+.65f)-p.body.position);
        p.levelBottom=d.terrain.knots.Min(k=>k.y)-25;p.waterVolumes=Array.Empty<RRWaterVolume>();p.startDelay=4.5f;p.trackCampaignStunts=true;
        hud.levelIndex=d.level_number;hud.levelName=d.display_name;hud.followTarget=p.body.transform;hud.minimapLength=d.finish.x-d.start.x;
        hud.coinTotal=d.coins.Length;hud.missionType="frontFlips";hud.missionLabel="FRONT FLIPS";hud.boxMission=false;
        hud.music=hud.gameObject.AddComponent<AudioSource>();hud.music.clip=Audio("levelMusic2.mp3");hud.music.loop=true;hud.music.volume=.65f;
        hud.pickupSound=hud.gameObject.AddComponent<AudioSource>();hud.pickupSound.clip=Audio("collectCoin.mp3");hud.pickupSound.playOnAwake=false;
        var camera=hud.GetComponent<Camera>();camera.backgroundColor=new Color(26/255f,38/255f,48/255f).linear;camera.transform.position=new Vector3(d.start.x,height(d.start.x)+.7f,-10);
        BuildTerrain(d,extra,height);
        BuildSky(camera,d.level_number);
        Flags(d.start.x-2,height(d.start.x),"Original start flag");Flags(d.finish.x,height(d.finish.x),"Original arrival flag");
        for(int i=0;i<d.checkpoints.Length;i++)
        {
            float x=d.checkpoints[i].x;var sensor=Sensor("Original checkpoint",x,height(x));
            var checkpoint=sensor.AddComponent<RRCheckpoint>();checkpoint.player=p;checkpoint.position=new Vector2(x,height(x)+.65f);
            checkpoint.angle=Mathf.Atan2(height(x+.2f)-height(x-.2f),.4f)*Mathf.Rad2Deg;
            var observer=sensor.AddComponent<RRRedCanyonGateObserver>();observer.course=course;observer.checkpoint=i;
            Native("Assets/RR/Art/FlashFrames/trafficSigns-0.png",new Vector2(x,height(x)+.74f),.52f,12,"Original SAVE POINT sign");
        }
        var exit=Sensor("Original arrival trigger",d.finish.x,height(d.finish.x));var finish=exit.AddComponent<RRFinishTrigger>();finish.player=p;finish.hud=hud;
        exit.AddComponent<RRRedCanyonGateObserver>().course=course;
        foreach(var coin in d.coins)
        {
            var obj=new GameObject("Original coin");obj.transform.position=new Vector2(coin.x,height(coin.x)+coin.height_above_ground_m_proposed);
            obj.AddComponent<SpriteRenderer>().sortingOrder=70;var col=obj.AddComponent<CircleCollider2D>();col.isTrigger=true;col.radius=.30f;
            obj.AddComponent<RRCoin>().useAuthoredSize=true;
        }
        foreach(float x in extra.cones)
        {
            var clone=UnityEngine.Object.Instantiate(coneTemplate.gameObject);clone.name="Original cone";
            var cone=clone.GetComponent<RRTrafficCone>();cone.player=p;cone.hud=hud;
            clone.transform.SetPositionAndRotation(new Vector3(x,height(x)+.16f,0),Quaternion.identity);
        }
        UnityEngine.Object.DestroyImmediate(coneTemplate.gameObject);
        Dress(d,extra,height);
        BuildStorm(d,track,camera);
        ConfigureTireSpray(p.GetComponent<RRVehicleEffects>(),true);
        for(int i=0;i<rivals.Length;i++)
        {
            var old=rivals[i];var r=old.gameObject.AddComponent<RRRedCanyonRival>();r.course=course;r.gridX=d.start.x+1.5f+i*1.2f;r.cruiseSpeed=5.6f+i*.25f;
            r.rearWheel=old.rearWheel;r.frontWheel=old.frontWheel;
            // RRReplayGhost stores radii in Flash pixels; this isolated route driver
            // evaluates its new profile in Unity units.
            r.rearRadius=old.rearRadius/100;r.frontRadius=old.frontRadius/100;
            r.engineClip=old.engineClip;r.engineRadius=old.engineRadius;r.engineVolume=old.engineVolume;r.startDelay=p.startDelay+i*.15f;
            r.bodyWidthPixels=old.bodyWidthPixels;r.bodyHeightPixels=old.bodyHeightPixels;
            UnityEngine.Object.DestroyImmediate(old);r.name="Thunder Ridge route rival "+(i+1);
            foreach(var sr in r.GetComponentsInChildren<SpriteRenderer>())sr.sortingOrder=20+i;
            r.transform.position=new Vector2(r.gridX,height(r.gridX)+.5f);
        }
        // Preserve each replacement scene's GUID. No duplicate Level19/20/21 scene.
        var oldPaths=Directory.GetFiles("Assets/RR/Scenes/Custom",$"Level{d.level_number}_*.unity").Where(s=>s.Replace('\\','/')!=d.target_scene).ToArray();
        if(oldPaths.Length>1)throw new InvalidDataException("Ambiguous existing custom scene.");
        if(oldPaths.Length==1 && !File.Exists(d.target_scene))
        {
            string error=AssetDatabase.MoveAsset(oldPaths[0].Replace('\\','/'),d.target_scene);
            if(error!="")throw new IOException(error);
        }
        EditorSceneManager.SaveScene(scene,d.target_scene);
    }
    private static AudioClip Audio(string file)=>AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RR/Audio/"+file);
    private static GameObject Sensor(string name,float x,float y)
    {
        var go=new GameObject(name);go.transform.position=new Vector2(x,y+3);var c=go.AddComponent<BoxCollider2D>();c.size=new Vector2(.7f,22);c.isTrigger=true;return go;
    }
    private static SpriteRenderer Native(string path,Vector2 centre,float width,int order,string name)
    {
        var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);if(!sprite)throw new FileNotFoundException(path);
        var sr=new GameObject(name).AddComponent<SpriteRenderer>();sr.sprite=sprite;sr.sortingOrder=order;
        sr.transform.position=centre;sr.transform.localScale=Vector3.one*width/sprite.bounds.size.x;return sr;
    }
    private static SpriteRenderer Art(string art,Vector2 centre,float width,int order)=>Native(Root+"/Art/"+art+".png",centre,width,order,art);
    private static void Flags(float x,float ground,string name)
    {
        Native("Assets/RR/Art/Scenery/flagPole.png",new Vector2(x+.32f,ground+1.28f),.09f,10,name+" pole");
        Native("Assets/RR/Art/Scenery/checkeredFlag.png",new Vector2(x,ground+2.20f),.64f,11,name);
    }
    private static void Persist(UnityEngine.Object obj,string path)
    {
        var asset=AssetDatabase.LoadMainAssetAtPath(path);
        if(asset){EditorUtility.CopySerialized(obj,asset);UnityEngine.Object.DestroyImmediate(obj);EditorUtility.SetDirty(asset);}else AssetDatabase.CreateAsset(obj,path);
    }
    private static Material Material(string name,string texture,Color tint)
    {
        string path=Root+"/Generated/"+name+".mat";var m=new Material(Shader.Find("RR/TexturedTerrain"));
        m.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(texture);m.SetColor("_BaseColor",tint);Persist(m,path);return AssetDatabase.LoadAssetAtPath<Material>(path);
    }
    private static void BuildTerrain(RRCustomTrackData d,Extra e,Func<float,float> height)
    {
        float length=d.terrain.track_length_meters_approx;
        var surfaceMaterial=Material("muddy-road",Root+"/Art/surface_strip.png",Color.white);
        var fillMaterial=Material("wet-soil",Root+"/Art/soil_repeat.png",Color.white);
        var root=new GameObject("Terrain - ALL solid original road polygons");
        var ranges=new System.Collections.Generic.List<Vector2>();float previous=0;
        foreach(var gap in (e.gaps??Array.Empty<RRRedCanyonCourse.Gap>()).OrderBy(g=>g.start))
        {
            if(gap.start<=previous || gap.end<=gap.start || gap.end>=length)throw new InvalidDataException("Invalid canyon gap interval.");
            ranges.Add(new Vector2(previous,gap.start));previous=gap.end;
        }
        ranges.Add(new Vector2(previous,length));
        int part=0;
        foreach(var range in ranges)
        {
            int n=Mathf.CeilToInt((range.y-range.x)/.20f)+1;var points=new Vector2[n];var vs=new Vector3[n*2];var uv=new Vector2[n*2];var ts=new int[(n-1)*6];
            for(int i=0;i<n;i++)
            {
                float x=Mathf.Lerp(range.x,range.y,i/(n-1f)),y=height(x);
                // The real collider remains continuous across the deck. Do not
                // cover the authored timber fascia with an opaque dirt ribbon.
                float bottom=x>=e.bridge_from && x<=e.bridge_to?y:d.terrain.knots.Min(k=>k.y)-32;
                points[i]=new Vector2(x,y);vs[2*i]=points[i];vs[2*i+1]=new Vector3(x,bottom);
                var tex=fillMaterial.mainTexture;
                uv[2*i]=new Vector2(x*100/tex.width,y*100/tex.height);uv[2*i+1]=new Vector2(x*100/tex.width,bottom*100/tex.height);
                if(i==n-1)continue;int t=i*6,v=i*2;ts[t]=v;ts[t+1]=v+2;ts[t+2]=v+1;ts[t+3]=v+1;ts[t+4]=v+2;ts[t+5]=v+3;
            }
            var go=new GameObject("Continuous sampled road "+part);go.transform.SetParent(root.transform,false);
            var mesh=new Mesh{vertices=vs,uv=uv,triangles=ts};mesh.RecalculateBounds();mesh.RecalculateNormals();
            string path=Root+"/Generated/"+d.level_id+"-"+part+".asset";Persist(mesh,path);
            go.AddComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);var mr=go.AddComponent<MeshRenderer>();mr.sortingOrder=60;mr.sharedMaterial=fillMaterial;
            var edge=go.AddComponent<EdgeCollider2D>();edge.points=points;
            string physicsPath=Root+"/Generated/wet-mud.physicsMaterial2D";
            if(!File.Exists(physicsPath))AssetDatabase.CreateAsset(new PhysicsMaterial2D("Thunder Ridge ground"){friction=.8f},physicsPath);
            edge.sharedMaterial=AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(physicsPath);
            var lr=go.AddComponent<LineRenderer>();lr.positionCount=n;lr.SetPositions(points.Select(v=>(Vector3)v).ToArray());lr.widthMultiplier=.14f;
            lr.sortingOrder=61;lr.sharedMaterial=surfaceMaterial;lr.textureMode=LineTextureMode.Tile;lr.textureScale=new Vector2(.25f,1);
            part++;
        }
    }
    private static void BuildSky(Camera camera,int level)
    {
        // Match empty sky and sheet margins through the same sprite color path;
        // camera clear-color conversion must not produce a rectangular backdrop.
        var sky=Art("storm_sky",Vector2.zero,40,-1000);sky.transform.SetParent(camera.transform,false);
        sky.transform.localPosition=new Vector3(0,0,8);sky.transform.localScale=new Vector3(40/sky.sprite.bounds.size.x,25/sky.sprite.bounds.size.y,1);
        foreach(var entry in new[]{("storm_mountains_far",18f,-2.6f,.025f,-130),
            ("storm_mountains_mid",16f,-2.5f,.05f,-120),("storm_mountains",13f,-1.7f,.08f,-100)})
        {
            var layer=new GameObject("Thunder Ridge premium mountain parallax").AddComponent<RRRedCanyonLayer>();
            layer.view=camera;layer.art=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/"+entry.Item1+".png");
            layer.skirt=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/"+entry.Item1+"_skirt.png");
            layer.width=entry.Item2;layer.bottom=entry.Item3;layer.parallax=entry.Item4;layer.order=entry.Item5;
            layer.tint=entry.Item1=="storm_mountains"?new Color(.63f,.70f,.78f):new Color(.60f,.69f,.79f);
        }
        foreach(var entry in new[]{("storm_cloud",.12f,2.5f,7f),("storm_cloud_wide",.20f,3.3f,6f)})
        {
            var cloud=new GameObject("Thunder Ridge moving storm cloud").AddComponent<RRCustomParallax>();
            cloud.cameraToFollow=camera;cloud.sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/"+entry.Item1+".png");
            cloud.factor=entry.Item2;cloud.verticalAnchor=entry.Item3;cloud.width=entry.Item4;cloud.height=entry.Item4*cloud.sprite.bounds.size.y/cloud.sprite.bounds.size.x;cloud.order=-80;
            cloud.tint=new Color(.63f,.70f,.80f,.65f);
        }
    }
    private static void Dress(RRCustomTrackData d,Extra e,Func<float,float> height)
    {
        BuildBridge(d,e,height);
        string[] plants={"pine_large","pine_medium","dead_tree","bush","pine_small","grass"};
        for(int i=0;25+i*12<d.finish.x;i++)
        {
            float x=25+i*12;if(x>e.bridge_from-2 && x<e.bridge_to+2 || e.gaps.Any(g=>x>g.start-2 && x<g.end+2))continue;
            string plant=plants[i%plants.Length];
            var tree=Art(plant,new Vector2(x,height(x)),i%6<3?1.35f:.55f,12);
            // Root at the actual trunk, slightly buried behind the road. Wide
            // horizontal atlas shadows must not look like floating platforms.
            SeatVisibleFeet(tree,height);
            if(i%3==0 && RockProblem(d,e,x+3,height)==null)
            {
                GroundProp("mossy_rocks",x+3,1.1f,13,height);
            }
            if(i%5==0)
            {
                GroundProp("broken_fence",x+6,1.5f,13,height);
            }
        }
        foreach(float x in new[]{22f,e.bridge_from+2,d.finish.x-18})
        {
            // Move the decoration (never the road) to a nearby gentle shoulder.
            float anchor=x,best=float.MaxValue;
            for(float test=x-12;test<=x+12;test+=.25f)
            {
                if(e.gaps.Any(g=>test>g.start-2 && test<g.end+2))continue;
                float slope=Mathf.Abs(height(test+.75f)-height(test-.75f))+.015f*Mathf.Abs(test-x);
                if(slope<best){best=slope;anchor=test;}
            }
            GroundProp("watchtower",anchor,1.8f,9,height);
        }
        // Wet basins retain subtle wheel spray/audio, not repeated flat puddle
        // cutouts or splash pictures laid over the driving surface.
    }
    private static string RockProblem(RRCustomTrackData d,Extra e,float x,Func<float,float> height)
    {
        // Decoration must leave the authored driving/stunt corridor legible.
        if(x>d.finish.x-5 || x<d.start.x+5)return "start/finish clearance";
        if(x>e.bridge_from-3 && x<e.bridge_to+3)return "bridge approach";
        if(e.gaps.Any(g=>x>g.start-3 && x<g.end+3))return "jump-gap edge";
        if(e.stunts.Any(s=>x>s.launch_x-3 && x<s.landing_end+2))return "launch/landing area";
        if(Mathf.Abs(height(x+.6f)-height(x-.6f))>.25f || Mathf.Abs(height(x-.6f)+height(x+.6f)-2*height(x))>.07f)return "steep/curved shoulder";
        if(d.coins.Any(c=>Mathf.Abs(c.x-x)<1.2f && c.height_above_ground_m_proposed<1.5f))return "coin overlap";
        if(d.checkpoints.Any(c=>Mathf.Abs(c.x-x)<2) || e.cones.Any(c=>Mathf.Abs(c-x)<1.5f))return "checkpoint/prop clearance";
        if(d.puddles.Any(p=>x>p.from_x-1 && x<p.to_x+1))return "wet basin";
        return null;
    }
    [MenuItem("Renegade Racing/Thunder Ridge/Repair ONLY Rock Placement (22-24)")]
    public static void RepairRockPlacement()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Exit Play Mode and save/discard scene edits first.");
        var report=new System.Text.StringBuilder("Rock-only cleanup; all other scene objects preserved.\n");
        for(int level=22;level<=24;level++)
        {
            var scene=EditorSceneManager.OpenScene(Directory.GetFiles("Assets/RR/Scenes/Custom",$"Level{level}_*.unity").Single());
            var track=UnityEngine.Object.FindAnyObjectByType<RRCustomTrack>();
            var d=JsonUtility.FromJson<RRCustomTrackData>(track.design.text);var e=JsonUtility.FromJson<Extra>(track.design.text);
            Func<float,float> height=x=>RRCustomTrack.Evaluate(d.terrain.knots,x);int removed=0,kept=0;
            foreach(var rock in UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Where(r=>r.name=="mossy_rocks").ToArray())
            {
                string reason=RockProblem(d,e,rock.transform.position.x,height);
                if(reason==null){kept++;continue;}
                report.AppendLine($"Level {level}: removed rock at x={rock.transform.position.x:F2}: {reason}");
                UnityEngine.Object.DestroyImmediate(rock.gameObject);removed++;
            }
            report.AppendLine($"Level {level}: {removed} removed, {kept} retained.");
            if(removed>0){EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);}
        }
        File.WriteAllText("Diagnostics/ThunderRidge/rock-placement-cleanup.txt",report.ToString());
    }
    private static void GroundProp(string name,float x,float width,int order,Func<float,float> height)
    {
        var sr=Art(name,new Vector2(x,height(x)),width,order);
        float left=height(x-width*.38f),right=height(x+width*.38f);
        if(name!="watchtower")sr.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(right-left,width*.76f)*Mathf.Rad2Deg);
        SeatVisibleFeet(sr,height);
    }
    private static Vector2[] VisibleFeet(Sprite sprite)
    {
        string path=AssetDatabase.GetAssetPath(sprite);
        if(Footprints.TryGetValue(path,out var cached))return cached;
        var image=new Texture2D(2,2,TextureFormat.RGBA32,false);
        try
        {
            image.LoadImage(File.ReadAllBytes(path));var pixels=image.GetPixels32();
            int width=(int)sprite.rect.width,height=(int)sprite.rect.height;
            var lower=new System.Collections.Generic.List<Vector2>();
            for(int x=0;x<width;x+=2)for(int y=0;y<height;y++)
            {
                int sourceX=(int)sprite.rect.x+x,sourceY=(int)sprite.rect.y+y;
                if(pixels[sourceY*image.width+sourceX].a<128)continue;
                lower.Add((new Vector2(x+.5f,y+.5f)-sprite.pivot)/sprite.pixelsPerUnit);break;
            }
            if(lower.Count==0)throw new InvalidDataException("No visible footing: "+path);
            float bottom=lower.Min(p=>p.y),band=Mathf.Max(2,height*.06f)/sprite.pixelsPerUnit;
            return Footprints[path]=lower.Where(p=>p.y<=bottom+band).ToArray();
        }
        finally{UnityEngine.Object.DestroyImmediate(image);}
    }
    private static void SeatVisibleFeet(SpriteRenderer sr,Func<float,float> height)
    {
        var feet=VisibleFeet(sr.sprite);var position=sr.transform.position;position.y=0;sr.transform.position=position;
        float seat=float.PositiveInfinity;
        foreach(var local in feet)
        {
            Vector3 point=sr.transform.TransformPoint(local);
            seat=Mathf.Min(seat,height(point.x)-point.y);
        }
        // Bury the anti-aliased edge by two source pixels, not a rotated AABB.
        position.y=seat-2*sr.transform.localScale.y/sr.sprite.pixelsPerUnit;sr.transform.position=position;
        sr.gameObject.AddComponent<RRThunderPropFootprint>().contacts=feet;
    }
    private static void ConfigureTireSpray(RRVehicleEffects fx,bool wet)
    {
        fx.asphaltDust=true;fx.groundParticleMaxSpeed=wet?.8f:1.1f;
        var ps=fx.grass;var main=ps.main;
        main.startColor=wet?new Color(.25f,.20f,.15f,.72f):new Color(.72f,.46f,.23f,.32f);
        main.startSize3D=false;main.startSize=new ParticleSystem.MinMaxCurve(wet?.025f:.045f,wet?.055f:.10f);
        main.startLifetime=new ParticleSystem.MinMaxCurve(.18f,wet?.32f:.45f);main.gravityModifier=wet?.8f:.12f;main.maxParticles=100;
        var limit=ps.limitVelocityOverLifetime;limit.enabled=true;limit.limit=1.4f;limit.dampen=1;limit.drag=2;
        var fade=ps.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();
        gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});fade.color=gradient;
        var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,wet?.5f:1.6f));
        // Original tiny soft particle, never a full atlas splash/cloud per speck.
        string path=Root+"/Generated/"+(wet?"wet-tire-mud":"desert-tire-dust")+".mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!material){material=new Material(Shader.Find("Sprites/Default"));AssetDatabase.CreateAsset(material,path);}
        material.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/RR/Art/FlashFrames/dust.png");EditorUtility.SetDirty(material);
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=material;
    }
    [MenuItem("Renegade Racing/Thunder Ridge/Repair ONLY Desert Tire Spray (19-21)")]
    public static void PolishDesertSpray()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Exit Play Mode and save/discard scene edits first.");
        for(int n=19;n<=21;n++)
        {
            var scene=EditorSceneManager.OpenScene(Directory.GetFiles("Assets/RR/Scenes/Custom",$"Level{n}_*.unity").Single());
            ConfigureTireSpray(UnityEngine.Object.FindAnyObjectByType<RRVehicleEffects>(),false);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        }
        AssetDatabase.SaveAssets();
    }
    private static void BuildBridge(RRCustomTrackData d,Extra e,Func<float,float> height)
    {
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Art/wood_bridge.png");
        float width=e.bridge_to-e.bridge_from+2,centre=(e.bridge_from+e.bridge_to)/2;
        int repeats=Mathf.CeilToInt(width/5);
        float scale=width/repeats/texture.width;
        const int columns=81;var vertices=new Vector3[columns*2];var uv=new Vector2[columns*2];var triangles=new int[(columns-1)*6];
        for(int i=0;i<columns;i++)
        {
            float t=i/(columns-1f),x=centre-width/2+t*width;
            vertices[2*i]=new Vector3(x,height(x)+44*scale);
            vertices[2*i+1]=new Vector3(x,height(x)+(44-texture.height)*scale);
            uv[2*i]=new Vector2(t*repeats,1);uv[2*i+1]=new Vector2(t*repeats,0);
            if(i==columns-1)continue;int k=i*6,v=i*2;
            triangles[k]=v;triangles[k+1]=v+2;triangles[k+2]=v+1;triangles[k+3]=v+1;triangles[k+4]=v+2;triangles[k+5]=v+3;
        }
        var mesh=new Mesh{vertices=vertices,uv=uv,triangles=triangles};mesh.RecalculateNormals();mesh.RecalculateBounds();
        string path=Root+"/Generated/"+d.level_id+"-bridge.asset";Persist(mesh,path);
        var go=new GameObject("Tiled timber bridge aligned to real road");go.AddComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=Material(d.level_id+"-bridge",Root+"/Art/wood_bridge.png",Color.white);renderer.sortingOrder=15;
        // The full source module has notched ends. Continue its actual timber
        // beam behind the joins, retaining the original posts/bolts in front.
        var fascia=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Art/bridge_fascia.png");
        var beamVertices=new Vector3[columns*2];var beamUv=new Vector2[columns*2];
        for(int i=0;i<columns;i++)
        {
            float t=i/(columns-1f),x=centre-width/2+t*width;
            beamVertices[2*i]=new Vector3(x,height(x)-6*scale);
            beamVertices[2*i+1]=new Vector3(x,height(x)-(6+fascia.height)*scale);
            beamUv[2*i]=new Vector2(t*width/(fascia.width*scale),1);beamUv[2*i+1]=new Vector2(t*width/(fascia.width*scale),0);
        }
        var beamMesh=new Mesh{vertices=beamVertices,uv=beamUv,triangles=triangles};beamMesh.RecalculateNormals();beamMesh.RecalculateBounds();
        string beamPath=Root+"/Generated/"+d.level_id+"-continuous-beam.asset";Persist(beamMesh,beamPath);
        var beam=new GameObject("Continuous timber beam behind bridge joins");beam.AddComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(beamPath);
        var beamRenderer=beam.AddComponent<MeshRenderer>();beamRenderer.sortingOrder=14;beamRenderer.sharedMaterial=Material("bridge-fascia",Root+"/Art/bridge_fascia.png",Color.white);
        // The source is a trestle with stone feet, not a suspended bridge. Put a
        // real bank under every module, aligned to the highest visible foot edge.
        var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/wood_bridge.png");
        float footPixel=VisibleFeet(sprite).Max(p=>p.y)*sprite.pixelsPerUnit+sprite.pivot.y;
        float depth=(texture.height-44-footPixel-2)*scale;
        var floorVertices=new Vector3[columns*2];var floorUv=new Vector2[columns*2];var floorPoints=new Vector2[columns];
        float bottom=d.terrain.knots.Min(k=>k.y)-32;
        var soil=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Art/soil_repeat.png");
        for(int i=0;i<columns;i++)
        {
            float x=centre-width/2+i/(columns-1f)*width,y=height(x)-depth;
            floorPoints[i]=new Vector2(x,y);floorVertices[2*i]=floorPoints[i];floorVertices[2*i+1]=new Vector3(x,bottom);
            floorUv[2*i]=new Vector2(x*100/soil.width,y*100/soil.height);floorUv[2*i+1]=new Vector2(x*100/soil.width,bottom*100/soil.height);
        }
        var floorMesh=new Mesh{vertices=floorVertices,uv=floorUv,triangles=triangles};floorMesh.RecalculateNormals();floorMesh.RecalculateBounds();
        string floorPath=Root+"/Generated/"+d.level_id+"-bridge-bank.asset";Persist(floorMesh,floorPath);
        var bank=new GameObject("Solid earth below timber bridge feet");var foundation=bank.AddComponent<RRThunderBridgeFoundation>();foundation.depth=depth;
        var contacts=new System.Collections.Generic.List<Vector2>();
        for(int repeat=0;repeat<repeats;repeat++)foreach(var foot in VisibleFeet(sprite))
        {
            float px=foot.x*sprite.pixelsPerUnit+sprite.pivot.x,py=foot.y*sprite.pixelsPerUnit+sprite.pivot.y;
            float x=centre-width/2+(repeat+px/texture.width)*width/repeats;
            contacts.Add(new Vector2(x,height(x)+(44-texture.height+py)*scale));
        }
        foundation.visibleFeet=contacts.ToArray();
        foundation.fill=bank.AddComponent<MeshFilter>();foundation.fill.sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(floorPath);
        var bankRenderer=bank.AddComponent<MeshRenderer>();bankRenderer.sortingOrder=60;bankRenderer.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Generated/wet-soil.mat");
        var floorCollider=bank.AddComponent<EdgeCollider2D>();floorCollider.points=floorPoints;
        floorCollider.sharedMaterial=AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(Root+"/Generated/wet-mud.physicsMaterial2D");
    }
    private static void BuildStorm(RRCustomTrackData d,RRCustomTrack track,Camera camera)
    {
        var obj=new GameObject("Thunder Ridge weather and puddle contacts");
        var contact=obj.AddComponent<RRCustomWeather>();contact.track=track;contact.rainy=false;
        obj.AddComponent<RRThunderWetContacts>().track=track;
        contact.rainNear=Rain("Near heavy rain",220*d.weather.storm_intensity,15,85);
        contact.rainFar=Rain("Far windblown rain",280*d.weather.storm_intensity,10,-40);
        var storm=obj.AddComponent<RRThunderStorm>();storm.track=track;storm.view=camera;storm.intensity=d.weather.storm_intensity;storm.fogStrength=d.weather.fog_intensity;
        // Same original ambience component, clips and timing as Storm Chasing.
        var rainObject=new GameObject("Original Level 2 rain ambience");rainObject.transform.SetParent(obj.transform,false);
        var rain=rainObject.AddComponent<RRLevelAmbience>();rain.source=rainObject.AddComponent<AudioSource>();rain.source.playOnAwake=false;rain.source.volume=.17f;
        rain.clips=new[]{Audio("rain.mp3")};rain.minimumDelay=5;rain.randomDelay=0;rain.lightning=false;storm.rainSound=rain.source;
        var thunderObject=new GameObject("Original Level 2 thunder and lightning");thunderObject.transform.SetParent(obj.transform,false);
        storm.thunder=thunderObject.AddComponent<RRLevelAmbience>();storm.thunder.source=thunderObject.AddComponent<AudioSource>();storm.thunder.source.playOnAwake=false;
        storm.thunder.clips=Enumerable.Range(1,4).Select(i=>Audio("thunder"+i+".mp3")).ToArray();
        storm.thunder.minimumDelay=.001f;storm.thunder.randomDelay=10;storm.thunder.lightning=true;
    }
    private static ParticleSystem Rain(string name,float rate,float speed,int order)
    {
        var ps=new GameObject(name).AddComponent<ParticleSystem>();var main=ps.main;
        main.startLifetime=1.5f;main.startSpeed=0;main.startSize3D=true;main.startSizeX=new ParticleSystem.MinMaxCurve(.005f,.009f);main.startSizeY=new ParticleSystem.MinMaxCurve(.13f,order>0?.3f:.22f);
        main.startRotation=-9.5f*Mathf.Deg2Rad;
        main.maxParticles=650;main.simulationSpace=ParticleSystemSimulationSpace.World;main.startColor=new Color(.68f,.80f,.90f,order>0?.29f:.18f);
        var emission=ps.emission;emission.rateOverTime=rate;var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(32,1,1);
        var velocity=ps.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;velocity.x=-2.5f;velocity.y=-speed;
        var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.sortingOrder=order;
        string path=Root+"/Generated/rain.mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!material){material=new Material(Shader.Find("Sprites/Default"));AssetDatabase.CreateAsset(material,path);}
        material.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/RR/Art/FlashFrames/dust.png");EditorUtility.SetDirty(material);
        renderer.sharedMaterial=material;return ps;
    }
}
