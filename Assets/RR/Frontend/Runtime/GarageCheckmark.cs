using UnityEngine;
using UnityEngine.UI;
namespace RR.Frontend
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class GarageCheckmark:MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;Vector2[] p={new Vector2(.12f,.48f),new Vector2(.39f,.20f),new Vector2(.90f,.82f)};
            for(int i=0;i<2;i++){var a=r.min+Vector2.Scale(p[i],r.size);var b=r.min+Vector2.Scale(p[i+1],r.size);var n=Vector2.Perpendicular(b-a).normalized*Mathf.Min(r.width,r.height)*.09f;int start=vh.currentVertCount;foreach(var v in new[]{a-n,a+n,b+n,b-n})vh.AddVert(v,new Color(.4f,1,.6f),Vector2.zero);vh.AddTriangle(start,start+1,start+2);vh.AddTriangle(start+2,start+3,start);}
        }
    }
}
