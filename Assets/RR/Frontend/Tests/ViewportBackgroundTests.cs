using System.Collections;
using System.IO;
using NUnit.Framework;
using RR.Frontend;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class ViewportBackgroundTests
{
    [UnityTest, Timeout(600000)] public IEnumerator SurveyAllLevelBackgroundsAndSkyZoomCoverage()
    {
        GarageRaceSession.Active=false;
        if(GarageFrontend.Instance)Object.Destroy(GarageFrontend.Instance.gameObject);
        yield return null;
        string folder="Diagnostics/ViewportBackgrounds";
        Directory.CreateDirectory(folder);
        for(int level=1;level<=24;level++)
        {
            yield return SceneManager.LoadSceneAsync(GarageRaceSession.ScenePath(level));
            yield return new WaitForSeconds(.3f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(folder+"/Level"+level.ToString("00")+".png");
            yield return null;
            foreach(var sky in Object.FindObjectsByType<RRViewportBackdrop>(FindObjectsSortMode.None))
            {
                var camera=sky.view;
                camera.GetComponent<RRCameraAndHUD>().enabled=false;
                foreach(float zoom in new[]{3.64f,6.4f})
                foreach(float aspect in new[]{16f/9,2.4f})
                {
                    camera.orthographicSize=zoom;camera.aspect=aspect;
                    yield return null;
                    var bounds=sky.GetComponent<SpriteRenderer>().bounds;
                    var bottom=camera.ViewportToWorldPoint(new Vector3(0,0,8));
                    var top=camera.ViewportToWorldPoint(new Vector3(1,1,8));
                    Assert.LessOrEqual(bounds.min.x,bottom.x);Assert.LessOrEqual(bounds.min.y,bottom.y);
                    Assert.GreaterOrEqual(bounds.max.x,top.x);Assert.GreaterOrEqual(bounds.max.y,top.y);
                }
                camera.ResetAspect();
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(folder+"/Level"+level.ToString("00")+"-zoomed-out.png");
                yield return null;
            }
        }
    }
}
