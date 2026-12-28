using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class LevelThreeGenerationTests
{
    [UnityTest]
    public IEnumerator ParkLifeLoadsAndDrivesFromItsOriginalGrid()
    {
        yield return SceneManager.LoadSceneAsync("Level03");
        var hud = Camera.main.GetComponent<RRCameraAndHUD>();
        var player = Object.FindAnyObjectByType<RRVehicleController>();
        Assert.That(hud.levelName, Is.EqualTo("Park Life"));
        Assert.That(hud.boxMission, Is.True);
        Assert.That(hud.flipMissionTarget, Is.EqualTo(35));
        Assert.That(hud.music.clip.name, Is.EqualTo("levelMusic"));
        var backdrop = Object.FindAnyObjectByType<RRStageGradient>();
        Assert.That(backdrop, Is.Not.Null);
        Assert.That(backdrop.stops, Has.Length.EqualTo(12));
        var scenery = GameObject.Find("Original scenery - imported from Level 3 XML");
        int trees = 0;
        foreach (var art in scenery.GetComponentsInChildren<SpriteRenderer>())
        {
            if (!art.name.StartsWith("trees (frame ")) continue;
            string frame = art.name[^2].ToString();
            Assert.That(art.sprite.name, Is.EqualTo("trees-" + frame));
            trees++;
        }
        Assert.That(trees, Is.EqualTo(42));
        Assert.That(Object.FindObjectsByType<RRCheckpoint>(), Has.Length.EqualTo(12));
        Assert.That(Object.FindObjectsByType<RRFinishTrigger>(), Has.Length.EqualTo(1));
        Assert.That(Object.FindObjectsByType<RRCoin>(), Has.Length.EqualTo(58));
        var boxes = Object.FindObjectsByType<RRParkBox>();
        Assert.That(boxes, Has.Length.EqualTo(60));
        foreach (var box in boxes)
        {
            Assert.That(box.GetComponent<SpriteRenderer>().sprite, Is.Not.Null);
            Assert.That(box.smashSound, Is.Not.Null);
        }
        var rivals = Object.FindObjectsByType<RRReplayGhost>();
        Assert.That(rivals, Has.Length.EqualTo(6));
        foreach (var rival in rivals)
        {
            Assert.That(new[] { rival.recording, rival.recording2, rival.recording3 }, Has.All.Not.Null);
            Assert.That(rival.engineClip, Is.Not.Null);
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
    public IEnumerator CoinContactPaysOnceAndPlaysOriginalBurst()
    {
        yield return SceneManager.LoadSceneAsync("Level03");
        var hud = Camera.main.GetComponent<RRCameraAndHUD>();
        var player = Object.FindAnyObjectByType<RRVehicleController>();
        var coin = Object.FindAnyObjectByType<RRCoin>();
        var renderer = coin.GetComponent<SpriteRenderer>();
        Assert.That(renderer.sprite.texture.width, Is.EqualTo(144));
        coin.transform.position = player.body.position;
        Physics2D.SyncTransforms();
        yield return new WaitForFixedUpdate();
        yield return null;
        Assert.That(hud.coins, Is.EqualTo(1));
        Assert.That(hud.RaceCoinEarnings, Is.EqualTo(3));
        Assert.That(renderer.enabled, Is.False);
        Assert.That(coin.transform.childCount, Is.EqualTo(8));
        yield return new WaitForSeconds(1.6f);
        Assert.That(hud.coins, Is.EqualTo(1));
        Assert.That(!coin, Is.True);
        hud.RecordMissionEvent("SmashGlass", 50);
        Assert.That(hud.ProgressForMission("SmashGlass"), Is.EqualTo(1));
        Assert.That(hud.RaceCoinEarnings, Is.EqualTo(13));
    }

    [UnityTest]
    public IEnumerator BoxContactCountsOnceAndShatters()
    {
        yield return SceneManager.LoadSceneAsync("Level03");
        var hud = Camera.main.GetComponent<RRCameraAndHUD>();
        var player = Object.FindAnyObjectByType<RRVehicleController>();
        var box = Object.FindAnyObjectByType<RRParkBox>();
        var body = box.GetComponent<Rigidbody2D>();
        body.position = player.body.position;
        body.WakeUp();
        Physics2D.SyncTransforms();
        yield return new WaitForFixedUpdate();
        yield return null;
        Assert.That(hud.BoxesSmashed, Is.EqualTo(1));
        Assert.That(box.Smashed, Is.True);
        Assert.That(box.transform.childCount, Is.EqualTo(16));
        Assert.That(body.simulated, Is.False);
    }

    [UnityTest, Explicit("Runs a controls-only race through Park Life.")]
    public IEnumerator DriveParkLifeFromGridToFinish()
    {
        yield return SceneManager.LoadSceneAsync("Level03");
        var player = Object.FindAnyObjectByType<RRVehicleController>();
        var hud = Camera.main.GetComponent<RRCameraAndHUD>();
        yield return new WaitUntil(() => player.RaceStarted);
        float furthest = player.body.position.x;
        int stalled = 0;
        RRMobileControls.Accelerate = true;
        try
        {
            Time.timeScale = 4;
            var tick = new WaitForFixedUpdate();
            for (int i = 0; i < 6500 && !player.RaceFinished; i++)
            {
                if (player.body.position.x > furthest + .05f)
                {
                    furthest = player.body.position.x;
                    stalled = 0;
                }
                else stalled++;
                if (player.Grounded && stalled > 60 && i % 25 == 0) RRMobileControls.RequestJump();
                float error = Mathf.DeltaAngle(player.body.rotation + player.body.angularVelocity * .12f, 0);
                RRMobileControls.TiltLeft = !player.Grounded && error > 12;
                RRMobileControls.TiltRight = !player.Grounded && error < -12;
                if (stalled > 600) break;
                yield return tick;
            }
            Assert.That(player.RaceFinished, Is.True,
                $"Park Life reached x={furthest:F2}, current pose {player.body.position}, boxes {hud.BoxesSmashed}.");
            RRMobileControls.Accelerate = false;
            float deadline = Time.time + 12;
            while (!hud.finished && Time.time < deadline) yield return tick;
            Assert.That(hud.finished, Is.True);
        }
        finally
        {
            Time.timeScale = 1;
            RRMobileControls.Accelerate = RRMobileControls.TiltLeft = RRMobileControls.TiltRight = false;
            RRMobileControls.ConsumeJump();
        }
    }
}
