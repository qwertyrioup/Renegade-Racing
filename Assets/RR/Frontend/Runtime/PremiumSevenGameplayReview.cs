using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace RR.Frontend
{
    // Explicit opt-in visual review on an existing native rig. Never changes its physics.
    public sealed class PremiumSevenGameplayReview:MonoBehaviour
    {
        public MeshRenderer Body {get;private set;}public SpriteRenderer Rear {get;private set;}public SpriteRenderer Front {get;private set;}
        public bool UsingAssembledFallback {get;private set;}
        RRVehicleController player;PremiumReviewCar car;Mesh mesh;MaterialPropertyBlock block;
        readonly List<(Renderer,bool)> hidden=new List<(Renderer,bool)>();
        public void Initialize(RRVehicleController p,PremiumReviewCar model,Material material)
        {
            player=p;car=model;
            // Prevent the original-car cosmetic loader adding a second body to this opt-in review rig.
            if(!p.GetComponent<ModernVehicleAppearance>())p.gameObject.AddComponent<ModernVehicleAppearance>();
            var flame=p.GetComponent<RRVehicleEffects>()?.turboFlame;
            foreach(var r in p.GetComponentsInChildren<SpriteRenderer>(true))if(r!=flame&&!r.name.ToLowerInvariant().Contains("turbo")){hidden.Add((r,r.enabled));r.enabled=false;}
            var body=new GameObject("Provisional premium review body",typeof(MeshFilter),typeof(MeshRenderer));body.transform.SetParent(p.body.transform,false);
            Body=body.GetComponent<MeshRenderer>();Body.sharedMaterial=material;Body.sortingOrder=32;
            mesh=new Mesh{name="Premium review cosmetic mesh"};body.GetComponent<MeshFilter>().sharedMesh=mesh;block=new MaterialPropertyBlock();
            Rear=Wheel(p.rear.Body.transform);Front=Wheel(p.front.Body.transform);SetSkin("default");
        }
        static SpriteRenderer Wheel(Transform parent){var o=new GameObject("Provisional premium wheel");o.transform.SetParent(parent,false);var r=o.AddComponent<SpriteRenderer>();r.sortingOrder=31;return r;}
        public void SetSkin(string id,bool forceAssembled=false)
        {
            var s=car.Skin(id);UsingAssembledFallback=forceAssembled||!s.body||!s.rear||!s.front;
            var sprite=UsingAssembledFallback?s.assembled:s.body;
            if(!sprite)throw new System.InvalidOperationException("Complete premium fallback missing: "+car.id+":"+id);
            Rear.enabled=Front.enabled=!UsingAssembledFallback;
            Rear.sprite=s.rear;Front.sprite=s.front;
            if(Rear.sprite)Rear.transform.localScale=new Vector3(player.rear.collider.radius*2/Rear.sprite.bounds.size.x,player.rear.collider.radius*2/Rear.sprite.bounds.size.y,1);
            if(Front.sprite)Front.transform.localScale=new Vector3(player.front.collider.radius*2/Front.sprite.bounds.size.x,player.front.collider.radius*2/Front.sprite.bounds.size.y,1);
            var model=new ModernVehicleVisual{rear=new ArtWheelArch{x=s.rearCenter.x,y=s.rearCenter.y,radius=s.rearRadius},front=new ArtWheelArch{x=s.frontCenter.x,y=s.frontCenter.y,radius=s.frontRadius}};
            Vector2 origin=UsingAssembledFallback?s.cropOrigin:Vector2.zero;
            float right=origin.x+sprite.rect.width,bottom=origin.y+sprite.rect.height;
            var xs=new[]{origin.x,s.rearCenter.x-s.rearRadius,s.rearCenter.x,s.rearCenter.x+s.rearRadius,s.frontCenter.x-s.frontRadius,s.frontCenter.x,s.frontCenter.x+s.frontRadius,right}.Where(x=>x>=origin.x&&x<=right).Distinct().OrderBy(x=>x).ToArray();
            var v=new Vector3[xs.Length*2];var uv=new Vector2[v.Length];var colors=new Color[v.Length];var triangles=new int[(xs.Length-1)*6];
            for(int i=0;i<xs.Length;i++)for(int j=0;j<2;j++)
            {
                float y=j==0?origin.y:bottom;int k=i*2+j;
                v[k]=model.Map(new Vector2(xs[i],y),player.rear.anchor,player.front.anchor,player.rear.collider.radius,player.front.collider.radius);
                uv[k]=new Vector2((sprite.rect.x+xs[i]-origin.x)/sprite.texture.width,(sprite.rect.y+sprite.rect.height-(y-origin.y))/sprite.texture.height);colors[k]=Color.white;
            }
            for(int i=0;i<xs.Length-1;i++){int k=i*6,n=i*2;triangles[k]=n;triangles[k+1]=n+1;triangles[k+2]=n+2;triangles[k+3]=n+2;triangles[k+4]=n+1;triangles[k+5]=n+3;}
            mesh.Clear();mesh.vertices=v;mesh.uv=uv;mesh.colors=colors;mesh.triangles=triangles;mesh.RecalculateBounds();
            block.SetTexture("_MainTex",sprite.texture);Body.SetPropertyBlock(block);
        }
        void OnDestroy(){foreach(var h in hidden)if(h.Item1)h.Item1.enabled=h.Item2;if(Rear)Destroy(Rear.gameObject);if(Front)Destroy(Front.gameObject);if(Body)Destroy(Body.gameObject);if(mesh)Destroy(mesh);}
    }
}
