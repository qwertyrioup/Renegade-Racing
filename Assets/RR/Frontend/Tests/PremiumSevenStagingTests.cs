using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RR.Frontend;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public class PremiumSevenStagingTests
{
    const string Folder="Diagnostics/GarageStore/PremiumSevenStaging";
    static PremiumSevenArtCatalog Catalog()=>UnityEditor.AssetDatabase.LoadAssetAtPath<PremiumSevenArtCatalog>("Assets/RR/Cars/Game/Premium/PremiumSevenReview.asset");
    static string Physics(RRVehicleController p)=>JsonUtility.ToJson(p.car)+"|"+p.body.mass+"|"+p.chassis.density+"|"+string.Join(";",p.chassis.points.Select(v=>v.ToString("R")))+"|"+p.rear.collider.radius+"|"+p.front.collider.radius+"|"+p.rear.axle.GetComponent<SpringJoint2D>().frequency+"|"+p.front.axle.GetComponent<SpringJoint2D>().frequency;
    [Test] public void ExactlySevenApprovedCarsHaveSixCompleteSkinsAndWorkingFallbacks()
    {
        var c=Catalog();Assert.NotNull(c);Assert.AreEqual(4,c.cars.Length);Assert.AreEqual(24,c.cars.Sum(x=>x.skins.Length));
        var a=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");
        foreach(var row in c.cars)
        {
            Assert.IsFalse(new[]{"skybreaker","titan_crusher"}.Contains(row.id));Assert.NotNull(row.fallbackBody);
            foreach(var s in row.skins){Assert.NotNull(s.assembled);Assert.NotNull(s.body);Assert.NotNull(s.front);Assert.NotNull(s.rear);Assert.NotNull(s.fallback);Assert.AreEqual(UnityEditor.AssetDatabase.GetAssetPath(s.assembled),UnityEditor.AssetDatabase.GetAssetPath(a.Skin(row.id,s.id)),row.id+":"+s.id);}
            Assert.IsTrue(a.Car(row.id).previewIncludesWheels);Assert.IsNull(a.Car(row.id).racePrefab,"Staging must not invent or enable a premium physics rig");
        }
        Assert.IsFalse(GarageSettings.Load().enableProductionBilling);
    }
    [UnityTest] public IEnumerator GaragePremiumStoreAndSkinStoreShowAllFortyTwoAssembledCars()
    {
        string folder=Folder+"/Menus42";Directory.CreateDirectory(folder);GarageRaceSession.Active=false;
        yield return SceneManager.LoadSceneAsync("MainMenu");yield return null;
        var menu=GarageFrontend.Instance;string selected=menu.Service.Profile.selectedCar;
        foreach(var c in Catalog().cars)
        {
            menu.Navigate("store");yield return null;Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b=>b.name=="PREMIUM").onClick.Invoke();yield return null;
            GameObject.Find("Car card "+c.id).GetComponent<Button>().onClick.Invoke();yield return null;
            yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(folder+"/store-"+c.id+".png");yield return null;
            foreach(var s in c.skins)
            {
                menu.BrowseCar(c.id,"skins");yield return null;GameObject.Find("Skin "+s.id).GetComponent<Button>().onClick.Invoke();yield return null;
                var body=GameObject.Find("Readable detail content").GetComponentsInChildren<Image>().First(i=>i.sprite==s.assembled);
                var parts=body.transform.parent.GetComponentsInChildren<Image>();Assert.IsFalse(parts.Any(i=>i.sprite==s.rear||i.sprite==s.front),"Assembled UI preview must have no additional wheels");
                yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(folder+"/"+c.id+"-"+s.id+".png");yield return null;
            }
        }
        Assert.AreEqual(selected,menu.Service.Profile.selectedCar);Object.Destroy(menu.gameObject);yield return null;
    }
    [UnityTest] public IEnumerator AllSevenDriveNativeRoadAndShowSixSkinsFlatAndOnSteepSlopes()
        =>Capture(false);
    [UnityTest] public IEnumerator IsolatedDefaultCarsShowWheelsClearlyInTheActualFlatAndSlopeWorld()
        =>Capture(true);
    IEnumerator Capture(bool isolated)
    {
        string folder=Folder+(isolated?"/GameplayIsolated":"/Gameplay");Directory.CreateDirectory(folder);var a=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");
        string csv="car,grade_deg,distance_m,wheel_turn_deg,physics_unchanged\n";
        try
        {
            foreach(var c in Catalog().cars)
            {
                Time.timeScale=1;RRMobileControls.Accelerate=false;GarageRaceSession.Active=false;
                yield return SceneManager.LoadSceneAsync(GarageRaceSession.ScenePath(1));yield return null;
                var old=Object.FindFirstObjectByType<RRVehicleController>();Vector2 start=old.body.position;var hud=Object.FindFirstObjectByType<RRCameraAndHUD>();
                var oldFx=old.GetComponent<RRVehicleEffects>();old.gameObject.SetActive(false);
                var root=Object.Instantiate(a.Car("morris").racePrefab);var p=root.GetComponent<RRVehicleController>();root.transform.position+=(Vector3)(start-p.body.position);root.SetActive(true);
                p.levelBottom=old.levelBottom;p.waterVolumes=old.waterVolumes;p.GetComponent<RRVehicleEffects>().hud=oldFx.hud;hud.followTarget=p.body.transform;
                // Rebind the same cached references that a normal garage rig replacement updates.
                // No camera algorithm or serialized scene property is changed.
                var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic;
                typeof(RRCameraAndHUD).GetField("followedBody",flags).SetValue(hud,p.body);
                typeof(RRCameraAndHUD).GetField("player",flags).SetValue(hud,p);
                string before=Physics(p);var view=root.AddComponent<PremiumSevenGameplayReview>();view.Initialize(p,c,Catalog().bodyMaterial);
                yield return new WaitForSeconds(.5f);Assert.IsTrue(view.Body.isVisible);Assert.AreEqual(before,Physics(p));
                if(isolated)new GameObject("Review-only rival rendering mask").AddComponent<PremiumReviewRivalMask>();
                var captureSkins=isolated?new[]{c.Skin("default")}:c.skins;
                Time.timeScale=0;
                foreach(var s in captureSkins)
                {
                    view.SetSkin(s.id);yield return null;Assert.IsFalse(view.UsingAssembledFallback);CheckWheels(p,view);Assert.AreEqual(before,Physics(p));
                    yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(folder+"/"+c.id+"-"+s.id+"-flat.png");yield return null;
                    view.SetSkin(s.id,true);Assert.IsTrue(view.UsingAssembledFallback);Assert.IsFalse(view.Rear.enabled);Assert.IsFalse(view.Front.enabled);
                }
                view.SetSkin("default");Time.timeScale=1;float deadline=Time.time+22,initialX=p.body.position.x,angle=view.Rear.transform.eulerAngles.z,turns=0,grade=0;
                while(Time.time<deadline)
                {
                    RRMobileControls.Accelerate=true;yield return null;
                    float now=view.Rear.transform.eulerAngles.z;turns+=Mathf.Abs(Mathf.DeltaAngle(angle,now));angle=now;
                    grade=Mathf.Abs(Mathf.DeltaAngle(0,p.body.rotation));
                    if(p.Grounded&&p.body.position.x>start.x+2&&grade>=25&&grade<80)break;
                }
                RRMobileControls.Accelerate=false;Assert.Greater(turns,90);Assert.GreaterOrEqual(grade,25,"Drive must reach an actual steep road slope: "+c.id);Assert.IsTrue(p.Grounded);
                csv+=c.id+","+grade+","+(p.body.position.x-initialX)+","+turns+","+(before==Physics(p))+"\n";
                Time.timeScale=0;
                foreach(var s in captureSkins)
                {
                    view.SetSkin(s.id);yield return null;CheckWheels(p,view);Assert.AreEqual(before,Physics(p));
                    yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(folder+"/"+c.id+"-"+s.id+"-slope.png");yield return null;
                }
                view.SetSkin("default",true);yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(folder+"/"+c.id+"-assembled-fallback-slope.png");yield return null;
                Time.timeScale=1;
            }
        }
        finally{Time.timeScale=1;RRMobileControls.Accelerate=false;File.WriteAllText(Folder+(isolated?"/native-driving-isolated.csv":"/native-driving.csv"),csv);}
    }
    static void CheckWheels(RRVehicleController p,PremiumSevenGameplayReview view)
    {
        Assert.IsTrue(view.Body.isVisible);Assert.IsTrue(view.Rear.enabled);Assert.IsTrue(view.Front.enabled);
        Assert.AreSame(p.rear.Body.transform,view.Rear.transform.parent);Assert.AreSame(p.front.Body.transform,view.Front.transform.parent);
        Assert.AreEqual(Vector3.zero,view.Rear.transform.localPosition);Assert.AreEqual(Vector3.zero,view.Front.transform.localPosition);
        Assert.AreEqual(p.rear.collider.radius*2,view.Rear.sprite.bounds.size.x*view.Rear.transform.localScale.x,.0001f);
        Assert.AreEqual(p.front.collider.radius*2,view.Front.sprite.bounds.size.x*view.Front.transform.localScale.x,.0001f);
    }
}

// Test-only visibility mask: opponents continue playing their existing recordings.
[DefaultExecutionOrder(30000)]
public sealed class PremiumReviewRivalMask:MonoBehaviour
{
    (Renderer,bool)[] prior;
    void Awake(){prior=Object.FindObjectsByType<RRReplayGhost>(FindObjectsSortMode.None).SelectMany(g=>g.GetComponentsInChildren<Renderer>(true)).Select(r=>(r,r.enabled)).ToArray();}
    void LateUpdate(){foreach(var p in prior)if(p.Item1)p.Item1.enabled=false;}
    void OnDestroy(){foreach(var p in prior)if(p.Item1)p.Item1.enabled=p.Item2;}
}
