using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class ThunderRidgeTests
{
    public static int[] Levels={22,23,24};
    private static string ScenePath(int n)=>Directory.GetFiles("Assets/RR/Scenes/Custom",$"Level{n}_*.unity").Single().Replace('\\','/');
    [UnityTest]
    public IEnumerator VisualPolishReviewOnlyChangedCourses()
    {
        foreach(int level in Levels)
        {
            yield return SceneManager.LoadSceneAsync(ScenePath(level));
            yield return new WaitForSeconds(.25f);
            if(level>=22)
            {
                var details=new System.Text.StringBuilder();
                foreach(var layer in Object.FindObjectsByType<RRRedCanyonLayer>(FindObjectsSortMode.None))
                    details.AppendLine($"{layer.art.name}: {layer.art.texture.width}x{layer.art.texture.height}, {layer.art.texture.filterMode}, rect {layer.art.rect}");
                File.WriteAllText($"Diagnostics/ThunderRidge/Level{level}-texture-quality.txt",details.ToString());
                foreach(var tower in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Where(r=>r.name=="watchtower"))
                    Assert.That(Vector3.Dot(tower.transform.up,Vector3.up),Is.GreaterThan(.9999f),"Watchtowers must stand upright, including beside steep road approaches.");
            }
            var effects=Object.FindAnyObjectByType<RRVehicleEffects>();
            Assert.That(effects.grass.main.startLifetime.constantMax,Is.LessThanOrEqualTo(.45f));
            Assert.That(effects.grass.limitVelocityOverLifetime.enabled,Is.True);
            Assert.That(effects.grass.GetComponent<ParticleSystemRenderer>().sharedMaterial.mainTexture.name,Is.EqualTo("dust"));
            Capture(level,"polished-grid");
            var track=Object.FindAnyObjectByType<RRCustomTrack>();var camera=Camera.main;
            foreach(var footing in Object.FindObjectsByType<RRThunderPropFootprint>(FindObjectsSortMode.None))
            {
                var gaps=footing.contacts.Select(p=>footing.transform.TransformPoint(p)).Select(p=>p.y-track.Height(p.x)).ToArray();
                Assert.That(gaps.Max(),Is.LessThanOrEqualTo(.005f),footing.name+" has a floating visible foot.");
                Assert.That(gaps.Max(),Is.GreaterThan(-.05f),footing.name+" is buried too deeply.");
            }
            var foundation=Object.FindAnyObjectByType<RRThunderBridgeFoundation>();
            Assert.That(foundation,Is.Not.Null);Assert.That(foundation.visibleFeet.Length,Is.GreaterThan(8));
            var bankCollider=foundation.GetComponent<EdgeCollider2D>();
            foreach(var foot in foundation.visibleFeet)
            {
                var hit=Physics2D.RaycastAll(foot+Vector2.up*.25f,Vector2.down,.6f).FirstOrDefault(h=>h.collider==bankCollider);
                Assert.That(hit.collider,Is.Not.Null,"Every pictured bridge foot needs solid earth beneath it.");
                Assert.That(foot.y-hit.point.y,Is.LessThanOrEqualTo(.01f),"Bridge stone footing floats above the bank.");
            }
            Assert.That(Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Any(s=>s.name=="puddle_large"),Is.False);
            var hud=camera.GetComponent<RRCameraAndHUD>();hud.enabled=false;
            var course=track.GetComponent<RRRedCanyonCourse>();
            foreach(var rock in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Where(r=>r.name=="mossy_rocks"))
            {
                float x=rock.transform.position.x;
                Assert.That(course.gaps.Any(g=>x>g.start-2 && x<g.end+2),Is.False,"Rock overlaps a jump-gap edge.");
                Assert.That(track.Data.coins.Any(c=>Mathf.Abs(c.x-x)<1.2f && c.height_above_ground_m_proposed<1.5f),Is.False,"Rock obscures the coin path.");
                camera.orthographicSize=2;
                camera.transform.position=new Vector3(x,track.Height(x)+.6f,-10);yield return null;yield return null;
                Capture(level,"retained-rock-"+x.ToString("F0"));
            }
            foreach(float x in new[]{22f,25f,61f,track.Data.finish.x*.5f,course.bridgeFrom+2})
            {
                camera.transform.position=new Vector3(x,track.Height(x)+1.1f,-10);
                // Let camera-following parallax/weather settle before rendering
                // a diagnostic view. Instant camera teleports produce false seams.
                yield return null;yield return null;
                Capture(level,"polished-scenery-"+x.ToString("F0"));
            }
            float priorZoom=camera.orthographicSize;
            camera.orthographicSize=2;
            foreach(float x in new[]{31f,64f})
            {
                camera.transform.position=new Vector3(x,track.Height(x)+.6f,-10);yield return null;yield return null;
                Capture(level,"feet-closeup-"+x.ToString("F0"));
            }
            camera.orthographicSize=3;
            camera.transform.position=new Vector3(course.bridgeFrom+6,track.Height(course.bridgeFrom+6)-.5f,-10);
            yield return null;yield return null;Capture(level,"supported-bridge");
            camera.transform.position=new Vector3(70,track.Height(70)+7,-10);camera.orthographicSize=6;
            yield return null;yield return null;
            Capture(level,"airborne-background");camera.orthographicSize=priorZoom;
            hud.enabled=true;
            // Observe the actual tire emitter with its scene-local limits, not
            // an unrelated preview particle system. Physics is untouched.
            effects.EmitTireGrass(effects.player.rear.Body.position,2,0);
            yield return new WaitForSeconds(.12f);
            Capture(level,"polished-tire-spray");
        }
    }
    [UnityTest,Timeout(180000)]
    public IEnumerator DriveFromGridThroughAllCheckpointsToFinish([ValueSource(nameof(Levels))] int level)
    {
        yield return SceneManager.LoadSceneAsync(ScenePath(level));
        if(File.Exists($"Diagnostics/ThunderRidge/Level{level}-outcome.txt"))File.Delete($"Diagnostics/ThunderRidge/Level{level}-outcome.txt");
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
            foreach(var point in edge.points)Assert.That(point.y,Is.EqualTo(track.Height(point.x)-(edge.GetComponent<RRThunderBridgeFoundation>()?edge.GetComponent<RRThunderBridgeFoundation>().depth:0)).Within(.0001f));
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
        int recoveries=0;p.Recovering+=_=>recoveries++;float furthest=p.body.position.x;int stalled=0,lastJump=-1000;bool middle=false,gapAirborne=false,bridgeView=false;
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
                if(!bridgeView && x>course.bridgeFrom-2)
                {
                    var cam=Camera.main;var pose=cam.transform.position;float zoom=cam.orthographicSize;
                    cam.transform.position=new Vector3((course.bridgeFrom+course.bridgeTo)/2,track.Height((course.bridgeFrom+course.bridgeTo)/2)-2,-10);cam.orthographicSize=7;
                    Capture(level,"bridge-overview");cam.transform.position=pose;cam.orthographicSize=zoom;bridgeView=true;
                }
                if(course.InGap(x) && !p.Grounded){gapAirborne=true;if(tick%6==0)Capture(level,"gap-jump");}
                for(int g=0;g<course.gaps.Length;g++)if(x>course.gaps[g].start && x<course.gaps[g].end && !p.Grounded)crossedGaps.Add(g);
                if(tick%60==0)trace.AppendLine(System.FormattableString.Invariant($"{tick/60f:F2},{x:F3},{p.body.position.y:F3},{p.body.linearVelocity.x:F3},{p.body.linearVelocity.y:F3},{p.body.rotation:F1},{p.Grounded},{course.CheckpointContacts},{track.hud.coins}"));
                yield return new WaitForFixedUpdate();
            }
            Capture(level,p.RaceFinished?"finish":"stalled");
            var storm=Object.FindAnyObjectByType<RRThunderStorm>();var puddles=Object.FindAnyObjectByType<RRCustomWeather>();
            Assert.That(storm.thunder.lightning,Is.True);
            Assert.That(storm.thunder.minimumDelay,Is.EqualTo(.001f));Assert.That(storm.thunder.randomDelay,Is.EqualTo(10));
            Assert.That(storm.thunder.clips.Select(c=>c.name),Is.EquivalentTo(new[]{"thunder1","thunder2","thunder3","thunder4"}));
            // Read-only observation of the unchanged original component; do not
            // force its timer or call an artificial lightning event.
            float flashStart=(float)typeof(RRLevelAmbience).GetField("flashStart",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(storm.thunder);
            Assert.That(flashStart,Is.GreaterThan(0),"Original Level 2 lightning must actually run during the race.");
            Assert.That(storm.rainSound.isPlaying,Is.True);Assert.That(storm.rainSound.clip.name,Is.EqualTo("rain"));
            Assert.That(puddles.rainNear.isPlaying && puddles.rainFar.isPlaying,Is.True);
            Assert.That(puddles.rainy,Is.False,"The old flat splash-card effect must stay disabled in dirt levels.");
            Assert.That(Object.FindAnyObjectByType<RRThunderWetContacts>().ContactCount,Is.GreaterThan(0),"Actual wet ground contact must retain its small tire spray and cue.");
            Assert.That(Object.FindObjectsByType<RRCustomSplash>(FindObjectsSortMode.None).Length,Is.Zero,"No oversized splash cards should appear on the ground.");
            Directory.CreateDirectory("Diagnostics/ThunderRidge");File.WriteAllText($"Diagnostics/ThunderRidge/Level{level}-drive.csv",trace.ToString());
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
            if(course.gaps.Length>0)Assert.That(gapAirborne,Is.True,"Actual physical airborne crossing is required.");
            File.WriteAllText($"Diagnostics/ThunderRidge/Level{level}-outcome.txt",$"Actual controls-only finish. Checkpoints {course.CheckpointContacts}. Coins {track.hud.coins}. Recoveries {recoveries}. Finish contacts {course.FinishContacts}. Airborne gap crossing {gapAirborne}. Six rivals finished.\n");
        }
        finally{Time.timeScale=1;RRMobileControls.Accelerate=RRMobileControls.Brake=RRMobileControls.TiltLeft=RRMobileControls.TiltRight=false;RRMobileControls.ConsumeJump();}
    }

    [UnityTest,Timeout(90000)]
    public IEnumerator MudKickerAllowsARealFrontflip([ValueSource(nameof(Levels))] int level)=>FlipAndLand(level,true);
    [UnityTest,Timeout(90000)]
    public IEnumerator MudKickerAllowsARealBackflip([ValueSource(nameof(Levels))] int level)=>FlipAndLand(level,false);
    [UnityTest,Timeout(120000)]
    public IEnumerator CurvedBowlLaunchAllowsFrontflip([ValueSource(nameof(Levels))] int level)=>FlipAndLand(level,true,level==19?2:1);

    private IEnumerator FlipAndLand(int level,bool forward,int area=0)
    {
        yield return SceneManager.LoadSceneAsync(ScenePath(level));
        var c=Object.FindAnyObjectByType<RRRedCanyonCourse>();var p=c.track.player;
        yield return new WaitUntil(()=>p.RaceStarted);
        int recoveries=0;p.Recovering+=_=>recoveries++;
        float rotation=0,peak=0;bool landed=false;
        string kind=(area==0?"":"bowl-")+(forward?"front":"back");
        try
        {
            Time.timeScale=8;RRMobileControls.Accelerate=true;
            for(int i=0;i<12000 && (p.body.position.x<c.stunts[area].launch_x || !p.Grounded);i++)
            {
                if(area>0)
                {
                    float x=p.body.position.x;
                    float target=p.Grounded?Mathf.Atan2(c.track.Height(x+.7f)-c.track.Height(x-.7f),1.4f)*Mathf.Rad2Deg:
                        Mathf.Clamp(Mathf.Atan2(p.body.linearVelocity.y,Mathf.Max(.5f,p.body.linearVelocity.x))*Mathf.Rad2Deg,-25,25);
                    float error=Mathf.DeltaAngle(p.body.rotation+p.body.angularVelocity*.1f,target);
                    RRMobileControls.TiltLeft=error>10;RRMobileControls.TiltRight=error< -10;
                }
                yield return new WaitForFixedUpdate();
            }
            Assert.That(p.Grounded,Is.True,"Reach the takeoff through real driving.");
            RRMobileControls.TiltLeft=RRMobileControls.TiltRight=false;
            if(c.stunts[area].jump_input)RRMobileControls.RequestJump();
            for(int i=0;i<90 && p.Grounded;i++)yield return new WaitForFixedUpdate();
            Assert.That(p.Grounded,Is.False,"The original jump must leave the kicker.");
            float previous=p.body.rotation,sign=forward?-1:1;
            float targetRotation=area>0 && forward?365+Mathf.Repeat(previous,360):380;
            for(int tick=0;tick<360;tick++)
            {
                float speed=p.body.angularVelocity*sign;
                float acceleration=p.car.angularVelocity*Time.fixedDeltaTime*RRVehicleController.AreaScale/p.body.inertia*Mathf.Rad2Deg;
                float stopping=speed*Mathf.Abs(speed)/(2*Mathf.Max(1,acceleration));
                float command=targetRotation-rotation-stopping;
                RRMobileControls.TiltRight=forward?command>2:command< -2;
                RRMobileControls.TiltLeft=forward?command< -2:command>2;
                yield return new WaitForFixedUpdate();
                rotation+=sign*Mathf.DeltaAngle(previous,p.body.rotation);previous=p.body.rotation;
                if(tick%6==0 && rotation>150 && rotation<260)Capture(level,kind+"flip-airborne");
                peak=Mathf.Max(peak,p.body.position.y);
                if(p.Grounded){landed=true;break;}
            }
            Capture(level,kind+"flip-landing");
            File.WriteAllText($"Diagnostics/ThunderRidge/Level{level}-{kind}flip.txt",$"Rotation {rotation:F1}; landed {landed}; angle {p.body.rotation:F1}; x {p.body.position.x:F2}; peak {peak:F2}; recoveries {recoveries}; turbo {p.TurboCharge:F3}\n");
            Assert.That(rotation,Is.GreaterThanOrEqualTo(360),"Full physical rotation, not just the source's early stunt award threshold.");
            Assert.That(landed,Is.True);Assert.That(recoveries,Is.Zero);
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(0,p.body.rotation)),Is.LessThan(65),"Land with the wheels toward the road.");
            Assert.That(forward?p.FrontFlipTotal:p.BackFlipTotal,Is.GreaterThan(0));
            Assert.That(p.TurboCharge,Is.GreaterThan(0));
            float landingX=p.body.position.x;
            for(int i=0;i<120;i++)
            {
                float x=p.body.position.x;
                float target=Mathf.Atan2(c.track.Height(x+.5f)-c.track.Height(x-.5f),1)*Mathf.Rad2Deg;
                float error=Mathf.DeltaAngle(p.body.rotation+p.body.angularVelocity*.1f,target);
                RRMobileControls.TiltLeft=error>10;RRMobileControls.TiltRight=error< -10;
                yield return new WaitForFixedUpdate();
            }
            Assert.That(recoveries,Is.Zero,"Drive away after the flip instead of recovering on impact.");
            Assert.That(p.body.position.x,Is.GreaterThan(landingX+.5f));
            Capture(level,kind+"flip-runout");
        }
        finally{Time.timeScale=1;RRMobileControls.Accelerate=RRMobileControls.Brake=RRMobileControls.TiltLeft=RRMobileControls.TiltRight=false;RRMobileControls.ConsumeJump();}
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
            Vector2 delta=(Vector2)coin.transform.position-t.player.body.position;
            foreach(var b in t.player.GetComponentsInChildren<Rigidbody2D>()){b.position+=delta;b.linearVelocity=Vector2.zero;b.angularVelocity=0;}
            Physics2D.SyncTransforms();for(int i=0;i<5;i++)yield return new WaitForFixedUpdate();
            Assert.That(t.hud.coins,Is.EqualTo(1));Assert.That(coin.GetComponent<Collider2D>().enabled,Is.False);
            Assert.That(coin.GetComponentsInChildren<SpriteRenderer>().Length,Is.EqualTo(9));
            Assert.That(t.hud.pickupSound.clip.name,Is.EqualTo("collectCoin"));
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
        Directory.CreateDirectory("Diagnostics/ThunderRidge");var c=Camera.main;var rt=new RenderTexture(1280,720,24);var old=c.targetTexture;var active=RenderTexture.active;
        c.targetTexture=rt;c.Render();RenderTexture.active=rt;var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes($"Diagnostics/ThunderRidge/Level{level}-{label}.jpg",image.EncodeToJPG(90));
        c.targetTexture=old;RenderTexture.active=active;Object.Destroy(image);rt.Release();Object.Destroy(rt);
    }
}
