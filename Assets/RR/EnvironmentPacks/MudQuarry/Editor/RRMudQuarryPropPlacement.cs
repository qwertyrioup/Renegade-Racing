using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;

// Placement of decoration only. Never moves a physics root or edits a collider.
public static class RRMudQuarryPropPlacement
{
 public static void Apply(Vector2[][] suppliedEdges=null)
 {
  if(SceneManager.GetActiveScene().path!=RRMudQuarryBuilder.ScenePath)throw new System.InvalidOperationException("Level 19 only");
  var edges=suppliedEdges??Object.FindObjectsByType<EdgeCollider2D>(FindObjectsSortMode.None).Where(e=>e.enabled&&(e.name.StartsWith("Track ")||e.name=="Quarry flip gap bank")).Select(e=>e.points.Select(p=>(Vector2)e.transform.TransformPoint(p)).ToArray()).ToArray();
  var report=new List<string>();var bases=new Dictionary<Sprite,float>();
  foreach(var r in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
  {
   bool decoration=r.name.StartsWith("Structures/")||r.name.StartsWith("Decorations/");
   bool barrel=r.name=="Supplied quarry barrel artwork";
   if(!r.sprite||(!decoration&&!barrel))continue;
   if(r.GetComponent<Collider2D>()||(!barrel&&r.GetComponentInParent<Rigidbody2D>()))continue;
   if(!barrel)
   {
    r.transform.rotation=Quaternion.identity;
    float origin=r.transform.position.x,half=r.bounds.size.x*.46f;
    bool placed=false;
    for(float distance=0;distance<=6&&!placed;distance+=.25f)foreach(float sign in new[]{-1f,1f})
    {
     float candidate=origin+distance*sign;
     if(!Height(edges,candidate-half,out float a)||!Height(edges,candidate+half,out float b))continue;
     if(Mathf.Abs(Mathf.Atan2(b-a,half*2)*Mathf.Rad2Deg)>23)continue;
     var moved=r.transform.position;moved.x=candidate;r.transform.position=moved;placed=true;break;
    }
   }
   float x=r.transform.position.x;if(!Height(edges,x,out float road))continue;
   if(!bases.TryGetValue(r.sprite,out float localBase)){localBase=VisibleBase(r.sprite);bases[r.sprite]=localBase;}
   float embed=r.name.Contains("Rock")?.08f:.035f;
   var position=r.transform.position;
   float before=position.y;
   r.transform.rotation=Quaternion.identity;
   if(!barrel&&r.name.StartsWith("Decorations/"))
   {
    float half=r.bounds.size.x*.35f;
    if(Height(edges,x-half,out float left)&&Height(edges,x+half,out float right))
      r.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(right-left,half*2)*Mathf.Rad2Deg);
   }
   position.y=road-embed-localBase*r.transform.lossyScale.y;
   r.transform.position=position;
   // Fit the visible footprint over its whole width, rather than one centre point.
   if(!barrel)
   {
    float correction=float.PositiveInfinity;int samples=0;
    foreach(var foot in Feet(r.sprite))
    {
      var world=r.transform.TransformPoint(foot);
      if(Height(edges,world.x,out float floor)){correction=Mathf.Min(correction,floor-embed-world.y);samples++;}
    }
    if(samples>0)r.transform.position+=Vector3.up*correction;
   }
   report.Add($"{r.name} x={x:F2}: y {before:F3}->{position.y:F3}; visible foot {position.y+localBase*r.transform.lossyScale.y:F3}, road {road:F3}; embed {embed:F3}");
  }
  File.WriteAllLines("Diagnostics/MudQuarry/PropPlacement.txt",report);
 }
 static IEnumerable<Vector2> Feet(Sprite sprite)
 {
  var t=new Texture2D(2,2,TextureFormat.RGBA32,false);t.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite)));
  var pixels=t.GetPixels32();var bottom=new int[t.width];int minimum=t.height;
  for(int x=0;x<t.width;x++)
  {
   bottom[x]=-1;
   for(int y=0;y<t.height;y++)if(pixels[y*t.width+x].a>=64){bottom[x]=y;minimum=Mathf.Min(minimum,y);break;}
  }
  var result=new List<Vector2>();
  for(int x=0;x<t.width;x+=Mathf.Max(1,t.width/100))if(bottom[x]>=0&&bottom[x]<minimum+t.height*.18f)
   result.Add(new Vector2(((float)x/t.width*sprite.rect.width-sprite.pivot.x)/sprite.pixelsPerUnit,((float)bottom[x]/t.height*sprite.rect.height-sprite.pivot.y)/sprite.pixelsPerUnit));
  Object.DestroyImmediate(t);return result;
 }
 static bool Height(Vector2[][] edges,float x,out float height)
 {
  bool found=false;height=float.NegativeInfinity;
  foreach(var edge in edges)for(int i=1;i<edge.Length;i++)
  {
   var a=edge[i-1];var b=edge[i];if(x<Mathf.Min(a.x,b.x)||x>Mathf.Max(a.x,b.x)||Mathf.Abs(b.x-a.x)<.0001f)continue;
   height=Mathf.Max(height,Mathf.Lerp(a.y,b.y,(x-a.x)/(b.x-a.x)));found=true;
  }
  return found;
 }
 static float VisibleBase(Sprite sprite)
 {
  var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
  texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite)));
  var pixels=texture.GetPixels32();int bottom=0;bool found=false;
  for(int y=0;y<texture.height&&!found;y++)
   for(int x=0;x<texture.width;x++)if(pixels[y*texture.width+x].a>=32){bottom=y;found=true;break;}
  float result=(bottom*(sprite.rect.height/texture.height)-sprite.pivot.y)/sprite.pixelsPerUnit;
  Object.DestroyImmediate(texture);return result;
 }
}
