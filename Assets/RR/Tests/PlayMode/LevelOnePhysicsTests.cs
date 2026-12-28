using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class LevelOnePhysicsTests
{
    private RRVehicleController player;
    private readonly WaitForFixedUpdate tick = new WaitForFixedUpdate();

    [UnitySetUp]
    public IEnumerator LoadLevel()
    {
        yield return SceneManager.LoadSceneAsync("Level01");
        player = Object.FindFirstObjectByType<RRVehicleController>();
        Assert.That(player, Is.Not.Null);
        Assert.That(player.startDelay, Is.EqualTo(4.5f));
        yield return new WaitUntil(() => player.RaceStarted);
    }

    [TearDown]
    public void ClearInput()
    {
        RRMobileControls.Accelerate = RRMobileControls.Brake = false;
        RRMobileControls.TiltLeft = RRMobileControls.TiltRight = false;
        RRMobileControls.ConsumeJump();
    }

    [UnityTest]
    public IEnumerator OriginalRoadAndStartSupportFiveSecondsOfIdle()
    {
        var terrain = GameObject.Find("Terrain - ALL solid original road polygons");
        Assert.That(terrain, Is.Not.Null);
        var road = terrain.GetComponentsInChildren<PolygonCollider2D>();
        Assert.That(road.Length, Is.EqualTo(13));
        for (float x = 5.5f; x < 25.62f; x += .1f)
        {
            var hits = Physics2D.RaycastAll(new Vector2(x, 5), Vector2.down, 6);
            Assert.That(System.Array.Exists(hits, hit => hit.collider.transform.parent == terrain.transform),
                Is.True, "Road gap at x=" + x);
        }

        player.ResetCar();
        float startX = (175f + 1500f / 3.8f + 55f) / 100f;
        Assert.That(player.body.position.x, Is.EqualTo(startX).Within(.001f));
        Assert.That(player.rear.Body.position.y, Is.EqualTo(.1f).Within(.001f));
        Assert.That(player.front.Body.position.y, Is.EqualTo(.1f).Within(.001f));
        for (int i = 0; i < 300; i++) yield return tick;
        Assert.That(player.Grounded, Is.True);
        Assert.That(player.body.position.x, Is.EqualTo(startX).Within(.08f));
        Assert.That(player.body.position.y, Is.InRange(.22f, .34f));
        CheckWheel(player.rear);
        CheckWheel(player.front);
        Assert.That(player.chassis.Distance(road[0]).isOverlapped, Is.False);
        Assert.That(player.rear.collider.Distance(road[0]).distance, Is.GreaterThan(-.02f));
        Assert.That(player.front.collider.Distance(road[0]).distance, Is.GreaterThan(-.02f));
    }

    [UnityTest]
    public IEnumerator AcceleratorClimbsFirstHill()
    {
        RRMobileControls.Accelerate = true;
        float highest = player.body.position.y;
        float peakWheelSpin = 0;
        float furthest = player.body.position.x;
        for (int i = 0; i < 900 && furthest < 25.62f; i++)
        {
            yield return tick;
            highest = Mathf.Max(highest, player.body.position.y);
            peakWheelSpin = Mathf.Max(peakWheelSpin, Mathf.Abs(player.rear.Body.angularVelocity));
            furthest = Mathf.Max(furthest, player.body.position.x);
            Assert.That(player.body.position.y, Is.GreaterThan(-.15f), "Fell below the starting road");
        }
        Debug.Log($"First hill: reached x={furthest:F3}, maximum y={highest:F3}");
        Assert.That(furthest, Is.GreaterThanOrEqualTo(25.62f), $"Furthest x={furthest}, highest y={highest}");
        Assert.That(highest, Is.GreaterThan(3.2f), "Car did not climb to the crest");
        Assert.That(peakWheelSpin, Is.GreaterThan(360f), "Wheel rotation is still limited by the previous Unity cap");
        CheckWheel(player.rear);
        CheckWheel(player.front);
    }

    [UnityTest]
    public IEnumerator JumpBrakeAndRecovery()
    {
        for (int i = 0; i < 30; i++) yield return tick;
        float startY = player.body.position.y;
        Debug.Log($"Vehicle mass: chassis={player.body.mass:F5}, axle={player.rear.axle.mass:F5}, wheel={player.rear.Body.mass:F5}");
        RRMobileControls.RequestJump();
        float apex = startY;
        for (int i = 0; i < 15; i++)
        {
            yield return tick;
            apex = Mathf.Max(apex, player.body.position.y);
        }
        Debug.Log($"Jump: start y={startY:F3}, apex={apex:F3}, end y={player.body.position.y:F3}");
        Assert.That(apex, Is.GreaterThan(startY + .2f));
        RRMobileControls.Accelerate = true;
        for (int i = 0; i < 85; i++) yield return tick;
        RRMobileControls.Accelerate = false;
        float speed = player.body.linearVelocity.x;
        Assert.That(speed, Is.GreaterThan(1));
        RRMobileControls.Brake = true;
        for (int i = 0; i < 25; i++) yield return tick;
        RRMobileControls.Brake = false;
        Assert.That(player.body.linearVelocity.x, Is.LessThan(speed));
        player.body.position = new Vector2(player.body.position.x, player.levelBottom - 1f);
        for (int i = 0; i < 30; i++) yield return tick;
        Assert.That(player.Grounded, Is.True);
        Assert.That(player.body.position.x, Is.EqualTo(6.247368f).Within(.08f));
        CheckWheel(player.rear);
        CheckWheel(player.front);
    }

    [UnityTest]
    public IEnumerator OriginalRacePlacementsAndTriggers()
    {
        var rivals = Object.FindObjectsByType<RRReplayGhost>();
        Assert.That(rivals.Length, Is.EqualTo(6));
        var bus = GameObject.Find("Body - car3").GetComponent<SpriteRenderer>();
        Assert.That(bus.sharedMaterial.GetFloat("_BusPanel"), Is.EqualTo(1f));
        foreach (var rival in rivals)
        {
            var recordings = new[] { rival.recording, rival.recording2, rival.recording3 };
            Assert.That(recordings, Has.All.Not.Null, rival.name);
            Assert.That(recordings, Is.Unique, rival.name);
            Assert.That(recordings, Does.Contain(rival.SelectedRecording), rival.name);
            Assert.That(rival.GetComponentInChildren<Collider2D>(), Is.Null);
            Assert.That(rival.GetComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder,
                Is.LessThan(player.body.GetComponent<SpriteRenderer>().sortingOrder));
        }
        Assert.That(Object.FindObjectsByType<RRCheckpoint>().Length, Is.EqualTo(12));
        Assert.That(player.waterVolumes.Length, Is.EqualTo(2));
        Assert.That(GameObject.Find("Original collidable props").GetComponentsInChildren<Rigidbody2D>().Length,
            Is.EqualTo(6));
        var tree = GameObject.Find("trees (frame 1)").GetComponent<SpriteRenderer>();
        Assert.That(tree.sprite.name, Is.EqualTo("trees-1"));
        var sign = GameObject.Find("trafficSigns (frame 8)").GetComponent<SpriteRenderer>();
        Assert.That(sign.sprite.name, Is.EqualTo("trafficSigns-8"));
        var flag = GameObject.Find("checkeredFlag (frame 0)");
        Assert.That(flag.transform.position.x, Is.EqualTo(346.58f).Within(.001f));
        Assert.That(flag.transform.position.y, Is.EqualTo(6.92f).Within(.001f));

        // Enter the first original checkpoint polygon and then force a fall below the level.
        MoveRig(new Vector2(36.16f, 10f));
        for (int i = 0; i < 4; i++) yield return tick;
        MoveRig(new Vector2(36.16f, player.levelBottom - 1));
        for (int i = 0; i < 4; i++) yield return tick;
        Assert.That(player.body.position.x, Is.EqualTo(35.98f).Within(.08f));

        var finish = Object.FindFirstObjectByType<RRFinishTrigger>();
        MoveRig(new Vector2(350f, 8f));
        for (int i = 0; i < 4; i++) yield return tick;
        Assert.That(player.RaceFinished, Is.True);
        Assert.That(finish.hud.finished, Is.False, "Results should wait for the car to stop or crash.");
        Assert.That(finish.hud.restartArt, Is.Not.Null);
        Assert.That(finish.hud.homeArt, Is.Not.Null);
        Assert.That(finish.hud.moneyArt, Is.Not.Null);
        Assert.That(System.Array.TrueForAll(finish.hud.startArt, frame => frame != null), Is.True);
        Assert.That(Object.FindObjectsByType<RRTutorialZone>().Length, Is.Zero);
        Assert.That(Object.FindObjectsByType<RRTutorialZone>(FindObjectsInactive.Include).Length, Is.EqualTo(5));
        var touch = Object.FindFirstObjectByType<RRMobileControls>();
        Assert.That(touch.arrows.Length, Is.EqualTo(4));
        Assert.That(System.Array.TrueForAll(touch.arrows, art => art != null), Is.True);
        Assert.That(touch.jumpArt, Is.Not.Null);
        Assert.That(Camera.main.rect, Is.EqualTo(new Rect(0, 0, 1, 1)));
        Rect hud = RRCameraAndHUD.HudRect(Camera.main);
        Assert.That(hud.width / hud.height, Is.EqualTo(1.75f).Within(.001f));
        var coins = Object.FindObjectsByType<RRCoin>();
        Assert.That(coins.Length, Is.EqualTo(31));
        foreach (var coin in coins) Assert.That(coin.GetComponent<SpriteRenderer>().bounds.size.x, Is.EqualTo(.24f).Within(.001f));
        Assert.That(finish.hud.turboFront, Is.Not.Null);
        Assert.That(finish.hud.minimapArt, Is.Not.Null);
        Assert.That(finish.hud.flashFont, Is.Not.Null);
        for (int i = 0; i < 300 && !finish.hud.finished; i++) yield return tick;
        Assert.That(finish.hud.finished, Is.True);
        Assert.That(finish.hud.music.clip.name, Is.EqualTo("levelCompleteMusic"));
        Assert.That(finish.hud.music.loop, Is.False);
    }

    [UnityTest]
    public IEnumerator FirstPoolRecoversAnImmersedCar()
    {
        MoveRig(new Vector2(29f, -.5f));
        for (int i = 0; i < 5; i++) yield return tick;
        Assert.That(System.Array.Exists(player.waterVolumes, water => water.Contains(player.chassis)), Is.True);
        var effects = player.GetComponent<RRVehicleEffects>();
        Assert.That(effects.SplashCount, Is.GreaterThan(0));
        Assert.That(effects.splash.particleCount, Is.GreaterThan(0));
        // Recovery and first wheel contact can occur on different physics ticks.
        for (int i = 0; i < 120; i++)
        {
            yield return tick;
            if (Mathf.Abs(player.body.position.x - 6.247368f) < .08f && player.Grounded)
                break;
        }
        Assert.That(player.body.position.x, Is.EqualTo(6.247368f).Within(.08f));
        Assert.That(player.Grounded, Is.True);
    }

    [UnityTest]
    public IEnumerator DriverClearsFirstPoolAndReachesCheckpoint()
    {
        RRMobileControls.Accelerate = true;
        bool jumped = false;
        float furthest = player.body.position.x;
        for (int i = 0; i < 900 && furthest < 36.2f; i++)
        {
            if (!jumped && player.Grounded && player.body.position.x > 23.8f)
            {
                jumped = true;
                RRMobileControls.RequestJump();
            }
            yield return tick;
            furthest = Mathf.Max(furthest, player.body.position.x);
        }
        Debug.Log($"First pool traversal: jump requested={jumped}, furthest x={furthest:F3}");
        Assert.That(furthest, Is.GreaterThanOrEqualTo(36.2f));
    }

    [UnityTest]
    public IEnumerator FirstRampAllowsAFullFrontflip() => FlipFromFirstRamp(true);

    [UnityTest]
    public IEnumerator FirstRampAllowsAFullBackflip() => FlipFromFirstRamp(false);

    private IEnumerator FlipFromFirstRamp(bool forward)
    {
        RRMobileControls.Accelerate = true;
        for (int i = 0; i < 900 && (player.body.position.x <= 23.8f || !player.Grounded); i++)
            yield return tick;
        Assert.That(player.Grounded, Is.True);
        RRMobileControls.RequestJump();
        for (int i = 0; i < 15 && player.Grounded; i++) yield return tick;
        Assert.That(player.Grounded, Is.False);

        Debug.Log($"Rotation inertias: chassis={player.body.inertia:G5}, axle={player.rear.axle.inertia:G5}, wheel={player.rear.Body.inertia:G5}");
        RRMobileControls.TiltRight = forward;
        RRMobileControls.TiltLeft = !forward;
        float previous = player.body.rotation;
        float rotation = 0;
        float peakSpeed = 0;
        int airborneTicks = 0;
        for (; airborneTicks < 180 && !player.Grounded && rotation < 360; airborneTicks++)
        {
            yield return tick;
            float angle = player.body.rotation;
            rotation += (forward ? -1 : 1) * Mathf.DeltaAngle(previous, angle);
            peakSpeed = Mathf.Max(peakSpeed, Mathf.Abs(player.body.angularVelocity));
            previous = angle;
        }
        Debug.Log($"Ramp flip forward={forward}: {rotation:F1} degrees in {airborneTicks} ticks, peak {peakSpeed:F1} degrees/s");
        Assert.That(rotation, Is.GreaterThanOrEqualTo(360));
        Assert.That(player.TurboCharge, Is.GreaterThan(0), "A flip should charge turbo");
    }

    [UnityTest]
    public IEnumerator ConeFliesWithoutBrakingTheCar()
    {
        for (int i = 0; i < 20; i++) yield return tick;
        var cone = Object.FindFirstObjectByType<RRTrafficCone>();
        Assert.That(cone, Is.Not.Null);
        var coneBody = cone.GetComponent<Rigidbody2D>();
        coneBody.position = new Vector2(player.body.position.x + .8f, .16f);
        coneBody.rotation = 0;
        coneBody.linearVelocity = Vector2.zero;
        foreach (var rigid in player.GetComponentsInChildren<Rigidbody2D>())
            rigid.linearVelocity = Vector2.right * 5f;
        Physics2D.SyncTransforms();
        float peakConeSpeed = 0;
        for (int i = 0; i < 12; i++)
        {
            yield return tick;
            peakConeSpeed = Mathf.Max(peakConeSpeed, coneBody.linearVelocity.x);
        }
        Assert.That(peakConeSpeed, Is.GreaterThan(3f));
        Assert.That(player.body.linearVelocity.x, Is.GreaterThan(4f));
        Assert.That(cone.carHitSound.name, Is.EqualTo("bounce"));
        Assert.That(cone.MaterialSoundsPlayed, Is.GreaterThan(0));
    }

    [UnityTest]
    public IEnumerator RaceEffectsAreWired()
    {
        var flock = Object.FindFirstObjectByType<RRBirdFlock>();
        Assert.That(flock.GetComponentsInChildren<SpriteRenderer>().Length, Is.EqualTo(8));
        var wildlife = Object.FindFirstObjectByType<RRWaterWildlife>();
        Assert.That(wildlife.GetComponentsInChildren<SpriteRenderer>().Length, Is.EqualTo(9));
        Assert.That(GameObject.Find("duck (frame 0)"), Is.Null);
        Assert.That(wildlife.transform.Find("Swimming duck").localScale.x, Is.EqualTo(1.5f));
        Assert.That(wildlife.duckSound.clip.name, Is.EqualTo("quack"));
        Assert.That(wildlife.fishAtlas.filterMode, Is.EqualTo(FilterMode.Point));
        var fish = wildlife.transform.Find("Pond fish").GetComponent<SpriteRenderer>();
        var fishFrame = fish.sprite;
        Assert.That(fishFrame.rect.size, Is.EqualTo(new Vector2(10, 4)));
        yield return new WaitForSeconds(.3f);
        Assert.That(fish.sprite, Is.SameAs(fishFrame));
        var effects = player.GetComponent<RRVehicleEffects>();
        Assert.That(effects.engine.clip.name, Is.EqualTo("engine1"));
        Assert.That(effects.engine.loop, Is.True);
        Assert.That(effects.stunt6, Is.Not.Null);
        Assert.That(System.Array.TrueForAll(effects.highSpeedStuntVoices, clip => clip != null), Is.True);
        Assert.That(effects.rocketSound.clip.name, Is.EqualTo("rocket"));
        Assert.That(effects.spinSound.name, Is.EqualTo("skid2"));
        Assert.That(effects.splashBig, Is.Not.Null);
        Assert.That(effects.carTurbo.name, Is.EqualTo("turbo3"));
        Assert.That(System.Array.TrueForAll(effects.turboFrames, frame => frame != null), Is.True);
        player.ResetCar();
        yield return null;
        Assert.That(effects.recoveryBurst.particleCount, Is.GreaterThan(0));
    }

    [UnityTest]
    public IEnumerator RivalEnginesUseOriginalClipsAndPlayerProximity()
    {
        var rivals = Object.FindObjectsByType<RRReplayGhost>();
        var clips = new System.Collections.Generic.List<string>();
        var turboClips = new System.Collections.Generic.List<string>();
        foreach (var rival in rivals)
        {
            var source = rival.GetComponent<AudioSource>();
            Assert.That(source, Is.Not.Null, rival.name);
            Assert.That(source.loop, Is.True, rival.name);
            Assert.That(source.isPlaying, Is.True, rival.name);
            Assert.That(source.pitch, Is.EqualTo(1f), rival.name);
            Assert.That(source.clip, Is.Not.Null, rival.name);
            clips.Add(source.clip.name);
            Assert.That(rival.turboClip, Is.Not.Null, rival.name);
            turboClips.Add(rival.turboClip.name);
        }
        CollectionAssert.AreEquivalent(new[] { "engine2", "engine3", "engine4", "engine5", "engine5", "engine6" }, clips);
        CollectionAssert.AreEquivalent(new[] { "turbo1", "turbo2", "turbo4", "turbo5", "turbo6", "turbo7" }, turboClips);
        yield return new WaitForSeconds(.2f);
        Assert.That(player.GetComponent<RRVehicleEffects>().grass.particleCount, Is.GreaterThan(0),
            "The recorded rivals should throw grass even while the player idles.");

        var target = rivals[0];
        var engine = target.GetComponent<AudioSource>();
        MoveRig((Vector2)target.transform.position - Vector2.right);
        yield return tick;
        yield return null;
        Assert.That(engine.volume, Is.GreaterThan(0));
        Assert.That(engine.panStereo, Is.GreaterThan(0));

        MoveRig((Vector2)target.transform.position - Vector2.right * (target.engineRadius + 5));
        yield return new WaitForSeconds(.1f);
        Assert.That(engine.volume, Is.Zero);
        Assert.That(target.CatchingUp, Is.True);
        Assert.That(target.speedMultiplier, Is.InRange(target.playerBehindSpeed.x, target.playerBehindSpeed.y));

        MoveRig((Vector2)target.transform.position - Vector2.right);
        yield return new WaitForSeconds(.1f);
        Assert.That(target.CatchingUp, Is.False);
        Assert.That(target.speedMultiplier, Is.InRange(target.normalSpeed.x, target.normalSpeed.y));
    }

    [UnityTest]
    public IEnumerator CountdownAndRecordedTurboPlayTheirCues()
    {
        var hud = Object.FindFirstObjectByType<RRCameraAndHUD>();
        Assert.That(hud.startTick.name, Is.EqualTo("start_a"));
        Assert.That(hud.startGo.name, Is.EqualTo("start_b"));
        yield return null;
        Assert.That(hud.hudSounds.isPlaying, Is.True, "The green-light cue should play when the race starts.");

        var duke = System.Array.Find(Object.FindObjectsByType<RRReplayGhost>(), rival => rival.turboClip.name == "turbo1");
        Assert.That(duke, Is.Not.Null);
        Assert.That(duke.turboOnGrid, Is.True);
        var probe = new GameObject("Recorded turbo cue test");
        probe.SetActive(false);
        var replay = probe.AddComponent<RRReplayGhost>();
        replay.engineClip = duke.engineClip;
        replay.turboClip = duke.turboClip;
        replay.engineRadius = duke.engineRadius;
        replay.startDelay = 0;
        int x = Mathf.RoundToInt(player.body.position.x * 100);
        int y = Mathf.RoundToInt(-player.body.position.y * 100);
        var recording = new TextAsset(JsonUtility.ToJson(new RRReplayData
        {
            frames = new[]
            {
                new RRReplayFrame { x = x, y = y },
                new RRReplayFrame { x = x, y = y },
                new RRReplayFrame { x = x, y = y, state = 128 },
                new RRReplayFrame { x = x, y = y, state = 128 }
            }
        }));
        replay.recording = recording;
        probe.SetActive(true);
        var cue = System.Array.Find(probe.GetComponents<AudioSource>(), source => !source.loop);
        try
        {
            Assert.That(cue.isPlaying, Is.False);
            float deadline = Time.time + .5f;
            while (!cue.isPlaying && Time.time < deadline) yield return null;
            Assert.That(cue.isPlaying, Is.True, "The turbo state should play the rival's original cue.");
        }
        finally
        {
            Object.Destroy(probe);
            Object.Destroy(recording);
        }
    }

    private void MoveRig(Vector2 position)
    {
        Vector2 offset = position - player.body.position;
        foreach (var rigid in player.GetComponentsInChildren<Rigidbody2D>())
        {
            rigid.position += offset;
            rigid.linearVelocity = Vector2.zero;
            rigid.angularVelocity = 0;
        }
        Physics2D.SyncTransforms();
    }

    private void CheckWheel(RRVehicleController.Wheel wheel)
    {
        Assert.That(Vector2.Distance(wheel.Body.position, wheel.axle.position), Is.LessThan(.025f));
        Vector2 displacement = (Vector2)(Quaternion.Euler(0, 0, -player.body.rotation) * (wheel.axle.position - player.body.position)) - wheel.anchor;
        Assert.That(Mathf.Abs(displacement.x), Is.LessThan(.025f));
        Assert.That(displacement.y, Is.InRange(-.025f, player.car.suspensionDepth / 100f + .025f));
    }
}
