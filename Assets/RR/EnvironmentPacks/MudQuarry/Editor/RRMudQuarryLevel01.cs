using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

public static class RRMudQuarryLevel01
{
 const string Root=RRMudQuarryBuilder.Root;
 [MenuItem("Renegade Racing/Mud Quarry/Level 01 pattern — Level 19 only")]
 public static void Build()
 {
  if(EditorApplication.isPlayingOrWillChangePlaymode||SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Save the active scene and exit Play Mode.");
  Import("SelectedMud_Rock",false);Import("GranularMud_Edge",true);
  Import("UnifiedRock",false);
  var scene=EditorSceneManager.OpenScene("Assets/RR/Scenes/Level01.unity");
  EditorSceneManager.SaveScene(scene,RRMudQuarryBuilder.ScenePath);
  var hud=Object.FindAnyObjectByType<RRCameraAndHUD>();hud.levelIndex=19;hud.levelName="Mud Quarry — Start Your Engines";
  var player=Object.FindAnyObjectByType<RRVehicleController>();
  foreach(var rival in Object.FindObjectsByType<RRReplayGhost>(FindObjectsSortMode.None))rival.recordingAuthoredScaleY=1;
  foreach(var r in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
  {
   if(r.GetComponentInParent<RRVehicleController>()||r.GetComponentInParent<RRReplayGhost>()||r.GetComponentInParent<RRCoin>()||r.GetComponentInParent<RRTrafficCone>()||r.GetComponentInParent<RRCameraAndHUD>())continue;
   if(r.name.Contains("flag",StringComparison.OrdinalIgnoreCase)||r.name.Contains("water",StringComparison.OrdinalIgnoreCase))continue;
   r.enabled=false;
  }
  string rockPath=Root+"/Generated/Level01PatternRock.mat";
  var cliff=AssetDatabase.LoadAssetAtPath<Material>(rockPath);
  if(!cliff){cliff=new Material(AssetDatabase.LoadAssetAtPath<Material>(Root+"/Generated/QuarryCliffFill.mat"));AssetDatabase.CreateAsset(cliff,rockPath);}
  cliff.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Art/Terrain/SelectedMud_Rock.png");
  cliff.SetColor("_BaseColor",Color.white);cliff.SetFloat("_Saturation",.85f);cliff.SetFloat("_Contrast",.95f);cliff.SetFloat("_TextureScale",1.3f);EditorUtility.SetDirty(cliff);
  foreach(var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))if(r.name.StartsWith("Terrain_"))r.sharedMaterial=cliff;
  var camera=hud.GetComponent<Camera>();
  Depth(camera,"01_Sky_Clouds_and_Snowy_Mountains",.045f,42,0,-120);
  Depth(camera,"02_Forest_Waterfalls_Cutout",.14f,36,-.8f,-100);
  Depth(camera,"03_Quarry_Industry_Cutout",.32f,36,-.5f,-80);
  var dress=new GameObject("Level 01 pattern — quarry scenery");
  var lines=Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).Where(l=>l.name.StartsWith("Original source edge")).Select(l=>{var p=new Vector3[l.positionCount];l.GetPositions(p);return p.Select(v=>(Vector2)(l.useWorldSpace?v:l.transform.TransformPoint(v))).ToArray();}).ToArray();
  string edgePath=Root+"/Generated/Level01PatternDirtEdge.mat";
  var dirtEdge=AssetDatabase.LoadAssetAtPath<Material>(edgePath);
  if(!dirtEdge){dirtEdge=new Material(AssetDatabase.LoadAssetAtPath<Material>(Root+"/Generated/DirtCSurface.mat"));AssetDatabase.CreateAsset(dirtEdge,edgePath);}
  dirtEdge.mainTextureScale=new Vector2(1,-1);dirtEdge.mainTextureOffset=new Vector2(0,1);EditorUtility.SetDirty(dirtEdge);
  dirtEdge.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Art/Terrain/GranularMud_Edge.png");
  foreach(var line in Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).Where(l=>l.name.StartsWith("Original source edge")))
  {
   line.sharedMaterial=dirtEdge;line.widthMultiplier=.75f;
   line.textureScale=new Vector2(.45f,1);
   if(line.positionCount>1&&Mathf.Abs(line.GetPosition(line.positionCount-1).x-line.GetPosition(0).x)<.01f)line.enabled=false;
   if(line.positionCount>1)
   {
    var delta=line.GetPosition(line.positionCount-1)-line.GetPosition(0);
    if(Mathf.Min(line.GetPosition(0).x,line.GetPosition(line.positionCount-1).x)<2&&Mathf.Abs(delta.y)>Mathf.Abs(delta.x)*1.2f)line.enabled=false;
   }
   for(int i=0;i<line.positionCount;i++)line.SetPosition(i,line.GetPosition(i)-Vector3.up*.375f);
  }
  RRMudQuarryPropPlacement.Apply(lines);
  float Height(float x){float best=float.NegativeInfinity;foreach(var line in lines)for(int i=1;i<line.Length;i++){var a=line[i-1];var b=line[i];if(x<Mathf.Min(a.x,b.x)||x>Mathf.Max(a.x,b.x)||Mathf.Abs(b.x-a.x)<.001f)continue;best=Mathf.Max(best,Mathf.Lerp(a.y,b.y,(x-a.x)/(b.x-a.x)));}return best;}
  for(float x=8;x<hud.minimapLength-8;x+=18)
  {
   float y=Height(x);if(float.IsInfinity(y))continue;
   string name=((int)x/18)%3==0?"Structures/10_Race_Floodlight_Tower":((int)x/18)%3==1?"Decorations/11_Chevron_Race_Sign":"Decorations/14_Quarry_Red_Banner";
   var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/"+name+".png");var r=new GameObject(name).AddComponent<SpriteRenderer>();r.transform.SetParent(dress.transform);r.sprite=sprite;r.sortingOrder=40;
   float width=name.StartsWith("Structures")?1.4f:1.2f;r.transform.localScale=Vector3.one*width/sprite.bounds.size.x;
   r.transform.position=new Vector3(x,y+r.bounds.size.y*.5f-.03f,0);
  }
  var frame=dress.AddComponent<RRMudQuarryCanopyFrame>();frame.view=camera;frame.art=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/Decorations/QuarryCanopy.png");
  RRUnifiedQuarryGround.Apply(lines);
  EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
  File.WriteAllText("Diagnostics/MudQuarry/Level01PatternBuild.txt",$"Cloned Level01 native gameplay into Level19. Native terrain polygons, checkpoints, coins, rivals and vehicle settings retained. {lines.Length} source edge renderers; quarry decorations added.");
 }
 static void Import(string name,bool alpha)
 {
  string path=Root+"/Art/Terrain/"+name+".png";AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
  var t=(TextureImporter)AssetImporter.GetAtPath(path);t.textureType=TextureImporterType.Default;t.alphaIsTransparency=alpha;t.maxTextureSize=4096;t.textureCompression=TextureImporterCompression.Uncompressed;t.mipmapEnabled=false;t.wrapModeU=TextureWrapMode.Repeat;t.wrapModeV=alpha?TextureWrapMode.Clamp:TextureWrapMode.Repeat;
  var android=t.GetPlatformTextureSettings("Android");android.name="Android";android.overridden=true;android.maxTextureSize=4096;android.format=TextureImporterFormat.ASTC_6x6;t.SetPlatformTextureSettings(android);t.SaveAndReimport();
 }
 static void Depth(Camera c,string name,float speed,float width,float y,int order)
 {
  var d=new GameObject(name+" quarry parallax").AddComponent<RRMudQuarryDepth>();d.view=c;d.factor=speed;d.width=width;d.centreY=y;d.order=order;
  d.art=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/Backgrounds/"+name+".png");d.material=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Generated/"+name+".mat");
 }
}
