using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class CampaignSurveyTests
{
    [UnityTest, Explicit("Camera survey only, not a driving or course-completion test.")]
    public IEnumerator RenderEveryAuthoredCheckpoint()
    {
        try
        {
            for (int level = 1; level <= 18; level++)
            {
                yield return SceneManager.LoadSceneAsync($"Level{level:00}");
                Time.timeScale = 0;
                var camera = Camera.main;
                camera.GetComponent<RRCameraAndHUD>().enabled = false;
                var checkpoints = Object.FindObjectsByType<RRCheckpoint>(FindObjectsSortMode.None).OrderBy(c => c.position.x).ToArray();
                for (int i = 0; i < checkpoints.Length; i++)
                {
                    camera.transform.position = (Vector3)(checkpoints[i].position + Vector2.up) + Vector3.back * 10;
                    yield return null;
                    CampaignAcceptanceTests.CaptureWorld(level, $"checkpoint-{i + 1:00}");
                }
                // Pools frequently sit between checkpoints, so the checkpoint survey alone
                // cannot establish that their color and foreground masking are correct.
                var pools = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
                    .Where(r => r.name == "Original lava color gradient" || r.name == "Still water surface")
                    .OrderBy(r => r.bounds.center.x).ToArray();
                for (int i = 0; i < pools.Length; i++)
                {
                    var bounds = pools[i].bounds;
                    camera.transform.position = new Vector3(bounds.center.x, bounds.max.y + .6f, -10);
                    yield return null;
                    CampaignAcceptanceTests.CaptureWorld(level, $"pool-{i + 1:00}");
                }
                var finish = Object.FindAnyObjectByType<RRFinishTrigger>().GetComponent<Collider2D>().bounds.center;
                camera.transform.position = new Vector3(finish.x, finish.y, -10);
                yield return null;
                CampaignAcceptanceTests.CaptureWorld(level, "finish-area");
            }
        }
        finally { Time.timeScale = 1; }
    }
}
