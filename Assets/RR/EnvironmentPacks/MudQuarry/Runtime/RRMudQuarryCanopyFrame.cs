using UnityEngine;
[DefaultExecutionOrder(30)]
public sealed class RRMudQuarryCanopyFrame:MonoBehaviour
{
    public Camera view;public Sprite art;public float width=7;
    SpriteRenderer left,right;
    void Awake(){left=Create(false);right=Create(true);}
    SpriteRenderer Create(bool flip)
    {
        var r=new GameObject("Quarry canopy frame").AddComponent<SpriteRenderer>();r.transform.SetParent(transform,false);r.sprite=art;r.sortingOrder=40;r.flipX=flip;
        r.transform.localScale=Vector3.one*width/(art.rect.width/art.pixelsPerUnit);return r;
    }
    void LateUpdate()
    {
        var c=view.transform.position;float half=view.orthographicSize*view.aspect;
        left.transform.position=new Vector3(c.x-half+width*.3f,c.y+view.orthographicSize-1.1f,0);
        right.transform.position=new Vector3(c.x+half-width*.3f,c.y+view.orthographicSize-1.1f,0);
    }
}
