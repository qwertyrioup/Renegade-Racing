using UnityEngine;
using UnityEngine.UI;
namespace RR.Frontend
{
    // Stencil follows the authored cut corner, rather than the bounding rectangle.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class GarageCardClip : MaskableGraphic
    {
        public static bool Contains(Vector2 uv) => uv.x>=0 && uv.y>=0 && uv.x<=1 && uv.y<=1 && (uv.y<=.75f || uv.x>=(uv.y-.75f)*.6f);
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;
            foreach(var p in new[]{new Vector2(0,0),new Vector2(1,0),new Vector2(1,1),new Vector2(.15f,1),new Vector2(0,.75f)})vh.AddVert(r.min+Vector2.Scale(p,r.size),color,Vector2.zero);
            vh.AddTriangle(0,1,2);vh.AddTriangle(0,2,3);vh.AddTriangle(0,3,4);
        }
    }
}
