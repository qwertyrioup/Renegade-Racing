using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class LevelTwoGenerationTests
{
    [UnityTest]
    public IEnumerator CameraKeepsSpinningCarInFrameDuringFastFall()
    {
        yield return SceneManager.LoadSceneAsync("Level02");
        var player = Object.FindFirstObjectByType<RRVehicleController>();
        var camera = Camera.main;
        yield return new WaitUntil(() => player.RaceStarted);

        Vector2 start = new Vector2(160, 40);
        Vector2 offset = start - player.body.position;
        foreach (var part in player.GetComponentsInChildren<Rigidbody2D>())
        {
            part.position += offset;
            part.linearVelocity = new Vector2(0, -25);
        }
        player.body.angularVelocity = 420;
        camera.transform.position = new Vector3(start.x, start.y, -10);
        Physics2D.SyncTransforms();

        float deadline = Time.time + .8f;
        var rendered = new WaitForEndOfFrame();
        do
        {
            yield return rendered;
            Vector3 viewport = camera.WorldToViewportPoint(player.body.transform.position);
            Assert.That(viewport.y, Is.InRange(.1f, .9f),
                $"The falling car left the camera's safe area at world y={player.body.position.y:F2}.");
        } while (Time.time < deadline);

        Assert.That(player.body.position.y, Is.LessThan(start.y - 12));
    }

    [UnityTest]
    public IEnumerator GeneratedStormChasingLoadsWithOriginalRaceData()
    {
        yield return SceneManager.LoadSceneAsync("Level02");
        var player = Object.FindFirstObjectByType<RRVehicleController>();
        Assert.That(player, Is.Not.Null);
        Assert.That(Object.FindObjectsByType<RRCheckpoint>(), Has.Length.EqualTo(10));
        Assert.That(Object.FindObjectsByType<RRFinishTrigger>(), Has.Length.EqualTo(1));
        Assert.That(Object.FindObjectsByType<RRCoin>(), Has.Length.EqualTo(45));
        Assert.That(Object.FindObjectsByType<RRParallaxLayer>(), Has.Length.EqualTo(2));
        var rain = Object.FindObjectsByType<RRStageRain>();
        Assert.That(rain, Has.Length.EqualTo(3));
        foreach (var layer in rain)
        {
            Assert.That(layer.atlas, Is.Not.Null);
            Assert.That(layer.GetComponentsInChildren<SpriteRenderer>(), Has.Length.EqualTo(layer.quantity));
        }
        var terrain = GameObject.Find("Terrain - ALL solid original road polygons");
        Assert.That(System.Array.Exists(terrain.GetComponentsInChildren<MeshRenderer>(),
            renderer => renderer.sharedMaterial.mainTexture.name == "fence"), Is.True);
        var rivals = Object.FindObjectsByType<RRReplayGhost>();
        Assert.That(rivals, Has.Length.EqualTo(6));
        foreach (var rival in rivals)
        {
            Assert.That(new[] { rival.recording, rival.recording2, rival.recording3 }, Has.All.Not.Null);
            Assert.That(rival.SelectedRecording, Is.Not.Null);
            Assert.That(rival.engineClip, Is.Not.Null);
            Assert.That(rival.turboClip, Is.Not.Null);
        }
        var hud = Object.FindFirstObjectByType<RRCameraAndHUD>();
        Assert.That(hud.music.clip.name, Is.EqualTo("levelMusic2"));
        var ambience = Object.FindObjectsByType<RRLevelAmbience>();
        Assert.That(ambience, Has.Length.EqualTo(2));
        Assert.That(System.Array.Exists(ambience, item => item.lightning && item.clips.Length == 4), Is.True);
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

    [UnityTest, Explicit("Campaign gate. Requires a verified driving route through Storm Chasing.")]
    public IEnumerator DriveStormChasingFromGridToFinish()
    {
        yield return SceneManager.LoadSceneAsync("Level02");
        var player = Object.FindFirstObjectByType<RRVehicleController>();
        var hud = Object.FindFirstObjectByType<RRCameraAndHUD>();
        yield return new WaitUntil(() => player.RaceStarted);
        float furthest = player.body.position.x;
        int stalled = 0;
        RRMobileControls.Accelerate = true;
        try
        {
            Time.timeScale = 4;
            var tick = new WaitForFixedUpdate();
            for (int i = 0; i < 5000 && !hud.finished; i++)
            {
                if (player.body.position.x > furthest + .05f)
                {
                    furthest = player.body.position.x;
                    stalled = 0;
                }
                else stalled++;
                if (player.Grounded && stalled > 60 && i % 25 == 0) RRMobileControls.RequestJump();
                if (!player.Grounded)
                {
                    float error = Mathf.DeltaAngle(player.body.rotation + player.body.angularVelocity * .12f, 0);
                    RRMobileControls.TiltLeft = error > 12;
                    RRMobileControls.TiltRight = error < -12;
                }
                else RRMobileControls.TiltLeft = RRMobileControls.TiltRight = false;
                if (stalled > 500) break;
                yield return tick;
            }
            Assert.That(hud.finished, Is.True, $"Storm Chasing drive reached x={furthest:F2}, current pose {player.body.position}.");
        }
        finally
        {
            Time.timeScale = 1;
            RRMobileControls.Accelerate = RRMobileControls.TiltLeft = RRMobileControls.TiltRight = false;
            RRMobileControls.ConsumeJump();
        }
    }
}
