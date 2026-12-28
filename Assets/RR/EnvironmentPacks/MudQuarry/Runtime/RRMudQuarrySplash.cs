using UnityEngine;

// Original tire/contact/recovery effects remain separate; this adds wet-zone art only.
public sealed class RRMudQuarrySplash:MonoBehaviour
{
    public RRVehicleController player;
    public Sprite splash;
    public float fromX,toX,surfaceY;
    public int Bursts {get;private set;}
    SpriteRenderer[] pool;
    float[] started;
    Vector3[] velocities;
    float next;
    void Awake()
    {
        pool=new SpriteRenderer[8];started=new float[8];velocities=new Vector3[8];
        for(int i=0;i<pool.Length;i++)
        {pool[i]=new GameObject("Mud spray").AddComponent<SpriteRenderer>();pool[i].sprite=splash;pool[i].sortingOrder=90;pool[i].enabled=false;}
    }
    void Update()
    {
        for(int i=0;i<pool.Length;i++)
        {
            if(!pool[i].enabled)continue;
            float t=(Time.time-started[i])/.42f;if(t>=1){pool[i].enabled=false;continue;}
            pool[i].transform.position+=velocities[i]*Time.deltaTime;
            pool[i].color=new Color(1,1,1,1-t);
        }
        if(Time.time<next || !player.Grounded || Mathf.Abs(player.body.linearVelocity.x)<.5f)return;
        var wheel=player.rear.Body.position;
        if(wheel.x<fromX||wheel.x>toX||Mathf.Abs(wheel.y-player.rear.collider.radius-surfaceY)>.5f)return;
        next=Time.time+.1f;int index=Bursts++%pool.Length;
        var r=pool[index];r.enabled=true;r.color=Color.white;
        r.flipX=player.body.linearVelocity.x>0;
        float width=Random.Range(.5f,.9f);r.transform.localScale=Vector3.one*width/splash.bounds.size.x;
        r.transform.position=new Vector3(wheel.x,surfaceY+.14f,0);started[index]=Time.time;
        velocities[index]=new Vector3(-player.body.linearVelocity.x*.18f,.25f,0);
        player.GetComponent<RRVehicleEffects>().EmitTireGrass(new Vector2(wheel.x,surfaceY),.35f,0);
    }
    void OnDestroy(){if(pool!=null)foreach(var item in pool)if(item)Destroy(item.gameObject);}
}
