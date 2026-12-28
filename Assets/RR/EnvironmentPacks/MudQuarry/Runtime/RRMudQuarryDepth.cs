using UnityEngine;

// Three illustrated backdrop planes. Gameplay art stays in world coordinates.
[DefaultExecutionOrder(25)]
public sealed class RRMudQuarryDepth:MonoBehaviour
{
    public Camera view;
    public Sprite art;
    public Material material;
    public float width=36, factor=.1f, centreY=1;
    public int order=-100;
    SpriteRenderer[] tiles;
    void Awake()
    {
        tiles=new SpriteRenderer[3];
        for(int i=0;i<3;i++)
        {
            var r=new GameObject("Depth illustration").AddComponent<SpriteRenderer>();r.transform.SetParent(transform,false);
            r.sprite=art;r.sharedMaterial=material;r.sortingOrder=order;
            r.transform.localScale=Vector3.one*(width/art.bounds.size.x);tiles[i]=r;
        }
    }
    void LateUpdate()
    {
        Vector3 c=view.transform.position;float origin=c.x*(1-factor);int tile=Mathf.FloorToInt((c.x-origin)/width);
        for(int i=0;i<3;i++)
        {
            int j=tile+i-1;
            // Mirror geometry: the custom alpha shader does not use SpriteRenderer's GPU flip property.
            float scale=width/art.bounds.size.x;
            tiles[i].transform.localScale=new Vector3((j&1)!=0?-scale:scale,scale,scale);
            tiles[i].transform.position=new Vector3(origin+j*width,c.y+centreY,0);
        }
    }
}
