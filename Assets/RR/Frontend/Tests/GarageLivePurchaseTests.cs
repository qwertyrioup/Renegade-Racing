using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RR.Frontend;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class GarageLivePurchaseTests
{
    // One-shot opt-in only. Ordinary test runs must never spend the user's coins.
    [UnityTest, Timeout(600000)] public IEnumerator BuyEquipAndDriveOriginalCoinSkins()
    {
        const string authorization="Diagnostics/authorized-live-garage-purchases.txt";
        if(!File.Exists(authorization)) Assert.Ignore("Live save purchases require the user's one-shot authorization marker.");
        File.Delete(authorization);
        GarageRaceSession.Active=false;
        yield return SceneManager.LoadSceneAsync("MainMenu");
        yield return null;
        var menu=GarageFrontend.Instance;
        var service=menu.Service;
        var assets=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");
        string folder="Diagnostics/GarageStore/LivePurchaseDrive";
        Directory.CreateDirectory(folder);
        if(!File.Exists(folder+"/checks.csv"))File.WriteAllText(folder+"/checks.csv","car,skin,coins,driven_distance\n");
        var completed=new System.Collections.Generic.HashSet<string>(File.ReadAllLines(folder+"/checks.csv").Skip(1)
            .Where(line=>!string.IsNullOrWhiteSpace(line)).Select(line=>string.Join(",",line.Split(',').Take(2))));
        Button Find(string name)=>Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b=>b.name==name);
        Button SkinAction(string skin)=>GameObject.Find("Skin "+skin).GetComponentsInChildren<Button>().First(b=>b.transform.parent.name=="Skin "+skin);
        int initial=service.Profile.coins,spent=0,driven=completed.Count;
        try
        {
            foreach(var car in service.Catalog.original_cars)
            {
                menu.BrowseCar(car.id);
                yield return null;
                if(!service.OwnsCar(car.id))
                {
                    var buy=Find("BUY");Assert.IsTrue(buy.interactable,car.id+" purchase should be enabled");
                    int before=service.Profile.coins;
                    buy.onClick.Invoke();yield return null;
                    Assert.IsTrue(service.OwnsCar(car.id));
                    Assert.AreEqual(before-car.price_coins,service.Profile.coins);
                    spent+=car.price_coins;
                }
                foreach(var skin in car.skins.Where(s=>s.unlock_method=="coins"))
                {
                    if(completed.Contains(car.id+","+skin.id)) continue;
                    menu.BrowseCar(car.id,"skins");
                    yield return null;
                    if(!service.OwnsSkin(car.id,skin.id))
                    {
                        var buy=SkinAction(skin.id);Assert.AreEqual("BUY",buy.name);Assert.IsTrue(buy.interactable);
                        int before=service.Profile.coins;
                        buy.onClick.Invoke();yield return null;
                        Assert.IsTrue(service.OwnsSkin(car.id,skin.id));
                        Assert.AreEqual(before-(int)skin.price,service.Profile.coins);
                        spent+=(int)skin.price;
                    }
                    var equip=SkinAction(skin.id);
                    if(equip.name!="EQUIPPED") {Assert.AreEqual("EQUIP",equip.name);Assert.IsTrue(equip.interactable);equip.onClick.Invoke();yield return null;}
                    Assert.AreEqual(car.id,service.Profile.selectedCar);
                    Assert.AreEqual(skin.id,service.SelectedSkin(car.id));
                    var reloaded=new GarageFileStore(Path.Combine(Application.persistentDataPath,"rr-garage-v1.json")).Load();
                    Assert.AreEqual(car.id,reloaded.selectedCar);
                    Assert.IsTrue(reloaded.skins.Contains(car.id+":"+skin.id));
                    Assert.IsTrue(reloaded.equippedSkins.Any(s=>s.car==car.id&&s.skin==skin.id));
                    yield return new WaitForSecondsRealtime(.4f);
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(folder+"/"+car.id+"-"+skin.id+"-garage.png");
                    Find("PLAY").onClick.Invoke();yield return null;
                    if(menu.ScreenName=="levels") {Find("LEVEL 1\n"+(service.MissionCleared(1,false)?"CLEARED":"OPEN")).onClick.Invoke();yield return null;}
                    Assert.AreEqual("briefing",menu.ScreenName);
                    Assert.IsTrue(Find("RACE").interactable);Find("RACE").onClick.Invoke();
                    yield return null;yield return null;
                    Assert.AreEqual("Level01",SceneManager.GetActiveScene().name);
                    var player=Object.FindFirstObjectByType<RRCameraAndHUD>().followTarget.GetComponentInParent<RRVehicleController>();
                    Assert.IsNotNull(player);
                    Assert.AreEqual(assets.Car(car.id).configuration.bodyGfx,player.car.bodyGfx);
                    var appearance=player.GetComponent<ModernVehicleAppearance>();
                    Assert.IsNotNull(appearance);Assert.AreEqual(skin.id,appearance.Skin);
                    Assert.IsTrue(appearance.BodyRenderer.enabled);
                    Assert.IsTrue(appearance.RearRenderer.enabled&&appearance.FrontRenderer.enabled);
                    float deadline=Time.realtimeSinceStartup+12;
                    while(!player.RaceStarted&&Time.realtimeSinceStartup<deadline)yield return null;
                    Assert.IsTrue(player.RaceStarted);
                    float startX=player.body.position.x;
                    RRMobileControls.Accelerate=true;
                    yield return new WaitForSeconds(3);
                    RRMobileControls.Accelerate=false;
                    float distance=player.body.position.x-startX;
                    Assert.Greater(distance,1,car.id+" / "+skin.id+" must actually drive from the grid");
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(folder+"/"+car.id+"-"+skin.id+"-drive.png");
                    File.AppendAllText(folder+"/checks.csv",car.id+","+skin.id+","+service.Profile.coins+","+distance.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+"\n");
                    driven++;
                    menu.ReturnFromRace("garage");
                    yield return new WaitUntil(()=>SceneManager.GetActiveScene().name=="MainMenu");
                    yield return null;
                }
            }
            Assert.AreEqual(36,driven);
            Assert.AreEqual(initial-spent,service.Profile.coins);
            File.WriteAllText(folder+"/summary.txt",$"36 equipped skins driven. This run spent {spent} coins. Balance {service.Profile.coins}.\n");
        }
        finally {RRMobileControls.Accelerate=false;GarageRaceSession.Active=false;Time.timeScale=1;}
    }
}
