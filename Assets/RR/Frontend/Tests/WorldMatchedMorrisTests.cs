using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RR.Frontend;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class WorldMatchedMorrisTests
{
    [Test] public void ImportedBodyAndWheelFramesUseNewSourceDimensions()
    {
        var c=ModernVehicleVisualCatalog.Load().Car("morris");
        Assert.AreEqual(1321,c.width);Assert.AreEqual(555,c.height);
        Assert.AreEqual(6,c.bodies.Length);
        foreach(var b in c.bodies){Assert.AreEqual(1321,b.sprite.texture.width);Assert.AreEqual(555,b.sprite.texture.height);}
        // v2 source wheels gained one border pixel; preserve their measured tight crop.
        bool v2=c.previews.Length==6;
        Assert.AreEqual(v2?new Rect(0,0,280,286):new Rect(0,0,279,285),c.rearWheel.rect);
        Assert.AreEqual(v2?new Rect(1,0,277,284):new Rect(1,0,276,283),c.frontWheel.rect);
        Assert.AreEqual(226.586f,c.rear.x,1f);Assert.AreEqual(1046.86f,c.front.x,1f);
    }
    [UnityTest] public IEnumerator SixNewSkinsRenderInGarageAndMorrisRendersInStore()
    {
        const string folder="Diagnostics/GarageStore/WorldMatched/Screenshots";Directory.CreateDirectory(folder);
        GarageRaceSession.Active=false;yield return SceneManager.LoadSceneAsync("MainMenu");yield return null;
        var menu=GarageFrontend.Instance;var a=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");
        string equipped=menu.Service.Profile.selectedCar;
        foreach(var skin in a.modernVisuals.Car("morris").bodies)
        {
            menu.BrowseCar("morris","skins");yield return null;
            GameObject.Find("Skin "+skin.key).GetComponent<Button>().onClick.Invoke();yield return null;
            Canvas.ForceUpdateCanvases();
            var images=GameObject.Find("Readable detail content").GetComponentsInChildren<Image>();
            Assert.IsTrue(images.Any(i=>i.sprite==a.PreviewSkin("morris",skin.key)));
            bool composite=a.HasCompositePreview("morris",skin.key);
            Assert.AreEqual(!composite,images.Any(i=>i.sprite==a.modernVisuals.Car("morris").rearWheel));
            Assert.AreEqual(!composite,images.Any(i=>i.sprite==a.modernVisuals.Car("morris").frontWheel));
            yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(folder+"/garage-"+skin.key+".png");yield return null;
        }
        menu.Navigate("store");yield return null;
        Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b=>b.name=="ORIGINAL").onClick.Invoke();yield return null;
        GameObject.Find("Car card morris").GetComponent<Button>().onClick.Invoke();yield return null;
        yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(folder+"/store.png");yield return null;
        Assert.AreEqual(equipped,menu.Service.Profile.selectedCar);Object.Destroy(menu.gameObject);yield return null;
    }
}
