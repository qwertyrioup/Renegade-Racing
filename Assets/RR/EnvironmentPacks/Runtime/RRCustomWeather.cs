using UnityEngine;

public class RRCustomWeather : MonoBehaviour
{
    public RRCustomTrack track;
    public ParticleSystem rainNear, rainFar;
    public Sprite splashArt;
    public bool rainy;
    private float nextSplash;
    public int SplashCount { get; private set; }
    private void LateUpdate()
    {
        Vector3 c=Camera.main.transform.position;
        if(rainNear) rainNear.transform.position=new Vector3(c.x,c.y+6,0);
        if(rainFar) rainFar.transform.position=new Vector3(c.x,c.y+5,0);
        if(!rainy || !track.player.Grounded || Time.time<nextSplash || track.player.body.linearVelocity.magnitude<1) return;
        float x=track.player.body.position.x;
        foreach(var p in track.Data.puddles)
        {
            if(x<p.from_x || x>p.to_x) continue;
            nextSplash=Time.time+.12f; SplashCount++; track.PuddleSplashes++;
            Burst(new Vector2(x,track.Height(x)+.05f));
            var effects=track.player.GetComponent<RRVehicleEffects>();
            if(effects.splashSmall) effects.effectsSound.PlayOneShot(effects.splashSmall,.12f);
            break;
        }
    }
    public void Burst(Vector2 point)
    {
        var g=new GameObject("Local mud splash");g.transform.position=point;
        var r=g.AddComponent<SpriteRenderer>();r.sprite=splashArt;r.sortingOrder=87;
        g.AddComponent<RRCustomSplash>().art=r;
    }
}

public class RRCustomSplash : MonoBehaviour
{
    public SpriteRenderer art;
    private float age;
    private void Update()
    {
        age+=Time.deltaTime;
        float t=age/.38f;
        if(t>=1) {Destroy(gameObject);return;}
        float w=Mathf.Lerp(.3f,1.2f,t);
        transform.localScale=new Vector3(w/art.sprite.bounds.size.x,w*.55f/art.sprite.bounds.size.y,1);
        art.color=new Color(1,1,1,1-t);
    }
}
