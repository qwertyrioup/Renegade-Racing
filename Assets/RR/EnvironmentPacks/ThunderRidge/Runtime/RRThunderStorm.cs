using UnityEngine;

[DefaultExecutionOrder(30)]
public class RRThunderStorm : MonoBehaviour
{
    public RRCustomTrack track;
    public Camera view;
    public float intensity=.8f,fogStrength=.2f;
    public AudioSource rainSound;
    public RRLevelAmbience thunder;
    private SpriteRenderer fog;
    private Texture2D fogTexture;
    private Sprite fogSprite;
    private void Start()
    {
        fogTexture=new Texture2D(128,64,TextureFormat.RGBA32,false);
        for(int y=0;y<64;y++)for(int x=0;x<128;x++)
        {
            float band=Mathf.Pow(Mathf.Sin(y/63f*Mathf.PI),2);
            fogTexture.SetPixel(x,y,new Color(.65f,.73f,.79f,band*fogStrength*.6f));
        }
        fogTexture.Apply();
        fogSprite=Sprite.Create(fogTexture,new Rect(0,0,128,64),Vector2.one*.5f,100);
        fog=new GameObject("Local low drifting fog").AddComponent<SpriteRenderer>();fog.transform.SetParent(transform,false);fog.sprite=fogSprite;fog.sortingOrder=72;
    }
    private void LateUpdate()
    {
        if(!fog)return;
        Vector3 c=view.transform.position;
        fog.transform.position=new Vector3(c.x+Mathf.Sin(Time.time*.13f),c.y-1.4f,0);
        fog.transform.localScale=new Vector3(35/fogSprite.bounds.size.x,5/fogSprite.bounds.size.y,1);
    }
    private void OnDestroy()
    {
        if(fogSprite)Destroy(fogSprite);if(fogTexture)Destroy(fogTexture);
    }
}
