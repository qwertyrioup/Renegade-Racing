using System.Collections;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class LevelFourGenerationTests
{
    [UnityTest]
    public IEnumerator MoonlightingLoadsAndDrivesFromItsOriginalGrid()
    {
        yield return SceneManager.LoadSceneAsync("Level04");
        var hud = Camera.main.GetComponent<RRCameraAndHUD>();
        var player = Object.FindAnyObjectByType<RRVehicleController>();
        Assert.That(hud.levelName, Is.EqualTo("Moonlighting"));
        Assert.That(hud.positionMissionTarget, Is.EqualTo(5));
        Assert.That(hud.backWheelieMission && player.trackBackWheelies, Is.True);
        Assert.That(hud.flipMissionTarget, Is.EqualTo(5));
        Assert.That(hud.music.clip.name, Is.EqualTo("levelMusic2"));
        Assert.That(Object.FindAnyObjectByType<RRStageGradient>().stops, Has.Length.EqualTo(8));
        Assert.That(Object.FindObjectsByType<RRParallaxLayer>(), Has.Length.EqualTo(4));
        var beams = GameObject.Find("Moonlighting streetlight beams");
        Assert.That(beams.transform.childCount, Is.EqualTo(22));
        Assert.That(beams.GetComponentsInChildren<RRStreetlight>(), Has.Length.EqualTo(4));
        Assert.That(Object.FindObjectsByType<RRTutorialZone>(), Has.Length.EqualTo(3));
        Assert.That(Object.FindObjectsByType<RRCheckpoint>(), Has.Length.EqualTo(11));
        Assert.That(Object.FindObjectsByType<RRFinishTrigger>(), Has.Length.EqualTo(1));
        Assert.That(Object.FindObjectsByType<RRCoin>(), Has.Length.EqualTo(36));
        Assert.That(Object.FindObjectsByType<RRTrafficCone>(), Has.Length.EqualTo(35));
        var impacts = player.GetComponentsInChildren<RRAsphaltImpact>();
        Assert.That(impacts, Has.Length.EqualTo(3));
        foreach (var impact in impacts)
            Assert.That(impact.clip.name, Is.EqualTo(impact.wheel ? "tireImpact" : "carImpact1"));
        var road = GameObject.Find("Terrain - ALL solid original road polygons");
        var roadColliders = road.GetComponentsInChildren<PolygonCollider2D>();
        Assert.That(roadColliders, Has.Length.EqualTo(7));
        foreach (var shape in roadColliders)
        {
            Assert.That(shape.shapeCount, Is.GreaterThan(0));
            Assert.That(shape.sharedMaterial.friction, Is.EqualTo(.6f));
        }
        var rivals = Object.FindObjectsByType<RRReplayGhost>();
        Assert.That(rivals, Has.Length.EqualTo(6));
        foreach (var rival in rivals)
        {
            Assert.That(new[] { rival.recording, rival.recording2, rival.recording3 }, Has.All.Not.Null);
            Assert.That(rival.engineClip, Is.Not.Null, rival.name);
            Assert.That(rival.turboClip, Is.Not.Null, rival.name);
        }
        yield return new WaitUntil(() => player.RaceStarted);
        Assert.That(player.Grounded, Is.True);
        float start = player.body.position.x;
        RRMobileControls.Accelerate = true;
        try
        {
            yield return new WaitForSeconds(3);
            Assert.That(player.body.position.x, Is.GreaterThan(start + 8));
        }
        finally
        {
            RRMobileControls.Accelerate = false;
        }
    }

    [UnityTest]
    public IEnumerator MoonlightingCoinSpinsAndPaysOnceAfterReload()
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            yield return SceneManager.LoadSceneAsync("Level04");
            var player = Object.FindAnyObjectByType<RRVehicleController>();
            var hud = Camera.main.GetComponent<RRCameraAndHUD>();
            var coin = Object.FindAnyObjectByType<RRCoin>();
            var art = coin.GetComponent<SpriteRenderer>();
            Assert.That(art.bounds.size.x, Is.EqualTo(.24f).Within(.001f));
            Assert.That(hud.pickupSound.clip.name, Is.EqualTo("collectCoin"));
            coin.transform.position = player.body.position + Vector2.up;
            Physics2D.SyncTransforms();
            var frame = art.sprite;
            float deadline = Time.time + .19f;
            while (frame == art.sprite && Time.time < deadline) yield return null;
            Assert.That(art.sprite, Is.Not.SameAs(frame));
            coin.transform.position = player.body.position;
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(hud.coins, Is.EqualTo(1));
            Assert.That(art.enabled, Is.False);
            Assert.That(coin.transform.childCount, Is.EqualTo(8));
        }
    }

    [UnityTest]
    public IEnumerator ChassisHitEmitsAsphaltParticlesAtTheRoad()
    {
        yield return SceneManager.LoadSceneAsync("Level04");
        var player = Object.FindAnyObjectByType<RRVehicleController>();
        var impact = player.body.GetComponent<RRAsphaltImpact>();
        Vector2 pivot = player.body.position;
        foreach (var body in player.GetComponentsInChildren<Rigidbody2D>())
        {
            body.position = 2 * pivot - body.position + 2 * Vector2.up;
            body.rotation += 180;
            body.linearVelocity = Vector2.zero;
        }
        Physics2D.SyncTransforms();
        float deadline = Time.time + 2;
        while (impact.DustBursts == 0 && Time.time < deadline) yield return new WaitForFixedUpdate();
        Assert.That(impact.DustBursts, Is.GreaterThan(0));
        Assert.That(impact.effects.grass.particleCount, Is.GreaterThan(0));
    }

    [UnityTest]
    public IEnumerator RearWheelStuntCountsAfterTheFrontWheelLands()
    {
        yield return SceneManager.LoadSceneAsync("Level04");
        var player = Object.FindAnyObjectByType<RRVehicleController>();
        yield return new WaitUntil(() => player.RaceStarted);
        RRMobileControls.Accelerate = RRMobileControls.TiltLeft = true;
        try
        {
            yield return new WaitForSeconds(2.5f);
            Assert.That(player.BackWheelieTime, Is.Zero);
            RRMobileControls.TiltLeft = false;
            RRMobileControls.TiltRight = true;
            yield return new WaitForSeconds(1);
            Assert.That(player.BackWheelieTime, Is.GreaterThanOrEqualTo(1));
        }
        finally
        {
            RRMobileControls.Accelerate = RRMobileControls.TiltLeft = RRMobileControls.TiltRight = false;
        }
    }

    [UnityTest, Explicit("Runs a controls-only race through Moonlighting.")]
    public IEnumerator DriveMoonlightingFromGridToFinish()
    {
        yield return SceneManager.LoadSceneAsync("Level04");
        var player = Object.FindAnyObjectByType<RRVehicleController>();
        var hud = Camera.main.GetComponent<RRCameraAndHUD>();
        yield return new WaitUntil(() => player.RaceStarted);
        float furthest = player.body.position.x;
        int stalled = 0;
        bool jumpedAtFinalDip = false;
        bool jumpedFromDip = false;
        bool recoveringDip = false;
        int dipAttempts = 0;
        var trace = new StringBuilder();
        RRMobileControls.Accelerate = true;
        try
        {
            Time.timeScale = 4;
            var tick = new WaitForFixedUpdate();
            for (int i = 0; i < 10500 && !player.RaceFinished; i++)
            {
                if (player.body.position.x > furthest + .05f)
                {
                    furthest = player.body.position.x;
                    stalled = 0;
                }
                else stalled++;
                float x = player.body.position.x;
                bool inLoop = x is > 24 and < 38 || x is > 56 and < 71 || x is > 106 and < 124 ||
                    x is > 148 and < 174 || x is > 188 and < 206;
                float rotation = Mathf.Repeat(player.body.rotation, 360);
                bool looping = inLoop && rotation is > 75 and < 330;
                bool finalDip = x is > 295 and < 311;
                if (player.Grounded && !inLoop && !finalDip && stalled > 60 && i % 25 == 0)
                    RRMobileControls.RequestJump();
                // The original recordings show both a crest jump and a jump from the trough.
                if (dipAttempts % 2 == 1 && !jumpedAtFinalDip && player.Grounded && x is > 297.8f and < 298.7f)
                {
                    jumpedAtFinalDip = true;
                    RRMobileControls.RequestJump();
                }
                if (!recoveringDip && !jumpedFromDip && player.Grounded && x is > 306.65f and < 307.7f &&
                    player.body.position.y < 14.3f)
                {
                    jumpedFromDip = true;
                    RRMobileControls.RequestJump();
                }
                if (finalDip && stalled > 250) recoveringDip = true;
                if (x < 295 && (recoveringDip || jumpedFromDip || jumpedAtFinalDip))
                {
                    recoveringDip = jumpedAtFinalDip = jumpedFromDip = false;
                    dipAttempts++;
                    stalled = 0;
                }
                RRMobileControls.Accelerate = !recoveringDip;
                RRMobileControls.Brake = recoveringDip;
                float landingAngle = dipAttempts % 2 == 0 && x is > 299 and < 302 ? -32 :
                    x is > 305 and < 310 ? 23 : 0;
                float error = Mathf.DeltaAngle(player.body.rotation + player.body.angularVelocity * .12f, landingAngle);
                if (looping) error = 330 - rotation - Mathf.Max(0, player.body.angularVelocity) * .17f;
                RRMobileControls.TiltLeft = !recoveringDip &&
                    (!player.Grounded && error > 12 || player.Grounded && x is > 304 and < 307);
                RRMobileControls.TiltRight = !player.Grounded && error < -12;
                if (i % 240 == 0) trace.AppendLine($"{i / 60}s {player.body.position} angle {rotation:F0} dip attempt {dipAttempts + 1}");
                if (!recoveringDip && stalled > 750) break;
                yield return tick;
            }
            Assert.That(player.RaceFinished, Is.True,
                $"Moonlighting reached x={furthest:F2}, current pose {player.body.position}.\n{trace}");
            RRMobileControls.Accelerate = false;
            float deadline = Time.time + 12;
            while (!hud.finished && Time.time < deadline) yield return tick;
            Assert.That(hud.finished, Is.True);
        }
        finally
        {
            Time.timeScale = 1;
            RRMobileControls.Accelerate = RRMobileControls.Brake = RRMobileControls.TiltLeft = RRMobileControls.TiltRight = false;
            RRMobileControls.ConsumeJump();
        }
    }
}
