using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RR.Frontend;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class GaragePolishTests
{
    private class MemoryProfile:IProfileStore
    {
        private string saved;
        public GarageProfile Load()=>saved==null?new GarageProfile():JsonUtility.FromJson<GarageProfile>(saved);
        public void Save(GarageProfile profile){saved=JsonUtility.ToJson(profile);}
    }
    [UnityTest] public IEnumerator OwnershipBadgesAndPlayEligibilityUseAnIsolatedProfile()
    {
        yield return SceneManager.LoadSceneAsync("MainMenu");yield return null;var menu=GarageFrontend.Instance;var live=menu.Service;string selected=live.Profile.selectedCar;
        var preview=new GarageService(GarageCatalog.Load(),GarageSettings.Load(),new MemoryProfile(),(c,s)=>Resources.Load<GarageAssets>("RRFrontend/GarageAssets").Skin(c,s),p=>false);
        preview.ClaimReward("qa-seed",30000,1,out _);preview.BuyCar("littlefoot",out _);
        var property=typeof(GarageFrontend).GetProperty("Service");property.SetValue(menu,preview);
        try
        {
            menu.BrowseCar("littlefoot");yield return null;Assert.AreEqual("OWNED",menu.CarStatus(preview.Catalog.Car("littlefoot")));
            var buttons=UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None);Assert.IsTrue(buttons.First(b=>b.name=="PLAY").interactable);buttons.First(b=>b.name=="EQUIP").onClick.Invoke();yield return null;
            Assert.AreEqual("EQUIPPED",menu.CarStatus(preview.Catalog.Car("littlefoot")));Assert.NotNull(GameObject.Find("Equipped check icon"));
            menu.BrowseCar("the_bug");yield return null;Assert.AreEqual("AVAILABLE",menu.CarStatus(preview.Catalog.Car("the_bug")));Assert.IsFalse(UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b=>b.name=="PLAY").interactable);
            menu.BrowseCar("desert_fang");yield return null;Assert.AreEqual("LOCKED",menu.CarStatus(preview.Catalog.Car("desert_fang")));Assert.AreEqual("littlefoot",preview.Profile.selectedCar);Assert.AreEqual(selected,live.Profile.selectedCar);
        }
        finally{property.SetValue(menu,live);UnityEngine.Object.Destroy(menu.gameObject);}
        yield return null;
    }
    [Test] public void AllPremiumArtworkAndSkinIdsResolveWithoutRaceRigs()
    {
        var a=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");var c=GarageCatalog.Load();Assert.NotNull(a.coinIcon);Assert.NotNull(a.titleFont);Assert.NotNull(a.bodyFont);
        Assert.AreEqual(60,a.skins.Length);
        foreach(var car in c.premium_cars)
        {
            var entry=a.Car(car.id);Assert.NotNull(entry.body);Assert.IsTrue(entry.previewIncludesWheels);Assert.IsNull(entry.racePrefab);Assert.IsTrue(entry.configuration==null||string.IsNullOrEmpty(entry.configuration.bodyGfx));
            foreach(var skin in car.skins){Assert.NotNull(a.Skin(car.id,skin.id),car.id+":"+skin.id);Assert.AreEqual(entry.body.rect.size,a.Skin(car.id,skin.id).rect.size,"Skin preview framing must not jump");}
        }
        Assert.AreEqual(6,c.premium_cars.Select(v=>v.iap_product_id).Distinct().Count());Assert.AreEqual(12,c.premium_cars.SelectMany(v=>v.skins).Count(s=>s.currency=="USD"));
        Assert.IsFalse(GarageSettings.Load().enableProductionBilling);
    }
    [UnityTest] public IEnumerator ResponsiveTypographyCurrencyStatesAndScreenshots()
    {
        GarageRaceSession.Active=false;yield return SceneManager.LoadSceneAsync("MainMenu");yield return null;
        var menu=GarageFrontend.Instance;Assert.NotNull(menu);string equipped=menu.Service.Profile.selectedCar;
        string folder="Diagnostics/GarageStore/RaceVisuals/Screenshots/"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(folder);File.WriteAllText(folder+"/run.txt",folder);TestContext.Progress.WriteLine("Polish screenshots: "+folder);
#if UNITY_EDITOR
        var view=new ViewSizes();
        try
        {
            foreach(var size in new[]{new Vector2Int(1280,720),new Vector2Int(1920,1080),new Vector2Int(2340,1080),new Vector2Int(960,540)})
            {
                view.Set(size.x,size.y);for(int f=0;f<8;f++)yield return null;
                Assert.AreEqual(size.x,Screen.width);Assert.AreEqual(size.y,Screen.height);
                foreach(string section in new[]{"cars","skins","upgrades","premium","store","premium-store"})
                {
                    if(section.Contains("store"))
                    {
                        menu.Navigate("store");string categoryButton=section=="premium-store"?"PREMIUM":"ORIGINAL";UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b=>b.name==categoryButton).onClick.Invoke();
                    }
                    else menu.BrowseCar(section=="premium"||section=="skins"?"desert_fang":"morris",section=="premium"?"cars":section);
                    for(int f=0;f<3;f++)yield return null;Canvas.ForceUpdateCanvases();
                    if(section.Contains("store")){Assert.NotNull(GameObject.Find("Car grid"));Assert.IsNull(GameObject.Find("Store viewport"),"Keep the established garage menu, not a store list");}
                    if(section=="skins")
                    {
                        GameObject.Find("Skin oasis_rush").GetComponent<Button>().onClick.Invoke();yield return null;Canvas.ForceUpdateCanvases();
                        var expected=Resources.Load<GarageAssets>("RRFrontend/GarageAssets").Skin("desert_fang","oasis_rush");
                        Assert.IsTrue(GameObject.Find("Readable detail content").GetComponentsInChildren<Image>().Any(i=>i.sprite==expected),"Skin preview must use the actual matching PNG");
                    }
                    yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(folder+"/"+size.x+"x"+size.y+"-"+section+".png");yield return null;
                    var balance=GameObject.Find("Coin balance");Assert.NotNull(balance);Assert.IsTrue(balance.GetComponentsInChildren<Image>().Any(i=>i.sprite==Resources.Load<GarageAssets>("RRFrontend/GarageAssets").coinIcon));
                    Assert.IsFalse(balance.GetComponentInChildren<TMP_Text>().text.Contains("$"));Assert.IsEmpty(UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None),"Legacy Text must not remain in the new menu");
                    foreach(var label in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
                    {
                        label.ForceMeshUpdate();if(label.text.Length==0)continue;
                        if(label.IsActive()&&label.isTextOverflowing)Assert.Fail(size+" "+section+" clipped text: "+label.text);
                    }
                    yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(folder+"/"+size.x+"x"+size.y+"-"+section+".png");yield return null;
                    if(section=="skins"||section=="upgrades")
                    {
                        var scroll=GameObject.Find("Garage detail frame").GetComponent<ScrollRect>();scroll.verticalNormalizedPosition=0;yield return null;yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(folder+"/"+size.x+"x"+size.y+"-"+section+"-lower.png");yield return null;
                    }
                }
            }
        }
        finally{view.Restore();}
#endif
        Assert.AreEqual(equipped,menu.Service.Profile.selectedCar,"Previewing tabs must never equip or purchase a car");
        UnityEngine.Object.Destroy(menu.gameObject);yield return null;
    }
    [Test] public void NativeOriginalPaintsCanBePurchasedEquippedAndRestoredWithoutChangingCatalogProducts()
    {
        var a=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");var catalog=GarageCatalog.Load();var store=new MemoryProfile();
        Assert.AreEqual(20,catalog.original_cars.Sum(c=>c.originalPaints.Length));Assert.AreEqual(108,catalog.Cars.Sum(c=>c.skins.Length));Assert.AreEqual(43,catalog.Products.Length);
        foreach(var c in catalog.original_cars)foreach(var p in c.originalPaints){Assert.NotNull(a.Skin(c.id,p.id));Assert.AreEqual(5,p.price);Assert.IsTrue(p.is_cosmetic_only);}
        var service=new GarageService(catalog,GarageSettings.Load(),store,(c,p)=>a.Skin(c,p),p=>false);
        Assert.IsFalse(service.BuySkin("routemaster","original_paint_02",out _),"Car ownership is required");
        service.ClaimReward("native-paint-test",20,1,out _);Assert.IsTrue(service.BuySkin("morris","original_paint_02",out _));Assert.AreEqual(15,service.Profile.coins);
        Assert.IsFalse(service.BuySkin("morris","original_paint_02",out _));Assert.IsTrue(service.Equip("morris","original_paint_02",out _));
        var restored=new GarageService(GarageCatalog.Load(),GarageSettings.Load(),store,(c,p)=>a.Skin(c,p),p=>false);
        Assert.IsTrue(restored.OwnsSkin("morris","original_paint_02"));Assert.AreEqual("original_paint_02",restored.SelectedSkin("morris"));Assert.AreEqual(15,restored.Profile.coins);
    }
    [Test] public void StyleASeventyTwoPreviewsNeverReplaceRaceBodiesAndPurchasesPersist()
    {
        var a=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");var catalog=GarageCatalog.Load();Assert.AreEqual(72,a.garagePreviews.Length);
        foreach(var c in catalog.original_cars)
        {
            var native=a.Car(c.id);Assert.NotNull(native.racePrefab);Assert.IsFalse(native.previewIncludesWheels);Assert.AreSame(native.body,a.Skin(c.id,"default"));
            foreach(var s in c.skins){Assert.NotNull(a.modernVisuals.Car(c.id).Body(s.id));Assert.NotNull(a.PreviewSkin(c.id,s.id));Assert.AreNotSame(a.Skin(c.id,s.id),a.PreviewSkin(c.id,s.id));}
            Assert.AreEqual(6,c.skins.Select(s=>a.PreviewSkin(c.id,s.id)).Distinct().Count());
        }
        var store=new MemoryProfile();var service=new GarageService(catalog,GarageSettings.Load(),store,(c,p)=>a.PreviewSkin(c,p),p=>false);
        Assert.IsFalse(service.BuySkin("morris","shadow",out _));service.ClaimReward("style-a-seed",2000,1,out _);
        Assert.IsTrue(service.BuySkin("morris","shadow",out _));Assert.AreEqual(1500,service.Profile.coins);Assert.IsFalse(service.BuySkin("morris","shadow",out _));
        Assert.IsTrue(service.Equip("morris","shadow",out _));var reload=new GarageService(GarageCatalog.Load(),GarageSettings.Load(),store,(c,p)=>a.PreviewSkin(c,p),p=>false);
        Assert.AreEqual("shadow",reload.SelectedSkin("morris"));Assert.IsTrue(reload.OwnsSkin("morris","shadow"));Assert.AreEqual(1500,reload.Profile.coins);
        Assert.IsNull(a.Skin("morris","shadow"),"Legacy body lookup stays separate from the aligned modern visual catalog");
    }
    [UnityTest] public IEnumerator StyleAEverySkinRendersItsOwnCompositeAtDesktopAndAndroidSizes()
    {
        GarageRaceSession.Active=false;yield return SceneManager.LoadSceneAsync("MainMenu");yield return null;var menu=GarageFrontend.Instance;var a=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");string selected=menu.Service.Profile.selectedCar;
        string folder="Diagnostics/GarageStore/RaceVisuals/All72Skins/"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(folder);
#if UNITY_EDITOR
        var view=new ViewSizes();
        try
        {
            foreach(var size in new[]{new Vector2Int(1280,720),new Vector2Int(2340,1080)})
            {
                view.Set(size.x,size.y);for(int i=0;i<8;i++)yield return null;
                foreach(var c in menu.Service.Catalog.original_cars)
                foreach(var skin in c.skins)
                {
                    menu.BrowseCar(c.id,"skins");yield return null;var row=GameObject.Find("Skin "+skin.id);Assert.NotNull(row);
                    row.GetComponent<Button>().onClick.Invoke();yield return null;Canvas.ForceUpdateCanvases();
                    var images=GameObject.Find("Readable detail content").GetComponentsInChildren<Image>();var composite=a.PreviewSkin(c.id,skin.id);
                    Assert.IsTrue(images.Any(i=>i.sprite==composite));var native=a.Car(c.id);Assert.IsFalse(images.Any(i=>i.sprite==native.frontWheel||i.sprite==native.rearWheel));
                    foreach(var label in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)){label.ForceMeshUpdate();Assert.IsFalse(label.isTextOverflowing,c.id+" "+skin.id+" "+label.text);}
                    yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(folder+"/"+size.x+"x"+size.y+"-"+c.id+"-"+skin.id+".png");yield return null;
                }
            }
        }
        finally{view.Restore();}
#endif
        Assert.AreEqual(selected,menu.Service.Profile.selectedCar);UnityEngine.Object.Destroy(menu.gameObject);yield return null;
    }
    [UnityTest] public IEnumerator EveryCarCardAndOriginalSkinPreviewStaysInsideItsBounds()
    {
        GarageRaceSession.Active=false;yield return SceneManager.LoadSceneAsync("MainMenu");yield return null;
        var menu=GarageFrontend.Instance;var assets=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");
        string folder="Diagnostics/GarageStore/RaceVisuals/AllCars/"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(folder);
#if UNITY_EDITOR
        var view=new ViewSizes();
        try
        {
            foreach(var size in new[]{new Vector2Int(1280,720),new Vector2Int(1920,1080)})
            {
                view.Set(size.x,size.y);for(int f=0;f<8;f++)yield return null;
                foreach(var car in menu.Service.Catalog.Cars)
                {
                    foreach(string section in new[]{"cars","skins"})
                    {
                        menu.BrowseCar(car.id,section);yield return null;Canvas.ForceUpdateCanvases();
                        if(section=="skins"&&!car.Premium&&car.originalPaints.Length>0)
                        {
                            var previewId=assets.PreviewSkin(car.id,"shadow")?"shadow":car.originalPaints[0].id;
                            GameObject.Find("Skin "+previewId).GetComponent<Button>().onClick.Invoke();yield return null;Canvas.ForceUpdateCanvases();
                            Assert.IsTrue(GameObject.Find("Readable detail content").GetComponentsInChildren<Image>().Any(i=>i.sprite==assets.PreviewSkin(car.id,previewId)),"Existing original paint must render when clicked");
                            Assert.IsFalse(UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(t=>t.text=="MISSING"),"Original tab shows the existing paints");
                        }
                        foreach(var label in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
                        {
                            label.ForceMeshUpdate();Assert.AreEqual(assets.titleFont,label.font,"BACK font must be used throughout: "+label.text);
                            Assert.IsFalse(label.isTextOverflowing,size+" "+car.id+" "+section+" overflow: "+label.text);
                        }
                        foreach(var card in UnityEngine.Object.FindObjectsByType<RectMask2D>(FindObjectsSortMode.None).Where(m=>m.name.StartsWith("Car card ")))
                        {
                            var rt=(RectTransform)card.transform;
                            Assert.IsEmpty(card.GetComponentsInChildren<Image>().Where(i=>i.name=="Highlighted preview edge"),"A rectangular outline must not cross the cut corner");
                            foreach(var inset in card.GetComponentsInChildren<RectTransform>().Where(c=>c.name.StartsWith("State ")||c.name=="Equipped check icon"))
                            {
                                var bounds=new Vector3[4];inset.GetWorldCorners(bounds);
                                foreach(var corner in bounds){var pt=rt.InverseTransformPoint(corner);var uv=new Vector2((pt.x-rt.rect.xMin)/rt.rect.width,(pt.y-rt.rect.yMin)/rt.rect.height);Assert.IsTrue(GarageCardClip.Contains(uv),"Badge/check must remain inside the cut-corner silhouette: "+inset.name);}
                            }
                            foreach(var child in card.GetComponentsInChildren<RectTransform>())
                            {
                                var corners=new Vector3[4];child.GetWorldCorners(corners);
                                foreach(var corner in corners){var point=rt.InverseTransformPoint(corner);Assert.IsTrue(point.x>=rt.rect.xMin-.5f&&point.x<=rt.rect.xMax+.5f&&point.y>=rt.rect.yMin-.5f&&point.y<=rt.rect.yMax+.5f,car.id+" card child outside: "+child.name);}
                            }
                        }
                        if(!car.Premium)
                        {
                            var art=assets.Car(car.id);Assert.NotNull(art.frontWheel);Assert.NotNull(art.rearWheel);
                            var content=GameObject.Find("Readable detail content");var images=content.GetComponentsInChildren<Image>();
                            if(assets.modernVisuals&&assets.modernVisuals.Car(car.id)!=null)
                            {
                                Assert.IsFalse(images.Any(i=>i.sprite==art.frontWheel||i.sprite==art.rearWheel),"Aligned Style A art must use its own wheel sprites: "+car.id);
                                bool composite=assets.HasCompositePreview(car.id,section=="skins"?"shadow":menu.Service.SelectedSkin(car.id));
                                Assert.AreEqual(!composite,images.Any(i=>i.sprite==assets.modernVisuals.Car(car.id).frontWheel),"Composite previews must never receive extra wheels");
                                Assert.IsTrue(images.Any(i=>i.sprite==assets.PreviewSkin(car.id,section=="skins"?"shadow":menu.Service.SelectedSkin(car.id))));
                            }
                            else Assert.IsTrue(images.Count(i=>i.sprite==art.frontWheel)>= (section=="skins"?2:1),"Correct native wheels required: "+car.id);
                        }
                        yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(folder+"/"+size.x+"x"+size.y+"-"+car.id+"-"+section+".png");yield return null;
                        if(section=="skins")
                        {
                            GameObject.Find("Garage detail frame").GetComponent<ScrollRect>().verticalNormalizedPosition=0;yield return null;yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(folder+"/"+size.x+"x"+size.y+"-"+car.id+"-skins-lower.png");yield return null;
                        }
                    }
                }
            }
        }
        finally{view.Restore();}
#endif
        UnityEngine.Object.Destroy(menu.gameObject);yield return null;
    }
#if UNITY_EDITOR
    private class ViewSizes
    {
        readonly UnityEditor.EditorWindow window;readonly PropertyInfo selected;readonly object group;readonly Type sizeType,kind;readonly int original;
        public ViewSizes()
        {
            var assembly=typeof(UnityEditor.EditorWindow).Assembly;var t=assembly.GetType("UnityEditor.GameView");window=UnityEditor.EditorWindow.GetWindow(t);
            selected=t.GetProperty("selectedSizeIndex",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);original=(int)selected.GetValue(window);
            var sizesType=assembly.GetType("UnityEditor.GameViewSizes");var sizes=sizesType.GetProperty("instance",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.FlattenHierarchy).GetValue(null);
            var groupType=assembly.GetType("UnityEditor.GameViewSizeGroupType");group=sizesType.GetMethod("GetGroup").Invoke(sizes,new[]{Enum.Parse(groupType,"Standalone")});
            sizeType=assembly.GetType("UnityEditor.GameViewSize");kind=assembly.GetType("UnityEditor.GameViewSizeType");
        }
        public void Set(int w,int h)
        {
            var size=Activator.CreateInstance(sizeType,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance,null,new[]{Enum.Parse(kind,"FixedResolution"),(object)w,h,"Garage QA "+w+"x"+h},null);
            group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{size});int index=(int)group.GetType().GetMethod("GetTotalCount").Invoke(group,null)-1;selected.SetValue(window,index);window.Repaint();
        }
        public void Restore(){selected.SetValue(window,original);window.Repaint();}
    }
#endif
}
