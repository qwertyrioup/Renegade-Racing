using UnityEngine;

// A camera-space sky must cover the viewport as the original race camera zooms.
[DefaultExecutionOrder(30)]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class RRViewportBackdrop : MonoBehaviour
{
    public Camera view;
    private SpriteRenderer image;
    private void Awake() => image=GetComponent<SpriteRenderer>();
    private void LateUpdate()
    {
        if(!view||!image.sprite)return;
        Vector2 size=image.sprite.bounds.size;
        float height=2*view.orthographicSize+.02f;
        transform.localScale=new Vector3((2*view.orthographicSize*view.aspect+.02f)/size.x,height/size.y,1);
        Vector3 position=transform.localPosition;
        transform.localPosition=new Vector3(0,0,position.z);
    }
}
