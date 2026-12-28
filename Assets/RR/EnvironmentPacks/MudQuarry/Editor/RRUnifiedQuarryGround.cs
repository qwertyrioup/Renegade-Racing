using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
public static class RRUnifiedQuarryGround
{
 const string Root=RRMudQuarryBuilder.Root;
 public static void Apply(Vector2[][] lines)
 {
  float min=lines.SelectMany(l=>l).Min(p=>p.x)-1,max=lines.SelectMany(l=>l).Max(p=>p.x)+1;
  const int count=4096;var pixels=new float[count];
  for(int n=0;n<count;n++)
  {
   float x=Mathf.Lerp(min,max,(n+.5f)/count),height=float.NegativeInfinity,nearest=float.PositiveInfinity,nearY=0;
   foreach(var line in lines)for(int i=1;i<line.Length;i++)
   {
    var a=line[i-1];var b=line[i];
    if(x>=Mathf.Min(a.x,b.x)&&x<=Mathf.Max(a.x,b.x)&&Mathf.Abs(b.x-a.x)>.00001f)height=Mathf.Max(height,Mathf.Lerp(a.y,b.y,(x-a.x)/(b.x-a.x)));
    float d=Mathf.Abs(x-a.x);if(d<nearest){nearest=d;nearY=a.y;}
   }
   pixels[n]=float.IsNegativeInfinity(height)?nearY:height;
  }
  string path=Root+"/Generated/UnifiedRoadHeight.asset";
  var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
  if(!tex){tex=new Texture2D(count,1,TextureFormat.RFloat,false,true);AssetDatabase.CreateAsset(tex,path);}
  tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;tex.SetPixelData(pixels,0);tex.Apply(false,false);EditorUtility.SetDirty(tex);
  string matPath=Root+"/Generated/UnifiedGround.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
  if(!mat){mat=new Material(Shader.Find("RR/UnifiedQuarryGround"));AssetDatabase.CreateAsset(mat,matPath);}
  mat.SetTexture("_Rock",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Art/Terrain/UnifiedRock.png"));
  mat.SetTexture("_Soil",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Art/Terrain/RichMud3.png"));
  mat.SetTexture("_RoadHeight",tex);mat.SetVector("_HeightBounds",new Vector4(min,max-min,0,0));EditorUtility.SetDirty(mat);
  foreach(var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r=>r.name.StartsWith("Terrain_")))r.sharedMaterial=mat;
  foreach(var line in Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).Where(r=>r.name.StartsWith("Original source edge")))line.enabled=false;
  File.WriteAllText("Diagnostics/MudQuarry/UnifiedGroundBuild.txt",$"One terrain material, {count} road-height samples, bounds {min:F2}..{max:F2}. Separate road-edge ribbons disabled. Native geometry unchanged.");
 }
}
