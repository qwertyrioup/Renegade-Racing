using UnityEngine;
using UnityEngine.UI;

namespace RR.Frontend
{
    // The original 110x68 card outline, drawn independently of its dark ink texture.
    // A standard UI Outline multiplies that texture and cannot turn black ink white.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class GarageCardSelection : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();var rect=rectTransform.rect;
            var authored=new[]{new Vector2(1.25f,1.15f),new Vector2(108.4f,1.15f),
                new Vector2(108.4f,66.5f),new Vector2(16.85f,66.5f),new Vector2(1.25f,51.15f)};
            for(int i=0;i<authored.Length;i++)authored[i]=rect.min+Vector2.Scale(authored[i],new Vector2(rect.width/110,rect.height/68));
            Draw(vertices,authored,7,.18f);Draw(vertices,authored,2.5f,.95f);
        }
        private void Draw(VertexHelper vertices,Vector2[] points,float width,float alpha)
        {
            for(int i=0;i<points.Length;i++)
            {
                Vector2 a=points[i],b=points[(i+1)%points.Length],normal=Vector2.Perpendicular(b-a).normalized*(width/2);
                int start=vertices.currentVertCount;var tint=color;tint.a*=alpha;
                foreach(var point in new[]{a-normal,a+normal,b+normal,b-normal})vertices.AddVert(point,tint,Vector2.zero);
                vertices.AddTriangle(start,start+1,start+2);vertices.AddTriangle(start+2,start+3,start);
            }
        }
    }
}
