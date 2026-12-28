using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class RedCanyonTests
{
    public static int[] Levels={19,20,21};
    private static string ScenePath(int n)=>Directory.GetFiles("Assets/RR/Scenes/Custom",$"Level{n}_*.unity").Single().Replace('\\','/');
    [UnityTest,Timeout(180000)]
    public IEnumerator DriveFromGridThroughAllCheckpointsToFinish([ValueSource(nameof(Levels))] int level)
    {
        yield return SceneManager.LoadSceneAsync(ScenePath(level));
        if(File.Exists($"Diagnostics/RedCanyon/Level{level}-outcome.txt"))File.Delete($"Diagnostics/RedCanyon/Level{level}-outcome.txt");
        var course=Object.FindAnyObjectByType<RRRedCanyonCourse>();var track=course.track;var p=track.player;
        var rivals=Object.FindObjectsByType<RRRedCanyonRival>(FindObjectsSortMode.None);
        Assert.That(rivals.Length,Is.EqualTo(6));
        Assert.That(Object.FindObjectsByType<RRReplayGhost>(FindObjectsSortMode.None).All(r=>r is RRRedCanyonRival && !r.recording && !r.recording2 && !r.recording3),Is.True,"No original recording may run on new geometry.");
        Assert.That(Object.FindObjectsByType<RRCheckpoint>(FindObjectsSortMode.None).Length,Is.EqualTo(track.Data.checkpoints.Length));
        Assert.That(Object.FindObjectsByType<RRFinishTrigger>(FindObjectsSortMode.None).Length,Is.EqualTo(1));
        Assert.That(Object.FindObjectsByType<RRCoin>(FindObjectsSortMode.None).Length,Is.EqualTo(track.Data.coins.Length));
        Assert.That(track.hud.pickupSound.clip.name,Is.EqualTo("collectCoin"));
        Assert.That(track.hud.startTick.name,Is.EqualTo("start_a"));Assert.That(track.hud.startGo.name,Is.EqualTo("start_b"));
        Assert.That(GameObject.Find("Original start flag").GetComponent<SpriteRenderer>().sprite.name,Does.Contain("checkeredFlag"));
        Assert.That(GameObject.Find("Original arrival flag").GetComponent<SpriteRenderer>().bounds.size.x,Is.EqualTo(.64f).Within(.001f));
        foreach(var cone in Object.FindObjectsByType<RRTrafficCone>(FindObjectsSortMode.None))
        {
            Assert.That(cone.GetComponent<SpriteRenderer>().sprite.name,Does.Contain("trafficCone"));
            Assert.That((cone.transform.localScale-Vector3.one).sqrMagnitude,Is.LessThan(.00000001f),"Native cone scale, allowing transform reparenting roundoff.");
            Assert.That(cone.solid,Is.Not.Null);Assert.That(cone.player,Is.SameAs(p));
        }
        foreach(var edge in Object.FindObjectsByType<EdgeCollider2D>(FindObjectsSortMode.None))
            foreach(var point in edge.points)Assert.That(point.y,Is.EqualTo(track.Height(point.x)).Within(.0001f));
        foreach(var gap in course.gaps)
        {
            float x=(gap.start+gap.end)/2;
            Assert.That(Physics2D.RaycastAll(new Vector2(x,track.Height(x)+10),Vector2.down,80)
                .Any(h=>!h.collider.isTrigger && !h.collider.attachedRigidbody),Is.False,"The depicted canyon gap must contain no hidden support collider.");
        }
        foreach(var renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            foreach(var material in renderer.sharedMaterials.Where(m=>m))Assert.That(material.shader.isSupported,Is.True);
        yield return new WaitForSeconds(.6f);
        foreach(var rival in rivals)
            Assert.That(Mathf.Abs(rival.rearWheel.position.y-rival.rearRadius-track.Height(rival.rearWheel.position.x)),Is.LessThan(.1f),"Rival wheel must sit on its actual road, with pixel-to-world radius conversion.");
        Capture(level,"grid");
        yield return new WaitUntil(()=>p.RaceStarted);
        int recoveries=0;p.Recovering+=_=>recoveries++;float furthest=p.body.position.x;int stalled=0,lastJump=-1000;bool middle=false,gapAirborne=false,bridgeView=false,bridgeCrossing=false;
        var trace=new System.Text.StringBuilder("seconds,x,y,vx,vy,angle,grounded,checkpoints,coins\n");
        var crossedGaps=new System.Collections.Generic.HashSet<int>();
        try
        {
            Time.timeScale=8;RRMobileControls.Accelerate=true;
            int tick;
            for(tick=0;tick<18000&&!p.RaceFinished;tick++)
            {
                float x=p.body.position.x;
                if(x>furthest+.05f){furthest=x;stalled=0;}else stalled++;
                float target=Mathf.Atan2(track.Height(x+.7f)-track.Height(x-.7f),1.4f)*Mathf.Rad2Deg;
                if(!p.Grounded)
                {
                    target=Mathf.Clamp(Mathf.Atan2(p.body.linearVelocity.y,Mathf.Max(.5f,p.body.linearVelocity.x))*Mathf.Rad2Deg,-25,25);
                    if(!course.InGap(x) && p.body.position.y-track.Height(x)<1.1f)target=Mathf.Atan2(track.Height(x+.7f)-track.Height(x-.7f),1.4f)*Mathf.Rad2Deg;
                }
                float error=Mathf.DeltaAngle(p.body.rotation+p.body.angularVelocity*.1f,target);
                RRMobileControls.TiltLeft=error>10;RRMobileControls.TiltRight=error< -10;
                if(p.Grounded && stalled>90 && Mathf.Abs(p.body.linearVelocity.x)<.5f && tick-lastJump>120){RRMobileControls.RequestJump();lastJump=tick;}
                if(!middle && x>track.Data.finish.x*.5f){Capture(level,"mid-course");middle=true;}
                if(!bridgeView && course.bridgeTo > course.bridgeFrom && x>course.bridgeFrom-2)
                {
                    var cam=Camera.main;var pose=cam.transform.position;float zoom=cam.orthographicSize;
                    cam.transform.position=new Vector3((course.bridgeFrom+course.bridgeTo)/2,track.Height((course.bridgeFrom+course.bridgeTo)/2)-2,-10);cam.orthographicSize=7;
                    Capture(level,"bridge-overview");cam.transform.position=pose;cam.orthographicSize=zoom;bridgeView=true;
                }
                if(!bridgeCrossing && course.bridgeTo > course.bridgeFrom &&
                   x > (course.bridgeFrom + course.bridgeTo) * .5f)
                {
                    Capture(level,"bridge-crossing");
                    bridgeCrossing=true;
                }
                for(int g=0;g<course.gaps.Length;g++)
                    if(x>course.gaps[g].start && x<course.gaps[g].end && !p.Grounded && crossedGaps.Add(g))
                    {
                        gapAirborne=true;
                        Capture(level,$"gap-{g+1}");
                    }
                if(tick%60==0)trace.AppendLine(System.FormattableString.Invariant($"{tick/60f:F2},{x:F3},{p.body.position.y:F3},{p.body.linearVelocity.x:F3},{p.body.linearVelocity.y:F3},{p.body.rotation:F1},{p.Grounded},{course.CheckpointContacts},{track.hud.coins}"));
                yield return new WaitForFixedUpdate();
            }
            Capture(level,p.RaceFinished?"finish":"stalled");
            Directory.CreateDirectory("Diagnostics/RedCanyon");File.WriteAllText($"Diagnostics/RedCanyon/Level{level}-drive.csv",trace.ToString());
            Assert.That(p.RaceFinished,Is.True,$"Furthest {furthest}, recoveries {recoveries}, pose {p.body.position}");
            Assert.That(recoveries,Is.Zero,"The controls-only driver must clear the course without recovery.");
            Assert.That(crossedGaps.Count,Is.EqualTo(course.gaps.Length),"Physically cross every authored gap airborne.");
            Assert.That(course.CheckpointContacts,Is.EqualTo(track.Data.checkpoints.Length));Assert.That(course.FinishContacts,Is.EqualTo(1));
            Assert.That(track.hud.coins,Is.GreaterThan(0),"Driving should collect safe-line coins.");
            float deadline=Time.time+120;
            while((!track.hud.finished || rivals.Any(r=>!r.Finished)) && Time.time<deadline)yield return new WaitForFixedUpdate();
            Assert.That(track.hud.finished,Is.True);Assert.That(track.hud.music.clip.name,Is.EqualTo("levelCompleteMusic"));
            Assert.That(rivals.All(r=>r.Finished),Is.True,"Six new-route rivals must finish.");
            Assert.That(rivals.All(r=>r.GapCrossings>=(course.gaps?.Length??0) && r.UnsafeLandings==0),Is.True,
                "Rivals must cross every real gap above the landing, without snapping up from below the road. " + string.Join("; ",rivals.Select(r=>$"{r.name}: gaps={r.GapCrossings}, unsafe={r.UnsafeLandings}, lastGap={r.LastUnsafeGap}")));
            Assert.That(rivals.All(r=>r.GetComponent<AudioSource>().clip && r.GetComponent<AudioSource>().isPlaying),Is.True);
            if(level==21)Assert.That(gapAirborne,Is.True,"Actual physical airborne crossing is required.");
            File.WriteAllText($"Diagnostics/RedCanyon/Level{level}-outcome.txt",$"Actual controls-only finish. Checkpoints {course.CheckpointContacts}. Coins {track.hud.coins}. Recoveries {recoveries}. Finish contacts {course.FinishContacts}. Airborne gap crossing {gapAirborne}. Six rivals finished.\n");
        }
        finally{Time.timeScale=1;RRMobileControls.Accelerate=RRMobileControls.Brake=RRMobileControls.TiltLeft=RRMobileControls.TiltRight=false;RRMobileControls.ConsumeJump();}
    }

    [UnityTest,Timeout(90000)]
    public IEnumerator DesertLaunchAllowsARealFrontflip([ValueSource(nameof(Levels))] int level)=> DriveStuntAndLand(level, true, 1);
    [UnityTest,Timeout(90000)]
    public IEnumerator DesertLaunchAllowsARealBackflip([ValueSource(nameof(Levels))] int level)=> DriveStuntAndLand(level, false, 1);
    [UnityTest,Timeout(120000)]
    public IEnumerator CurvedBowlLaunchAllowsFrontflip([ValueSource(nameof(Levels))] int level)=> DriveStuntAndLand(level, true, 1, "triple-backflip");

    [UnityTest,Timeout(180000)]
    public IEnumerator OptionalDoubleBackflip([ValueSource(nameof(Levels))] int level) => DriveStuntAndLand(level, false, 2);

    [UnityTest,Timeout(180000)]
    public IEnumerator OptionalDoubleFrontflip([ValueSource(nameof(Levels))] int level) => DriveStuntAndLand(level, true, 2);

    [UnityTest,Timeout(180000)]
    public IEnumerator OptionalTripleBackflip([ValueSource(nameof(Levels))] int level) => DriveStuntAndLand(level, false, 3);

    [UnityTest,Timeout(180000)]
    public IEnumerator OptionalTripleFrontflip([ValueSource(nameof(Levels))] int level) => DriveStuntAndLand(level, true, 3);

    private IEnumerator DriveStuntAndLand(int level, bool forward, int turns, string stuntId = null)
    {
        yield return SceneManager.LoadSceneAsync(ScenePath(level));
        var course = Object.FindAnyObjectByType<RRRedCanyonCourse>();
        var track = course.track;
        var player = track.player;
        string direction = forward ? "front" : "back";
        stuntId ??= "triple-" + direction + "flip";
        var stunt = course.stunts.Single(s => s.id == stuntId);
        float sign = forward ? -1 : 1;
        int recoveries = 0;
        player.Recovering += _ => recoveries++;
        yield return new WaitUntil(() => player.RaceStarted);
        try
        {
            Time.timeScale = 8;
            RRMobileControls.Accelerate = true;
            for (int tick = 0; tick < 10000 &&
                (player.body.position.x < stunt.launch_x - .25f || player.Grounded); tick++)
            {
                float x = player.body.position.x;
                float target = Mathf.Atan2(track.Height(x + .7f) - track.Height(x - .7f), 1.4f) * Mathf.Rad2Deg;
                if (!player.Grounded && (course.InGap(x) || player.body.position.y - track.Height(x) >= 1.1f))
                    target = Mathf.Clamp(Mathf.Atan2(player.body.linearVelocity.y,
                        Mathf.Max(.5f, player.body.linearVelocity.x)) * Mathf.Rad2Deg, -25, 25);
                float error = Mathf.DeltaAngle(player.body.rotation + player.body.angularVelocity * .1f, target);
                RRMobileControls.TiltLeft = error > 10;
                RRMobileControls.TiltRight = error < -10;
                yield return new WaitForFixedUpdate();
            }
            Vector2 launch = player.body.position;
            Vector2 launchVelocity = player.body.linearVelocity;
            Assert.That(launch.x, Is.InRange(stunt.launch_x - .25f, stunt.landing_start));
            float startAngle = player.body.rotation;
            float previousAngle = startAngle;
            float rotation = 0;
            float peakRotation = 0;
            float peakAngularSpeed = 0;
            Vector2 lastAirVelocity = launchVelocity;
            float airTime = 0;
            float landingSlope = Mathf.Atan2(track.Height(stunt.landing_start + 7) -
                track.Height(stunt.landing_start + 6), 1) * Mathf.Rad2Deg;
            float fullRotation = turns * 360;
            float targetRotation = fullRotation + sign * Mathf.DeltaAngle(startAngle, landingSlope);
            string expectedCue = (forward ? "FRONT FLIP" : "BACK FLIP") + (turns == 1 ? "!" : $" x{turns}");
            bool stuntCue = false;
            player.Stunt += cue => stuntCue |= cue == expectedCue;
            while (!player.Grounded && airTime < 8 && recoveries == 0)
            {
                float speed = player.body.angularVelocity * sign;
                peakAngularSpeed = Mathf.Max(peakAngularSpeed, Mathf.Abs(speed));
                lastAirVelocity = player.body.linearVelocity;
                float acceleration = player.car.angularVelocity * Time.fixedDeltaTime *
                    RRVehicleController.AreaScale / player.body.inertia * Mathf.Rad2Deg;
                float stopping = speed * Mathf.Abs(speed) / (2 * Mathf.Max(1, acceleration));
                float target = peakRotation < fullRotation ? Mathf.Max(fullRotation + 10, targetRotation) : targetRotation;
                float command = target - rotation - stopping;
                RRMobileControls.TiltLeft = sign * command > 3;
                RRMobileControls.TiltRight = sign * command < -3;
                yield return new WaitForFixedUpdate();
                rotation += sign * Mathf.DeltaAngle(previousAngle, player.body.rotation);
                peakRotation = Mathf.Max(peakRotation, rotation);
                previousAngle = player.body.rotation;
                airTime += Time.fixedDeltaTime;
            }
            string label = turns == 3 ? "triple-" + direction :
                direction + (turns == 2 ? "-double-" : "-single-") + stuntId;
            Capture(level, label + "-landing");
            File.WriteAllText($"Diagnostics/RedCanyon/Level{level}-{label}.txt",
                $"Launch {launch}, velocity {launchVelocity}, airtime {airTime:F2}s, " +
                $"peak rotation {peakRotation:F0} deg, touchdown rotation {rotation:F0} deg, cue {stuntCue}, " +
                $"peak angular speed {peakAngularSpeed:F0} deg/s, landing {player.body.position}, " +
                $"last airborne velocity {lastAirVelocity}, angle {player.body.rotation:F0} deg, " +
                $"grounded {player.Grounded}, recoveries {recoveries}");
            Assert.That(stuntCue, Is.True, "The stunt counter must award the requested number of flips.");
            Assert.That(peakRotation, Is.GreaterThanOrEqualTo(fullRotation), "Complete every physical rotation before touchdown.");
            Assert.That(player.Grounded, Is.True);
            Assert.That(player.body.position.x, Is.InRange(stunt.landing_start, stunt.landing_end));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(landingSlope, player.body.rotation)), Is.LessThan(40));
            RRMobileControls.TiltLeft = RRMobileControls.TiltRight = false;
            for (int i = 0; i < 45; i++) yield return new WaitForFixedUpdate();
            Assert.That(recoveries, Is.Zero);
            Assert.That(player.body.position.x, Is.GreaterThan(stunt.landing_start + .5f));
        }
        finally
        {
            Time.timeScale = 1;
            RRMobileControls.Accelerate = RRMobileControls.Brake =
                RRMobileControls.TiltLeft = RRMobileControls.TiltRight = false;
            RRMobileControls.ConsumeJump();
        }
    }

    [UnityTest,Timeout(90000)]
    public IEnumerator ActualLandingChassisAndOriginalConeContacts([ValueSource(nameof(Levels))] int level)
    {
        yield return SceneManager.LoadSceneAsync(ScenePath(level));var t=Object.FindAnyObjectByType<RRCustomTrack>();var p=t.player;
        yield return new WaitUntil(()=>p.RaceStarted);
        var effects=p.GetComponent<RRVehicleEffects>();var bodyImpact=p.body.GetComponent<RRAsphaltImpact>();
        Assert.That(bodyImpact.output,Is.SameAs(effects.effectsSound));Assert.That(bodyImpact.clip,Is.Not.Null);
        Assert.That(p.rear.Body.GetComponent<RRAsphaltImpact>().clip.name,Is.EqualTo("tireImpact"));
        try
        {
            Time.timeScale=8;RRMobileControls.Accelerate=false;
            p.body.freezeRotation=true;
            foreach(var b in p.GetComponentsInChildren<Rigidbody2D>()){b.position+=Vector2.up*9;b.linearVelocity=Vector2.zero;b.angularVelocity=0;}
            bool landed=false;
            for(int i=0;i<240;i++){yield return new WaitForFixedUpdate();if(i>60 && p.Grounded){landed=true;break;}}
            Assert.That(landed,Is.True,"Actual wheel landing on new road.");
            p.body.freezeRotation=false;p.ResetCar();
            var centre=p.body.position;var bodies=p.GetComponentsInChildren<Rigidbody2D>();
            var offsets=bodies.Select(b=>b.position-centre).ToArray();
            for(int i=0;i<bodies.Length;i++)
            {
                bodies[i].position=centre+Vector2.up*3-offsets[i];bodies[i].rotation+=180;
                bodies[i].linearVelocity=Vector2.zero;bodies[i].angularVelocity=0;
            }
            p.body.freezeRotation=true;Physics2D.SyncTransforms();
            int before=bodyImpact.DustBursts;
            for(int i=0;i<180 && bodyImpact.DustBursts==before;i++)yield return new WaitForFixedUpdate();
            Assert.That(bodyImpact.DustBursts,Is.GreaterThan(before),"Actual upside-down chassis contact must emit its road dust burst.");
            Capture(level,"chassis-contact");p.body.freezeRotation=false;p.ResetCar();
            var cone=Object.FindObjectsByType<RRTrafficCone>(FindObjectsSortMode.None).OrderBy(c=>c.transform.position.x).First();
            int initialSounds=cone.MaterialSoundsPlayed;float coneX=cone.transform.position.x;
            RRMobileControls.Accelerate=true;
            for(int i=0;i<2400 && cone.MaterialSoundsPlayed==initialSounds;i++)yield return new WaitForFixedUpdate();
            Assert.That(cone.MaterialSoundsPlayed,Is.GreaterThan(initialSounds),"Drive into the original cone: its original material cue must trigger.");
            Assert.That(cone.transform.position.x,Is.GreaterThan(coneX-.5f));
            Capture(level,"cone-contact");
        }
        finally{p.body.freezeRotation=false;Time.timeScale=1;RRMobileControls.Accelerate=RRMobileControls.Brake=RRMobileControls.TiltLeft=RRMobileControls.TiltRight=false;RRMobileControls.ConsumeJump();}
    }

    [UnityTest]
    public IEnumerator OriginalCoinRealContactPaysOnceAfterRestart([ValueSource(nameof(Levels))] int level)
    {
        for(int restart=0;restart<2;restart++)
        {
            yield return SceneManager.LoadSceneAsync(ScenePath(level));var t=Object.FindAnyObjectByType<RRCustomTrack>();
            var coin=Object.FindObjectsByType<RRCoin>(FindObjectsSortMode.None).OrderBy(c=>c.transform.position.x).First();
            var art=coin.GetComponent<SpriteRenderer>();
            var camera=Camera.main;
            // Hold the test camera on the coin while its visibility-gated spin runs.
            t.hud.enabled=false;
            camera.transform.position=new Vector3(coin.transform.position.x,coin.transform.position.y,-10);
            Capture(level,"coin-before-pickup");
            var originalFrame=art.sprite;
            Assert.That(art.bounds.size.x,Is.EqualTo(.24f).Within(.001f));
            float spinDeadline=Time.realtimeSinceStartup+.75f;
            while(Time.realtimeSinceStartup<spinDeadline && art.sprite==originalFrame)yield return null;
            t.hud.enabled=true;
            Assert.That(art.sprite,Is.Not.SameAs(originalFrame),"Visible authored coin animates through its spin frames.");
            Vector2 delta=(Vector2)coin.transform.position-t.player.body.position;
            foreach(var b in t.player.GetComponentsInChildren<Rigidbody2D>()){b.position+=delta;b.linearVelocity=Vector2.zero;b.angularVelocity=0;}
            Physics2D.SyncTransforms();for(int i=0;i<5;i++)yield return new WaitForFixedUpdate();
            Assert.That(t.hud.coins,Is.EqualTo(1));Assert.That(coin.GetComponent<Collider2D>().enabled,Is.False);
            Assert.That(coin.GetComponentsInChildren<SpriteRenderer>().Length,Is.EqualTo(9));
            Assert.That(t.hud.pickupSound.clip.name,Is.EqualTo("collectCoin"));
            Assert.That(t.hud.pickupSound.isPlaying,Is.True);
            camera.transform.position=new Vector3(coin.transform.position.x,coin.transform.position.y,-10);
            Capture(level,"coin-pickup");
            yield return new WaitForSeconds(.1f);Assert.That(t.hud.coins,Is.EqualTo(1));
            // Separate contact fixture: cross the original checkpoint sensor and
            // verify that the unchanged recovery implementation actually stores it.
            var checkpoint=Object.FindObjectsByType<RRCheckpoint>(FindObjectsSortMode.None).OrderBy(c=>c.position.x).First();
            Vector2 cpDelta=checkpoint.position-t.player.body.position;
            foreach(var b in t.player.GetComponentsInChildren<Rigidbody2D>()){b.position+=cpDelta;b.linearVelocity=Vector2.zero;b.angularVelocity=0;}
            Physics2D.SyncTransforms();for(int i=0;i<4;i++)yield return new WaitForFixedUpdate();
            t.player.ResetCar();
            Assert.That(Vector2.Distance(t.player.body.position,checkpoint.position),Is.LessThan(.001f),"Original checkpoint must determine recovery location.");
            Assert.That(t.hud.coins,Is.EqualTo(1));
        }
    }
    private static void Capture(int level,string label)
    {
        Directory.CreateDirectory("Diagnostics/RedCanyon");var c=Camera.main;var rt=new RenderTexture(1280,720,24);var old=c.targetTexture;var active=RenderTexture.active;
        c.targetTexture=rt;c.Render();RenderTexture.active=rt;var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes($"Diagnostics/RedCanyon/Level{level}-{label}.jpg",image.EncodeToJPG(90));
        c.targetTexture=old;RenderTexture.active=active;Object.Destroy(image);rt.Release();Object.Destroy(rt);
    }
}
