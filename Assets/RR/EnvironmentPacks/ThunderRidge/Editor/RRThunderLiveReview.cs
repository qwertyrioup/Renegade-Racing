using System.IO;
using UnityEditor;
using UnityEngine;

// Editor-only live inspection aid. Uses the same control buttons as a human;
// never changes position, velocity, physics, camera or saved scene state.
[InitializeOnLoad]
public static class RRThunderLiveReview
{
    private static bool driving;
    private static RRCustomTrack track;
    private static float endX;
    private static float progressX,progressTime,nextTrace,nextJump;
    private static double nextPoll;
    static RRThunderLiveReview()=>EditorApplication.update+=Update;
    private static void Update()
    {
        if(EditorApplication.isCompiling)return;
        const string job="Diagnostics/thunder-live-review.job";
        if(EditorApplication.timeSinceStartup>=nextPoll)
        {
            nextPoll=EditorApplication.timeSinceStartup+.2;
            if(File.Exists(job))
            {
                string command=File.ReadAllText(job).Trim();File.Delete(job);
                track=Object.FindAnyObjectByType<RRCustomTrack>();
                if(!EditorApplication.isPlaying || !track || track.Data.level_number<22 || track.Data.level_number>24)return;
                driving=command=="drive" || command=="race";
                if(driving)
                {
                    endX=command=="race"?track.Data.finish.x:Mathf.Min(track.Data.finish.x,track.player.body.position.x+65);
                    progressX=track.player.body.position.x;progressTime=Time.time;nextTrace=nextJump=0;
                    File.WriteAllText("Diagnostics/ThunderRidge/live-drive.csv","time,x,y,grounded,coins\n");
                    EditorApplication.isPaused=false;
                }
                else Release();
            }
        }
        if(!EditorApplication.isPlaying){if(driving)Release();return;}
        if(!driving || !track || EditorApplication.isPaused)return;
        var p=track.player;
        if(p.RaceFinished || p.body.position.x>=endX)
        {
            File.WriteAllText("Diagnostics/ThunderRidge/live-review-stop.txt",$"Actual live drive stopped at {p.body.position}, grounded={p.Grounded}, finished={p.RaceFinished}");
            Release();EditorApplication.isPaused=true;return;
        }
        RRMobileControls.Accelerate=true;
        float x=p.body.position.x;
        if(x>progressX+.1f){progressX=x;progressTime=Time.time;}
        if(Time.time-progressTime>3 && p.Grounded && Mathf.Abs(p.body.linearVelocity.x)<.5f && Time.time>nextJump)
        {RRMobileControls.RequestJump();nextJump=Time.time+2;}
        if(Time.time>nextTrace)
        {
            nextTrace=Time.time+1;
            File.AppendAllText("Diagnostics/ThunderRidge/live-drive.csv",System.FormattableString.Invariant($"{Time.time:F2},{x:F2},{p.body.position.y:F2},{p.Grounded},{track.hud.coins}\n"));
        }
        float target=Mathf.Atan2(track.Height(x+.7f)-track.Height(x-.7f),1.4f)*Mathf.Rad2Deg;
        if(!p.Grounded)target=Mathf.Clamp(Mathf.Atan2(p.body.linearVelocity.y,Mathf.Max(.5f,p.body.linearVelocity.x))*Mathf.Rad2Deg,-25,25);
        float error=Mathf.DeltaAngle(p.body.rotation+p.body.angularVelocity*.1f,target);
        RRMobileControls.TiltLeft=error>10;RRMobileControls.TiltRight=error< -10;
    }
    private static void Release()
    {
        driving=false;RRMobileControls.Accelerate=RRMobileControls.Brake=RRMobileControls.TiltLeft=RRMobileControls.TiltRight=false;
    }
}
