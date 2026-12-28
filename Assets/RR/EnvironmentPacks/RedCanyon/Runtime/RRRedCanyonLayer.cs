using UnityEngine;

// Illustrated mesas retain their aspect. Bottom-row skirts continue the horizon
// below the screen, so a cropped sheet never becomes a floating rectangle.
[DefaultExecutionOrder(25)]
public class RRRedCanyonLayer : MonoBehaviour
{
    public Camera view;
    public Sprite art, skirt;
    public float width=20, bottom=-2, parallax=.1f;
    public float tileOverlap;
    public int order=-100;
    public Color tint=Color.white;
    private SpriteRenderer[] tops, bottoms;
    private void Awake()
    {
        tops=new SpriteRenderer[5];bottoms=new SpriteRenderer[5];
        // Overlap the filtered outer texels so no distant layer shows between tiles.
        float tiledWidth=width+tileOverlap;
        for(int i=0;i<5;i++)
        {
            tops[i]=Create(art,order);bottoms[i]=Create(skirt,order);
            float artScale=width/art.bounds.size.x;
            tops[i].transform.localScale=new Vector3(tiledWidth/art.bounds.size.x,artScale,artScale);
            bottoms[i].transform.localScale=new Vector3(tiledWidth/skirt.bounds.size.x,40/skirt.bounds.size.y,1);
        }
    }
    private SpriteRenderer Create(Sprite sprite,int drawOrder)
    {
        var sr=new GameObject("Mesa layer piece").AddComponent<SpriteRenderer>();sr.transform.SetParent(transform,false);
        sr.sprite=sprite;sr.sortingOrder=drawOrder;sr.color=tint;return sr;
    }
    private void LateUpdate()
    {
        Vector3 c=view.transform.position;float origin=c.x*(1-parallax);int centre=Mathf.FloorToInt((c.x-origin)/width);
        float h=width*art.bounds.size.y/art.bounds.size.x;
        for(int i=0;i<5;i++)
        {
            int j=centre+i-2;float x=origin+j*width;bool flip=(j&1)!=0;
            tops[i].flipX=bottoms[i].flipX=flip;
            tops[i].transform.position=new Vector3(x,c.y+bottom+h/2,0);
            bottoms[i].transform.position=new Vector3(x,c.y+bottom-20,0);
        }
    }
}
