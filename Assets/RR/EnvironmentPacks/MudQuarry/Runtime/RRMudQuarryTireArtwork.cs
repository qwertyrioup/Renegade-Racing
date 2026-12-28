using UnityEngine;
using System.Collections;
public sealed class RRMudQuarryTireArtwork:MonoBehaviour
{
 public Sprite[] sprites;public Vector2[] ratios;
 IEnumerator Start()
 {
  yield return null;
  foreach(var r in GetComponentsInChildren<SpriteRenderer>())
  {
   if(!r.enabled||!r.sprite)continue;
   for(int i=0;i<sprites.Length;i++)if(r.sprite==sprites[i])
   {
    var scale=r.transform.localScale;scale.x/=ratios[i].x;scale.y/=ratios[i].y;r.transform.localScale=scale;break;
   }
  }
 }
}
