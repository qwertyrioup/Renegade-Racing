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
using TMPro;
using UnityEngine.EventSystems;
using System.Security.Cryptography;
using System.Text;

public class GarageTests
{
    private sealed class MemoryStore:IProfileStore
    {
        private string json;public bool fail;
        public GarageProfile Load()=>json==null?new GarageProfile():JsonUtility.FromJson<GarageProfile>(json);
        public void Save(GarageProfile p){if(fail)throw new IOException("disk unavailable");json=JsonUtility.ToJson(p);}
    }
    private GarageService Service(MemoryStore store=null,bool art=true,GarageSettings settings=null,GarageMockBilling billing=null)
        => new GarageService(GarageCatalog.Load(),settings??new GarageSettings(),store??new MemoryStore(),(c,s)=>art,billing==null?(Func<PurchaseProof,bool>)(_=>false):billing.Verify);
    [Test] public void CatalogHasExactCountsAndPrices()
    {
        var c=GarageCatalog.Load();Assert.AreEqual(18,c.Cars.Count());Assert.AreEqual(108,c.Cars.Sum(v=>v.skins.Length));Assert.AreEqual(43,c.Products.Length);
        Assert.Contains(c.no_ads.iap_product_id, c.Products);
        Assert.IsEmpty(c.premium_bundle.iap_product_id);Assert.AreEqual(0,c.Car("morris").price_coins);
        CollectionAssert.AreEqual(new[] {0,1800,3000,4500,6000,7500,9000,11500,14000,17000,21000,32000},
            c.original_cars.Select(car => car.price_coins));
        Assert.AreEqual(5.99d, c.Car("skybreaker").price_usd);
        CollectionAssert.AreEqual(new[] {2000,6000,14000}, c.coin_packs.Select(pack => pack.coins));
        CollectionAssert.AreEqual(new[] {1.99d,4.99d,9.99d}, c.coin_packs.Select(pack => pack.price_usd));
        foreach(var car in c.Cars){Assert.AreEqual(6,car.skins.Length);CollectionAssert.AreEquivalent(new[]{0d,500d,1500d,4000d,.99d,1.99d},car.skins.Select(s=>s.price));}
    }
    [Test] public void CoinPurchasesAreAtomicPersistedAndCannotDuplicate()
    {
        var store=new MemoryStore();var s=Service(store);Assert.IsFalse(s.BuyCar("littlefoot",out _));Assert.AreEqual(0,s.Profile.coins);
        Assert.IsTrue(s.ClaimReward("test-race",2000,2,out _));Assert.IsFalse(s.ClaimReward("test-race",2000,2,out _));
        Assert.IsTrue(s.BuyCar("littlefoot",out _));Assert.AreEqual(200,s.Profile.coins);Assert.IsFalse(s.BuyCar("littlefoot",out _));
        var reload=Service(store);Assert.IsTrue(reload.OwnsCar("littlefoot"));Assert.AreEqual(200,reload.Profile.coins);
        store.fail=true;Assert.IsFalse(reload.ClaimReward("second-race",100,3,out _));Assert.AreEqual(200,reload.Profile.coins);
    }
    [Test] public void GuestCanFinishRacesButCannotSpendCreditsOrUnlockCars()
    {
        var store = new MemoryStore();
        var service = new GarageService(GarageCatalog.Load(), new GarageSettings { enableUpgradePurchases = true },
            store, (_, _) => true, _ => false, requireAccountForUnlocks: true);
        Assert.IsTrue(service.ClaimReward("guest-test-funds", 50000, 18, out _));
        Assert.IsFalse(service.BuyCar("littlefoot", out _));
        Assert.IsFalse(service.BuySkin("morris", "shadow", out _));
        Assert.IsFalse(service.BuyUpgrade("morris", "engine", out _));
        Assert.AreEqual(50000, service.Profile.coins);

        Assert.IsTrue(service.FinishCampaignRace("guest-finish-18", GarageCampaign.Stage(18), 1, 0,
            100, out _, out _));
        Assert.IsFalse(service.OwnsCar("legendary"));
        Assert.IsTrue(service.OwnsCar("morris"));
        CollectionAssert.Contains(store.Load().pendingAccountCarUnlocks, "legendary");
    }
    [UnityTest] public IEnumerator InterstitialRequiresTwoSavedRacesAndNoAdsSuppressesIt()
    {
        if (!Application.isEditor) Assert.Ignore("This flow uses the isolated Editor billing mock.");
        GarageRaceSession.Active = false;
        yield return SceneManager.LoadSceneAsync("MainMenu");
        var menu = GarageFrontend.Instance;
        var mock = new GarageMockBilling("interstitial-test");
        var service = Service(billing: mock);
        typeof(GarageFrontend).GetProperty(nameof(GarageFrontend.Service)).SetValue(menu, service);
        var stage = GarageCampaign.Stage(1);
        int shown = 0;
        Action resume = null;
        GarageRaceInterstitials.ShowIfReady = complete => { shown++; resume = complete; return true; };
        try
        {
            void Finish(string run)
            {
                Assert.IsTrue(service.FinishCampaignRace(run, stage, 7, 0, 0, out int coins, out _));
                menu.ShowRaceResults(stage, 7, 7, 35, 0, 12, 0, false, true, coins, null, null);
            }
            Button Leave() => GameObject.Find("Pit Lane Report").transform.Find("LEVELS").GetComponent<Button>();

            Finish("ad-race-1");
            Assert.AreEqual(1, service.Profile.completedRacesInAdCycle);
            Assert.IsFalse(service.FinishCampaignRace("ad-race-1", stage, 7, 0, 0, out _, out _));
            Assert.AreEqual(1, service.Profile.completedRacesInAdCycle);
            Leave().onClick.Invoke();
            Assert.AreEqual(0, shown);
            yield return null;
            yield return null;

            Finish("ad-race-2");
            var leaveSecond = Leave();
            Assert.AreEqual(0, shown);
            leaveSecond.onClick.Invoke();
            leaveSecond.onClick.Invoke();
            Assert.AreEqual(1, shown);
            Assert.AreEqual("results", menu.ScreenName);
            resume();
            yield return null;
            yield return null;

            Assert.IsTrue(mock.Purchase(service, service.Catalog.no_ads.iap_product_id, GaragePurchaseState.Purchased,
                "no-ads-order", out _));
            Assert.IsTrue(service.OwnsNoAds);
            Assert.IsFalse(mock.Purchase(service, service.Catalog.no_ads.iap_product_id, GaragePurchaseState.Purchased,
                "no-ads-order-2", out _));
            Finish("ad-race-3");
            Finish("ad-race-4");
            Leave().onClick.Invoke();
            Assert.AreEqual(1, shown);
        }
        finally
        {
            GarageRaceInterstitials.ShowIfReady = null;
            UnityEngine.Object.Destroy(menu.gameObject);
        }
        yield return null;
    }
    [Test] public void MockCoinPacksCreditOncePerTransactionAndPersist()
    {
        if (!Application.isEditor) Assert.Ignore("Coin packs are available in Editor mock billing only.");
        var mock = new GarageMockBilling("coin-pack-test");
        var store = new MemoryStore();
        var wallet = Service(store, billing: mock);
        var pack = wallet.Catalog.coin_packs[0];
        foreach (var state in new[] { GaragePurchaseState.Pending, GaragePurchaseState.Failed, GaragePurchaseState.Cancelled, GaragePurchaseState.Unverified })
            Assert.IsFalse(mock.Purchase(wallet, pack.iap_product_id, state, "order-1", out _));
        Assert.AreEqual(0, wallet.Profile.coins);
        Assert.IsFalse(wallet.AcceptPurchase(new PurchaseProof { product = pack.iap_product_id, transaction = "forged" }, out _));
        store.fail = true;
        Assert.IsFalse(mock.Purchase(wallet, pack.iap_product_id, GaragePurchaseState.Purchased, "order-1", out _));
        Assert.AreEqual(0, wallet.Profile.coins);
        store.fail = false;
        Assert.IsTrue(mock.Purchase(wallet, pack.iap_product_id, GaragePurchaseState.Purchased, "order-1", out _));
        Assert.IsFalse(mock.Purchase(wallet, pack.iap_product_id, GaragePurchaseState.Purchased, "order-1", out _));
        var reload = Service(store, billing: mock);
        Assert.AreEqual(2000, reload.Profile.coins);
        Assert.IsFalse(mock.Purchase(reload, pack.iap_product_id, GaragePurchaseState.Purchased, "order-1", out _));
        Assert.IsTrue(mock.Purchase(reload, pack.iap_product_id, GaragePurchaseState.Purchased, "order-2", out _));
        Assert.IsTrue(reload.BuyCar("littlefoot", out _));
        Assert.AreEqual(2200, Service(store, billing: mock).Profile.coins);
    }

    [UnityTest] public IEnumerator CoinShopOpensFromStoreAndShowsAllThreePacks()
    {
        GarageRaceSession.Active = false;
        yield return SceneManager.LoadSceneAsync("MainMenu");
        var menu = GarageFrontend.Instance;
        try
        {
            menu.Navigate("store");
            GameObject.Find("COIN SHOP").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual("coins", menu.ScreenName);
            var shop = GameObject.Find("Coin shop");
            Assert.NotNull(shop.transform.Find("Wallet balance"));
            foreach (var pack in menu.Service.Catalog.coin_packs)
                Assert.NotNull(shop.transform.Find(pack.name));
            Assert.AreEqual(0, shop.GetComponentsInChildren<Button>().Count(b => b.name == "TEST BUY"));
            shop.transform.Find("‹ STORE").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual("store", menu.ScreenName);
        }
        finally { UnityEngine.Object.Destroy(menu.gameObject); }
        yield return null;
    }
    [Test] public void CampaignConditionsRewardsAndFinalClearPersist()
    {
        var store = new MemoryStore();
        var service = Service(store);
        var first = GarageCampaign.Stage(1);
        Assert.IsFalse(service.FinishCampaignRace("locked", GarageCampaign.Stage(2), 1, 10, 10, out _, out _));
        Assert.IsTrue(service.FinishCampaignRace("last", first, 7, 0, 10, out int lastAward, out _, 31, 12, 12, 7));
        Assert.AreEqual(10, lastAward);
        Assert.IsFalse(service.RecordFor(1).allCoins);
        Assert.AreEqual(1, service.Profile.highestLevel);
        store.fail = true;
        Assert.IsFalse(service.FinishCampaignRace("qualifying", first, 6, 5, 10, out _, out _));
        Assert.AreEqual(1, service.Profile.highestLevel);
        store.fail = false;
        Assert.IsTrue(service.FinishCampaignRace("qualifying", first, 6, 5, 10, out int awarded, out _, 40, 12, 12, 7));
        Assert.AreEqual(215, awarded);
        var record = Service(store).RecordFor(1);
        Assert.AreEqual(6, record.bestPlace);
        Assert.AreEqual(31f, record.bestSeconds);
        Assert.AreEqual(12, record.bestCoins);
        Assert.AreEqual(215, record.bestEarnings);
        Assert.IsTrue(record.allCoins);
        Assert.AreEqual(2, service.Profile.highestLevel);
        Assert.IsFalse(service.FinishCampaignRace("qualifying", first, 6, 5, 10, out _, out _));
        Assert.IsTrue(service.FinishCampaignRace("replay", first, 6, 5, 10, out int replayAward, out _));
        Assert.AreEqual(15, replayAward);
        for (int level = 2; level <= GarageCampaign.OriginalCount; level++)
        {
            var stage = GarageCampaign.Stage(level);
            if (stage.PlaceTarget < 7)
            {
                Assert.IsTrue(service.FinishCampaignRace($"fail:{level}", stage, stage.PlaceTarget + 1, 0, 0, out _, out _));
                Assert.AreEqual(level, service.Profile.highestLevel);
            }
            float progress = stage.BonusType == "position" ? 1 : stage.BonusTarget;
            Assert.IsTrue(service.FinishCampaignRace($"pass:{level}", stage, stage.PlaceTarget, progress, 0, out _, out _));
        }
        var reloaded = Service(store);
        Assert.AreEqual(GarageCampaign.OriginalCount, reloaded.Profile.highestLevel);
        Assert.IsTrue(reloaded.Profile.campaignComplete);
        Assert.IsTrue(reloaded.OwnsCar("the_duke"));
        Assert.IsTrue(reloaded.OwnsCar("legendary"));
        Assert.IsFalse(reloaded.OwnsCar("desert_fang"));
        int savedCoins = reloaded.Profile.coins;
        Assert.IsTrue(reloaded.FinishCampaignRace("late-replay", first, 1, 5, 10, out int lateAward, out _));
        Assert.AreEqual(70, lateAward);
        Assert.AreEqual(savedCoins + lateAward, Service(store).Profile.coins);
    }

    [UnityTest] public IEnumerator RecordingMenuEffectsAndHoverRecords()
    {
        GarageRaceSession.Active=false;
        yield return SceneManager.LoadSceneAsync("MainMenu");
        var menu=GarageFrontend.Instance;
        var service=Service();
        Assert.IsTrue(service.FinishCampaignRace("effects",GarageCampaign.Stage(1),6,0,20,out _,out _,31,3,31,7));
        typeof(GarageFrontend).GetProperty(nameof(GarageFrontend.Service)).SetValue(menu,service);
        menu.Navigate("levels");
        yield return new WaitForSecondsRealtime(.4f);
        var banner=GameObject.Find("New level");
        Assert.IsNotNull(banner);
        Assert.That(UnityEngine.Object.FindObjectsByType<GarageMenuMotion>(FindObjectsSortMode.None)
            .Count(m=>m.motion==GarageMenuMotion.Motion.Snow),Is.EqualTo(20));
        Assert.That(UnityEngine.Object.FindObjectsByType<GarageMenuMotion>(FindObjectsSortMode.None)
            .Any(m=>m.motion==GarageMenuMotion.Motion.MissionLight),Is.True);
        var completed = GameObject.Find("M1 earned").GetComponentInChildren<Image>();
        var lights = UnityEngine.Object.FindObjectsByType<Image>(FindObjectsSortMode.None)
            .Where(i=>i.name.StartsWith("Mission light")).ToArray();
        Assert.IsTrue(lights.Any(i=>i.color.g > i.color.r*2),"Completed mission must be green");
        Assert.IsTrue(lights.Any(i=>i.color.r > i.color.g*2),"Incomplete mission must be red");
        Assert.IsNull(GameObject.Find("Tab fill"));
        var point=banner.GetComponent<RectTransform>().anchoredPosition;
        yield return new WaitForSecondsRealtime(.17f);
        Assert.AreNotEqual(point,banner.GetComponent<RectTransform>().anchoredPosition);
        var first=UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b=>b.name=="LEVEL 1\nCLEARED");
        ExecuteEvents.Execute(first.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerEnterHandler);
        Assert.IsTrue(UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)
            .Any(t=>t.text.Contains("Mission One")&&t.text.Contains("Best earnings")&&t.text.Contains("70")));
        Directory.CreateDirectory("Diagnostics/CampaignMenus");
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot("Diagnostics/CampaignMenus/Recording-map-effects.png");
        yield return null;
        ExecuteEvents.Execute(first.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerExitHandler);
        Assert.IsTrue(UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)
            .Any(t=>t.text=="Hover over a level for more information"));
        first.onClick.Invoke();
        yield return null;
        Assert.IsNotNull(GameObject.Find("Menu fade"));
        yield return new WaitForSecondsRealtime(.4f);
        Assert.IsNull(GameObject.Find("Menu fade"));
        Assert.AreEqual("briefing",menu.ScreenName);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot("Diagnostics/CampaignMenus/Recording-briefing-rewards.png");
        yield return null;
        menu.Navigate("levels");
        UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .First(b=>b.name=="LEVEL 2\nOPEN").onClick.Invoke();
        yield return new WaitForSecondsRealtime(.4f);
        var rewardPreview=GameObject.Find("Garage Vehicle Preview - the_duke - default");
        Assert.IsNotNull(rewardPreview,"Car reward must use the assembled full vehicle preview");
        Assert.AreEqual(GarageVehiclePreviews.Load("the_duke","default"),rewardPreview.GetComponent<Image>().sprite);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot("Diagnostics/CampaignMenus/Level02-full-car-reward.png");
        yield return null;
        UnityEngine.Object.Destroy(menu.gameObject);
        yield return null;
    }

    [UnityTest] public IEnumerator MockGoogleAccountWorksAcrossHomeAndSettingsInEditor()
    {
        if (!Application.isEditor) Assert.Ignore("Mock Google accounts only exist in the Unity Editor.");
        GarageRaceSession.Active = false;
        yield return SceneManager.LoadSceneAsync("MainMenu");
        var menu = GarageFrontend.Instance;
        try
        {
            var profile = menu.Service.Profile;
            int coins = profile.coins;
            string selectedCar = profile.selectedCar;
            menu.Navigate("main");
            var home = GameObject.Find("Home Google account");
            Assert.NotNull(home);
            Assert.AreEqual("Editor mock · guest", GarageGoogleIdentity.Status);
            var homeSignIn = home.transform.Find("MOCK GOOGLE SIGN-IN").GetComponent<Button>();
            Assert.IsTrue(homeSignIn.interactable);
            homeSignIn.onClick.Invoke();
            Assert.AreEqual("Editor mock · Test Racer", GarageGoogleIdentity.Status);

            menu.Navigate("settings");
            var settings = GameObject.Find("Settings Google account");
            Assert.NotNull(settings);
            var settingsSignOut = settings.transform.Find("MOCK SIGN-OUT").GetComponent<Button>();
            Assert.IsTrue(settingsSignOut.interactable);
            settingsSignOut.onClick.Invoke();
            Assert.AreEqual("Editor mock · guest", GarageGoogleIdentity.Status);
            Assert.AreSame(profile, menu.Service.Profile);
            Assert.AreEqual(coins, profile.coins);
            Assert.AreEqual(selectedCar, profile.selectedCar);
        }
        finally
        {
            if (GarageGoogleIdentity.ButtonLabel == "MOCK SIGN-OUT") GarageGoogleIdentity.PressAccountButton();
            UnityEngine.Object.Destroy(menu.gameObject);
        }
        yield return null;
    }

    [UnityTest] public IEnumerator RealFinishOpensResultsAndNextLevel()
    {
        GarageRaceSession.Active = false;
        yield return SceneManager.LoadSceneAsync("MainMenu");
        var menu = GarageFrontend.Instance;
        var service = Service();
        typeof(GarageFrontend).GetProperty(nameof(GarageFrontend.Service)).SetValue(menu, service);
        menu.Navigate("levels");
        Button Find(string label) => UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .First(b => b.name == label);
        try
        {
            yield return new WaitForSecondsRealtime(.4f);
            yield return CaptureCampaignScreen("Level-map-new-game");
            Assert.NotNull(GameObject.Find("Desert Route Atlas"));
            Find("Level 2").onClick.Invoke();
            Assert.IsFalse(Find("Play selected level").interactable);
            Find("Level 1").onClick.Invoke();
            Assert.IsTrue(Find("Play selected level").interactable);
            Find("Play selected level").onClick.Invoke();
            Assert.AreEqual("briefing", menu.ScreenName);
            Assert.IsTrue(UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(t=>t.text=="MISSION TWO"));
            Find("GARAGE").onClick.Invoke();
            Assert.AreEqual("garage", menu.ScreenName);
            Find("PLAY").onClick.Invoke();
            Assert.AreEqual("briefing", menu.ScreenName);
            yield return new WaitForSecondsRealtime(.4f);
            yield return CaptureCampaignScreen("Level01-briefing");
            Find("RACE").onClick.Invoke();
            yield return null;
            yield return null;
            Assert.AreEqual("Level01", SceneManager.GetActiveScene().name);
            var finish = UnityEngine.Object.FindFirstObjectByType<RRFinishTrigger>();
            var player = finish.player;
            yield return new WaitUntil(() => player.RaceStarted);
            yield return new WaitForSeconds(.12f);
            Vector2 target = new Vector2(350,8);
            Vector2 delta = target - player.body.position;
            foreach (var body in player.GetComponentsInChildren<Rigidbody2D>())
            {
                body.position += delta;
                body.linearVelocity = Vector2.zero;
                body.angularVelocity = 0;
            }
            Physics2D.SyncTransforms();
            float deadline = Time.realtimeSinceStartup + 18;
            while (menu.ScreenName != "results" && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(player.RaceFinished);
            Assert.AreEqual("results", menu.ScreenName);
            Assert.AreEqual(2, service.Profile.highestLevel);
            Assert.AreEqual(1, service.RecordFor(1).bestPlace);
            Assert.Greater(service.RecordFor(1).bestSeconds, 0);
            Assert.IsTrue(Find("NEXT RACE").interactable);
            Assert.NotNull(GameObject.Find("Pit Lane Report"));
            Assert.NotNull(GameObject.Find("Illustrated pit lane"));
            Assert.NotNull(GameObject.Find("PLACE card"));
            Assert.NotNull(GameObject.Find("TIME card"));
            Assert.NotNull(GameObject.Find("COINS COLLECTED card"));
            yield return new WaitForSecondsRealtime(.4f);
            yield return CaptureCampaignScreen("Level01-results");
            Find("NEXT RACE").onClick.Invoke();
            yield return null;
            yield return null;
            Assert.AreEqual("Level02", SceneManager.GetActiveScene().name);
            menu.ReturnFromRace("garage");
            yield return null;
            yield return null;
            Assert.AreEqual("garage", menu.ScreenName);
            Assert.That(service.Profile.selectedCar, Is.EqualTo("morris"));
        }
        finally
        {
            GarageRaceSession.Active = false;
            UnityEngine.Object.Destroy(menu.gameObject);
        }
        yield return null;
    }

    private static IEnumerator CaptureCampaignScreen(string fileName)
    {
        if (Application.isBatchMode) yield break;
        const string folder = "Diagnostics/CampaignMenus";
        Directory.CreateDirectory(folder);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, fileName + ".png"));
        yield return null;
    }

    [Test] public void SkinsRequireCarArtAndFundsAndNeverAlterConfiguration()
    {
        var s=Service();s.ClaimReward("seed",10000,1,out _);var skin=s.Catalog.Car("littlefoot").skins[1];
        Assert.IsFalse(s.BuySkin("littlefoot",skin.id,out _));s.BuyCar("littlefoot",out _);
        Assert.IsTrue(s.BuySkin("littlefoot",skin.id,out _));Assert.IsFalse(s.BuySkin("littlefoot",skin.id,out _));
        Assert.IsTrue(s.Equip("littlefoot",skin.id,out _));Assert.AreEqual(skin.id,s.SelectedSkin("littlefoot"));
        var missing=Service(art:false);missing.ClaimReward("seed",100000,1,out _);Assert.IsFalse(missing.BuyCar("littlefoot",out _));Assert.IsFalse(missing.BuySkin("morris",missing.Catalog.Car("morris").skins[1].id,out _));Assert.AreEqual(100000,missing.Profile.coins);
        Assert.IsFalse(s.ClaimReward("negative",-1,1,out _));
    }
    [Test] public void BillingPendingFailedAndUnverifiedNeverGrantAndRetiredBundleIsDisabled()
    {
        var mock=new GarageMockBilling("test-only");var store=new MemoryStore();var s=Service(store,billing:mock);
        var product=s.Catalog.Car("desert_fang").iap_product_id;
        foreach(var state in new[]{GaragePurchaseState.Pending,GaragePurchaseState.Failed,GaragePurchaseState.Cancelled,GaragePurchaseState.Unverified})
            Assert.IsFalse(mock.Purchase(s,product,state,"pending",out _));
        Assert.IsFalse(s.AcceptPurchase(new PurchaseProof{product=product,transaction="forged"},out _));
        Assert.IsFalse(s.Catalog.Products.Contains(""));
        Assert.IsEmpty(s.Catalog.premium_bundle.contents);
        Assert.IsTrue(mock.Purchase(s,product,GaragePurchaseState.Purchased,"single-order",out _));
        Assert.IsFalse(mock.Purchase(s,product,GaragePurchaseState.Purchased,"single-order",out _));
        Assert.IsTrue(s.OwnsCar("desert_fang"));
        foreach(var skin in s.Catalog.Car("desert_fang").skins.Where(k=>k.currency=="USD"))Assert.IsFalse(s.OwnsSkin("desert_fang",skin.id));
        Assert.IsTrue(Service(store,billing:mock).OwnsCar("desert_fang"));
        Assert.IsFalse(Service(store).OwnsCar("desert_fang"));
    }
    [Test] public void UpgradesAreGatedAndFiveLevelsUseExactProposalCosts()
    {
        var s=Service();s.ClaimReward("seed",100000,1,out _);Assert.IsFalse(s.BuyUpgrade("morris","engine",out _));Assert.AreEqual(100000,s.Profile.coins);
        var settings=new GarageSettings{enableUpgradePurchases=true};s=Service(settings:settings);s.ClaimReward("seed",100000,1,out _);
        foreach(var cat in settings.upgradeCategories){int before=s.Profile.coins;for(int i=0;i<5;i++)Assert.IsTrue(s.BuyUpgrade("morris",cat,out _));Assert.AreEqual(before-6250,s.Profile.coins);Assert.IsFalse(s.BuyUpgrade("morris",cat,out _));}
        Assert.IsFalse(settings.enableUpgradeGameplayEffects);
    }
    [Test] public void SignedEntitlementsBindAccountProductAndApplicationAndRestoreOffline()
    {
        using(var rsa=RSA.Create())
        {
            rsa.KeySize=2048;var key=rsa.ExportParameters(false);
            var verifier=new GarageEntitlementVerifier(Convert.ToBase64String(key.Modulus),Convert.ToBase64String(key.Exponent),"account-a","test.app");
            string product=GarageCatalog.Load().Car("desert_fang").iap_product_id;
            var payload=JsonUtility.ToJson(new GarageEntitlementVerifier.Entitlement{product=product,transaction="verified-order",account="account-a",application="test.app",state="PURCHASED"});
            var proof=new PurchaseProof{product=product,transaction="verified-order",account="account-a",payload=payload,signature=Convert.ToBase64String(rsa.SignData(Encoding.UTF8.GetBytes(payload),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))};
            Assert.IsTrue(verifier.Verify(proof));var store=new MemoryStore();var s=new GarageService(GarageCatalog.Load(),new GarageSettings(),store,(c,k)=>true,verifier.Verify);Assert.IsTrue(s.AcceptPurchase(proof,out _));
            var offline=new GarageService(GarageCatalog.Load(),new GarageSettings(),store,(c,k)=>true,verifier.Verify);Assert.IsTrue(offline.OwnsCar("desert_fang"));
            var restored=new GarageService(GarageCatalog.Load(),new GarageSettings(),new MemoryStore(),(c,k)=>true,verifier.Verify);Assert.IsTrue(restored.AcceptPurchase(proof,out _));
            proof.product="premium.car.skybreaker";Assert.IsFalse(verifier.Verify(proof));proof.product=product;proof.payload=payload.Replace("test.app","other.app");Assert.IsFalse(verifier.Verify(proof));
        }
    }
    [Test] public void SaveBackupRecoversWithoutOverwritingCorruptFiles()
    {
        string dir=Path.Combine(Application.temporaryCachePath,"garage-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);string path=Path.Combine(dir,"profile.json");
        var file=new GarageFileStore(path);var p=file.Load();p.coins=100;file.Save(p);p.coins=200;file.Save(p);File.WriteAllText(path,"broken");Assert.AreEqual(100,new GarageFileStore(path).Load().coins);
        File.WriteAllText(path+".bak","broken too");Assert.Throws<IOException>(()=>new GarageFileStore(path).Load());Assert.AreEqual("broken",File.ReadAllText(path));
    }
    [Test] public void SavingAfterBackupRecoveryPreservesLastGoodBackup()
    {
        string directory = Path.Combine(Application.temporaryCachePath, "garage-tests-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(directory, "profile.json");
        try
        {
            var store = new GarageFileStore(path);
            store.Save(new GarageProfile { coins = 100 });
            store.Save(new GarageProfile { coins = 200 });
            Assert.AreEqual(200, store.Load().coins);
            File.WriteAllText(path, "broken");

            var reopened = new GarageFileStore(path);
            var recovered = reopened.Load();
            Assert.AreEqual(100, recovered.coins);
            recovered.coins = 300;
            reopened.Save(recovered);

            Assert.AreEqual(300, new GarageFileStore(path).Load().coins);
            File.WriteAllText(path, "broken again");
            Assert.AreEqual(100, new GarageFileStore(path).Load().coins);
        }
        finally
        {
            File.Delete(path);
            File.Delete(path + ".bak");
            File.Delete(path + ".tmp");
            Directory.Delete(directory);
        }
    }
    [Test] public void AllOriginalPrefabsRetainNativeGeometryAndMissingArtIsExplicit()
    {
        var a=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");Assert.NotNull(a);Assert.AreEqual(18,a.cars.Length);
        foreach(var entry in a.cars){if(GarageCatalog.Load().Car(entry.id).Premium){Assert.NotNull(entry.body);Assert.IsTrue(entry.previewIncludesWheels);Assert.IsNull(entry.racePrefab);continue;}
            var p=entry.racePrefab.GetComponent<RRVehicleController>();var c=entry.configuration;Assert.AreEqual(c.bodyGfx,p.car.bodyGfx);Assert.AreEqual(Vector3.one,p.body.transform.localScale);Assert.AreEqual(c.vertices.Length,p.chassis.points.Length);Assert.AreEqual(c.bodyDensity/RRVehicleController.AreaScale,p.chassis.density,.0001f);
            Assert.AreEqual(c.backRadius/100,p.rear.collider.radius,.0001f);Assert.AreEqual(c.frontRadius/100,p.front.collider.radius,.0001f);
            Assert.AreEqual(c.backWheelDensity/RRVehicleController.AreaScale,p.rear.collider.density,.0001f);Assert.AreEqual(c.suspensionFrequency,p.rear.axle.GetComponent<SpringJoint2D>().frequency);
            Assert.NotNull(p.GetComponent<RRVehicleEffects>().engine.clip);Assert.NotNull(p.GetComponent<RRVehicleEffects>().carTurbo);
        }
    }
    [Test] public void CosmeticRenderingCannotChangePhysics()
    {
        var source=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");var assets=UnityEngine.Object.Instantiate(source);
        assets.skins=new[]{new GarageSkinArt{key="morris:shadow",sprite=assets.Car("morris").body}};
        var root=UnityEngine.Object.Instantiate(assets.Car("morris").racePrefab);var p=root.GetComponent<RRVehicleController>();
        var points=p.chassis.points;float radius=p.rear.collider.radius,density=p.chassis.density;var configuration=JsonUtility.ToJson(p.car);
        GarageRaceSession.ApplySkin(p,assets,"morris","shadow");CollectionAssert.AreEqual(points,p.chassis.points);Assert.AreEqual(radius,p.rear.collider.radius);Assert.AreEqual(density,p.chassis.density);Assert.AreEqual(configuration,JsonUtility.ToJson(p.car));Assert.AreEqual(Vector3.one,p.body.transform.localScale);
        UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(assets);
    }
    [UnityTest] public IEnumerator TitleCarPerformsFlipsAboveMenuButtons()
    {
        GarageRaceSession.Active=false;
        yield return SceneManager.LoadSceneAsync("MainMenu");
        yield return null;
        var menu=GarageFrontend.Instance;
        menu.Navigate("main");
        yield return null;
        var cars=UnityEngine.Object.FindObjectsByType<GarageMenuMotion>(FindObjectsSortMode.None)
            .Where(m=>m.motion==GarageMenuMotion.Motion.Traffic).ToArray();
        Assert.AreEqual(12,cars.Length);
        var play=UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b=>b.name=="PLAY");
        var buttonCorners=new Vector3[4];
        ((RectTransform)play.transform).GetWorldCorners(buttonCorners);
        float buttonTop=buttonCorners.Max(p=>p.y),start=Time.realtimeSinceStartup;
        bool inverted=false,lifted=false,captured=false;
        var seen=new System.Collections.Generic.HashSet<GarageMenuMotion>();
        var lastX=new System.Collections.Generic.Dictionary<GarageMenuMotion,float>();
        var corners=new Vector3[4];
        while(Time.realtimeSinceStartup-start<24.2f)
        {
            foreach(var motion in cars)
            {
                var rect=(RectTransform)motion.transform;
                if(motion.GetComponent<CanvasGroup>().alpha<.5f){lastX.Remove(motion);continue;}
                seen.Add(motion);
                rect.GetWorldCorners(corners);
                Assert.Greater(corners.Min(p=>p.y),buttonTop,"Stunt cars must stay above buttons");
                if(lastX.TryGetValue(motion,out float previous)) Assert.GreaterOrEqual(rect.anchoredPosition.x,previous-.01f,"Cars travel left to right");
                lastX[motion]=rect.anchoredPosition.x;
                inverted |= Vector3.Dot(rect.up,Vector3.up)<-.8f;
                lifted |= rect.anchoredPosition.y>55;
            }
            if(!captured&&Time.realtimeSinceStartup-start>3)
            {
                Directory.CreateDirectory("Diagnostics/CampaignMenus");
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot("Diagnostics/CampaignMenus/Title-car-flip.png");
                captured=true;
            }
            yield return null;
        }
        Assert.AreEqual(12,seen.Count,"All original cars should join the loop");
        Assert.IsTrue(inverted);Assert.IsTrue(lifted);
        UnityEngine.Object.Destroy(menu.gameObject);
        yield return null;
    }
    [UnityTest] public IEnumerator MenuNavigationAndScreensRender()
    {
        GarageRaceSession.Active=false;yield return SceneManager.LoadSceneAsync("MainMenu");yield return null;yield return null;
        var menu=GarageFrontend.Instance;Assert.NotNull(menu);var garageButton=UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b=>b.name=="GARAGE");
        ExecuteEvents.Execute(garageButton.gameObject,new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left},ExecuteEvents.pointerClickHandler);yield return null;Assert.AreEqual("garage",menu.ScreenName);
        string equippedBefore=menu.Service.Profile.selectedCar;var cards=UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Where(b=>b.name.StartsWith("Car card ")).ToArray();Assert.AreEqual(12,cards.Length,"Original 3 by 4 garage grid");
        var littlefoot=cards.First(b=>b.name=="Car card littlefoot");ExecuteEvents.Execute(littlefoot.gameObject,new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left},ExecuteEvents.pointerClickHandler);yield return null;
        Assert.IsTrue(UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(t=>t.text=="LITTLEFOOT"));Assert.AreEqual(equippedBefore,menu.Service.Profile.selectedCar,"Browsing a card must not buy or equip it");
        menu.Navigate("main");menu.Navigate("garage");yield return null;
        string captureDirectory="Diagnostics/GarageStore/FlashStyleScreenshots/"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        Directory.CreateDirectory(captureDirectory);
        File.WriteAllText(captureDirectory+"/run.txt",captureDirectory);
        TestContext.Progress.WriteLine("Garage screenshots: "+captureDirectory);
        foreach(string screen in new[]{"garage","store","settings","levels","main"})
        {
            menu.Navigate(screen);yield return null;Assert.AreEqual(screen,menu.ScreenName);Canvas.ForceUpdateCanvases();
            yield return new WaitForSecondsRealtime(.4f);
            yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(captureDirectory+"/"+screen+".png");yield return null;
        }
        menu.Navigate("garage");yield return null;
        foreach(string tab in new[]{"SKINS","UPGRADES","PREMIUM"})
        {
            var button=UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b=>b.name==tab);button.onClick.Invoke();yield return null;
            yield return new WaitForSecondsRealtime(.4f);
            yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(captureDirectory+"/"+tab.ToLower()+".png");yield return null;
        }
        UnityEngine.Object.Destroy(menu.gameObject);yield return null;
    }
    [UnityTest] public IEnumerator SelectedOriginalCarLoadsOnNativeRoadWithoutChangingRaceScene()
    {
        var assets=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");var service=Service();service.ClaimReward("seed",100000,1,out _);Assert.IsTrue(service.BuyCar("the_bug",out _));Assert.IsTrue(service.Equip("the_bug","default",out _));
        GarageRaceSession.Active=false;yield return SceneManager.LoadSceneAsync("Assets/RR/Scenes/Level01.unity");
        GarageRaceSession.Install(SceneManager.GetActiveScene(),service,assets);yield return null;
        var player=UnityEngine.Object.FindFirstObjectByType<RRVehicleController>();Assert.AreEqual("car1",player.car.bodyGfx);Assert.AreSame(player.body.transform,UnityEngine.Object.FindFirstObjectByType<RRCameraAndHUD>().followTarget);
        var initial=player.body.position;yield return new WaitForSeconds(5);Assert.Greater(player.body.position.y,initial.y-2);Assert.IsTrue(player.Grounded);
        RRMobileControls.Accelerate=true;yield return new WaitForSeconds(7);RRMobileControls.Accelerate=false;Assert.Greater(player.body.position.x,initial.x+2);
        foreach(var bridge in UnityEngine.Object.FindObjectsByType<GarageRaceBridge>(FindObjectsSortMode.None))UnityEngine.Object.Destroy(bridge.gameObject);
        GarageRaceSession.Active=false;
    }
    [UnityTest] public IEnumerator SelectedCarCoinContactRestartAndChassisImpactUseNativeEffects()
    {
        var assets=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");var service=Service();service.ClaimReward("seed",100000,1,out _);service.BuyCar("the_bug",out _);service.Equip("the_bug","default",out _);
        for(int attempt=0;attempt<2;attempt++)
        {
            GarageRaceSession.Active=false;yield return SceneManager.LoadSceneAsync("Assets/RR/Scenes/Level01.unity");GarageRaceSession.Install(SceneManager.GetActiveScene(),service,assets);yield return null;
            var p=UnityEngine.Object.FindFirstObjectByType<RRVehicleController>();var hud=UnityEngine.Object.FindFirstObjectByType<RRCameraAndHUD>();var coin=UnityEngine.Object.FindFirstObjectByType<RRCoin>();
            var view=coin.GetComponent<SpriteRenderer>();Assert.AreEqual(.24f,view.bounds.size.x,.001f);coin.transform.position=p.body.position+Vector2.up*2;yield return null;var frame=view.sprite;
            yield return new WaitForSeconds(.12f);Assert.AreNotSame(frame,view.sprite);coin.transform.position=p.body.position;Physics2D.SyncTransforms();yield return new WaitForFixedUpdate();yield return null;
            Assert.AreEqual(1,hud.coins);Assert.AreEqual(8,coin.transform.childCount);Assert.AreEqual("collectCoin",hud.pickupSound.clip.name);yield return new WaitForFixedUpdate();Assert.AreEqual(1,hud.coins);
            if(attempt==0)continue;
            var impact=p.body.GetComponent<RRAsphaltImpact>();p.body.freezeRotation=true;
            foreach(var body in p.GetComponentsInChildren<Rigidbody2D>())if(body!=p.body)body.simulated=false;
            p.body.position+=Vector2.up*2;p.body.rotation=180;p.body.linearVelocity=Vector2.zero;Physics2D.SyncTransforms();float end=Time.time+3;
            while(impact.DustBursts==0&&Time.time<end)yield return new WaitForFixedUpdate();Assert.Greater(impact.DustBursts,0);Assert.NotNull(impact.output);Assert.AreEqual("carImpact1",impact.clip.name);
        }
    }
}
