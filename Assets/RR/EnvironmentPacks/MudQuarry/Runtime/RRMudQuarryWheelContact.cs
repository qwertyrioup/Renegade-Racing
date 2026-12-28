using UnityEngine;
// Level 19 visual pose correction; player suspension and airborne rival arcs are untouched.
[DefaultExecutionOrder(100)]
public sealed class RRMudQuarryWheelContact:MonoBehaviour
{
 RRRedCanyonRival rival;
 public Sprite[] wheelSprites;
 public float[] visibleRatios;
 public float MaximumResidual {get;private set;}
 public float RearRenderedRadius {get;private set;}
 public float FrontRenderedRadius {get;private set;}
 void Awake(){rival=GetComponent<RRRedCanyonRival>();}
 void LateUpdate()
 {
  if(!rival||rival.IsAirborne||!rival.course.track.DataIsReadyLocal())return;
  var track=rival.course.track;
  if(rival.course.InGap(rival.rearWheel.position.x)||rival.course.InGap(rival.frontWheel.position.x))return;
  for(int i=0;i<5;i++)
  {
   var a=RenderedCentre(rival.rearWheel);var b=RenderedCentre(rival.frontWheel);
   RearRenderedRadius=RenderedRadius(rival.rearWheel,rival.rearRadius);
   FrontRenderedRadius=RenderedRadius(rival.frontWheel,rival.frontRadius);
   float ra=track.Height(a.x)-.03f+RearRenderedRadius-a.y,rb=track.Height(b.x)-.03f+FrontRenderedRadius-b.y;
   transform.position+=Vector3.up*((ra+rb)*.5f);
   float correction=Mathf.Atan2(rb-ra,Mathf.Max(.1f,b.x-a.x))*Mathf.Rad2Deg;
   transform.rotation=Quaternion.Euler(0,0,transform.eulerAngles.z+correction);
  }
  var rear=RenderedCentre(rival.rearWheel);var front=RenderedCentre(rival.frontWheel);
  MaximumResidual=Mathf.Max(MaximumResidual,Mathf.Abs(rear.y-RearRenderedRadius-track.Height(rear.x)+.03f),Mathf.Abs(front.y-FrontRenderedRadius-track.Height(front.x)+.03f));
 }
 static Vector3 RenderedCentre(Transform wheel)
 {
  foreach(var r in wheel.GetComponentsInChildren<SpriteRenderer>())if(r.enabled&&r.sprite)return r.transform.TransformPoint(r.sprite.bounds.center);
  return wheel.position;
 }
 float RenderedRadius(Transform wheel,float fallback)
 {
  foreach(var r in wheel.GetComponentsInChildren<SpriteRenderer>())
   if(r.enabled&&r.sprite)
   {
    float ratio=1;
    if(wheelSprites!=null)for(int i=0;i<wheelSprites.Length;i++)if(wheelSprites[i]==r.sprite){ratio=visibleRatios[i];break;}
    return r.sprite.bounds.extents.x*Mathf.Abs(r.transform.lossyScale.x)*ratio;
   }
  return fallback;
 }
}
static class RRMudQuarryReady {public static bool DataIsReadyLocal(this RRCustomTrack t)=>t&&t.Data!=null;}

