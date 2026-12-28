using UnityEngine;

// Isolated new-layout opponents use the established non-colliding rival/HUD
// contract. They follow the new road and make a ballistic crossing of its gap;
// no original recording coordinates or catch-up rules are edited or reused.
public class RRRedCanyonRival : RRReplayGhost
{
    public RRRedCanyonCourse course;
    public float gridX, cruiseSpeed=6;
    private float x,y,speed,vy,angle,spin;
    private Vector3 rearOffset,frontOffset;
    private bool jumping;
    public bool IsAirborne => jumping;
    private float gapEnd,gapStart;
    public int GapCrossings {get;private set;}
    public int UnsafeLandings {get;private set;}
    public float LastUnsafeGap {get;private set;}
    private AudioSource motor;
    public bool Finished {get;private set;}
    private void Awake()
    {
        x=gridX;rearOffset=rearWheel.localPosition;frontOffset=frontWheel.localPosition;
        motor=gameObject.AddComponent<AudioSource>();motor.clip=engineClip;motor.loop=true;motor.playOnAwake=false;
        if(motor.clip)motor.Play();
    }
    private void Update()
    {
        if(!course.track.DataIsReady())return;
        // Substeps keep a fast-forward test or a slow rendered frame from
        // skipping the wheel's first contact with a landing shoulder.
        float remaining=Time.deltaTime;
        while(remaining>0)
        {
            float step=Mathf.Min(1f/60,remaining);
            Advance(step);remaining-=step;
        }
    }
    private void Advance(float dt)
    {
        var track=course.track;
        float nextX=x;
        if(Time.timeSinceLevelLoad>=startDelay && !Finished)
        {
            float slope=(track.Height(x+.6f)-track.Height(x-.6f))/1.2f;
            // The route driver is a kinematic benchmark, not the player car.
            // Keep it near cruise speed over the authored kickers so every
            // generated gap remains crossable by all six rivals; a real car is
            // still limited by the unchanged vehicle physics.
            float desired=cruiseSpeed*Mathf.Clamp(1-slope*.06f,.88f,1.06f);
            if(!jumping)speed=Mathf.MoveTowards(speed,desired,dt*2);
            nextX=x+speed*dt;
            var gap=course.GapAt(nextX);
            if(!jumping && gap!=null && x<=gap.start)
            {
                jumping=true;gapStart=gap.start;gapEnd=gap.end;
                // One-sided take-off slope. Sampling across the gap would read
                // the removed cliff instead of the ramp the rival actually used.
                float takeoff=(track.Height(gap.start)-track.Height(gap.start-.8f))/.8f;
                vy=Mathf.Max(0,takeoff)*speed+1.2f;
            }
        }
        if(jumping)
        {
            vy-=track.hud.levelGravity*dt;y+=vy*dt;
            angle=Mathf.MoveTowardsAngle(angle,Mathf.Clamp(Mathf.Atan2(vy,speed)*Mathf.Rad2Deg,-25,25),dt*80);
            // Touchdown is a wheel reaching real road, not the body centre
            // reaching the edge or the rear wheel touching a virtual gap surface.
            TryLand(nextX,frontOffset,frontRadius);
            if(jumping)TryLand(nextX,rearOffset,rearRadius);
        }
        else y=PoseHeight(nextX,out angle);
        x=nextX;Finished|=x>=track.Data.finish.x+3;
        transform.SetPositionAndRotation(new Vector3(x,y),Quaternion.Euler(0,0,angle));
        spin-=speed*dt/Mathf.Max(.01f,rearRadius)*Mathf.Rad2Deg;
        rearWheel.rotation=frontWheel.rotation=Quaternion.Euler(0,0,spin);
        motor.volume=engineVolume*Mathf.Clamp01(1-Vector2.Distance(transform.position,track.player.body.position)/Mathf.Max(1,engineRadius));
        motor.pitch=Mathf.Clamp(.7f+speed*.07f,.7f,1.6f);
    }
    private float PoseHeight(float px,out float degrees)
    {
        var track=course.track;float rx=px+rearOffset.x,fx=px+frontOffset.x;
        bool rearMissing=course.InGap(rx),frontMissing=course.InGap(fx);
        if(rearMissing!=frontMissing)
        {
            float sx=rearMissing?fx:rx;
            var offset=rearMissing?frontOffset:rearOffset;
            float radius=rearMissing?frontRadius:rearRadius;
            degrees=Mathf.Atan2(track.Height(sx+.1f)-track.Height(sx-.1f),.2f)*Mathf.Rad2Deg;
            return track.Height(sx)+radius-(Quaternion.Euler(0,0,degrees)*offset).y;
        }
        float ry=track.Height(rx)+rearRadius,fy=track.Height(fx)+frontRadius;
        degrees=Mathf.Atan2(fy-ry,frontOffset.x-rearOffset.x)*Mathf.Rad2Deg;
        return (ry+fy)/2-(Quaternion.Euler(0,0,degrees)*((rearOffset+frontOffset)/2)).y;
    }
    private void TryLand(float px,Vector3 offset,float radius)
    {
        Vector3 point=new Vector3(px,y)+Quaternion.Euler(0,0,angle)*offset;
        if(point.x<gapEnd || course.InGap(point.x))return;
        float road=course.track.Height(point.x),penetration=road-(point.y-radius);
        if(penetration<0)return;
        if(penetration>.75f){UnsafeLandings++;LastUnsafeGap=gapStart;}
        angle=Mathf.Atan2(course.track.Height(point.x+.1f)-course.track.Height(point.x-.1f),.2f)*Mathf.Rad2Deg;
        y=road+radius-(Quaternion.Euler(0,0,angle)*offset).y;
        GapCrossings++;jumping=false;
    }
}

internal static class RRRedCanyonTrackReady
{
    internal static bool DataIsReady(this RRCustomTrack track)=>track && track.Data!=null;
}
