using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RR.Frontend;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class ModernVehicleRaceVisualTests
{
    class Store:IProfileStore{string text;public GarageProfile Load()=>text==null?new GarageProfile():JsonUtility.FromJson<GarageProfile>(text);public void Save(GarageProfile p){text=JsonUtility.ToJson(p);}}
    static string PhysicsState(RRVehicleController p)=>JsonUtility.ToJson(p.car)+"|"+p.body.mass+"|"+p.rear.collider.radius+"|"+p.front.collider.radius+"|"+p.chassis.density+"|"+p.rear.collider.density+"|"+p.front.collider.density+"|"+string.Join(";",p.chassis.points.Select(x=>x.ToString("R")))+"|"+p.rear.axle.GetComponent<SpringJoint2D>().frequency+"|"+p.front.axle.GetComponent<SpringJoint2D>().frequency+"|"+p.rear.axle.GetComponent<SliderJoint2D>().limits.min+"|"+p.rear.axle.GetComponent<SliderJoint2D>().limits.max;
    [Test] public void AllTwelveCarsAndSeventyTwoSkinsAlignToUnchangedNativeWheels()
    {
        var assets=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");var catalog=ModernVehicleVisualCatalog.Load();Assert.NotNull(catalog);Assert.AreEqual(12,catalog.cars.Length);Assert.AreEqual(72,catalog.cars.Sum(c=>c.bodies.Length));
        foreach(var c in catalog.cars)
        {
            foreach (var wheel in new[] { c.rearWheel, c.frontWheel })
            {
                Assert.AreEqual(256, Mathf.Max(wheel.texture.width, wheel.texture.height), wheel.name);
                foreach (var point in wheel.uv)
                {
                    Assert.That(point.x, Is.InRange(-.0001f, 1.0001f), wheel.name);
                    Assert.That(point.y, Is.InRange(-.0001f, 1.0001f), wheel.name);
                }
            }
            var root=UnityEngine.Object.Instantiate(assets.Car(c.id).racePrefab);var p=root.GetComponent<RRVehicleController>();string physics=PhysicsState(p);var rearPosition=p.rear.Body.position;var frontPosition=p.front.Body.position;
            foreach(var skin in c.bodies)
            {
                Assert.IsTrue(ModernVehicleAppearance.Apply(p,assets,c.id,skin.key));var view=p.GetComponent<ModernVehicleAppearance>();Assert.AreEqual(skin.key,view.Skin);
                Assert.AreEqual(physics,PhysicsState(p));Assert.AreEqual(rearPosition,p.rear.Body.position);Assert.AreEqual(frontPosition,p.front.Body.position);Assert.AreEqual(Vector3.one,p.body.transform.localScale);
                Assert.Less(Vector2.Distance(c.Map(new Vector2(c.rear.x,c.rear.y),p.rear.anchor,p.front.anchor,p.rear.collider.radius,p.front.collider.radius),p.rear.anchor),.00001f);
                Assert.Less(Vector2.Distance(c.Map(new Vector2(c.front.x,c.front.y),p.rear.anchor,p.front.anchor,p.rear.collider.radius,p.front.collider.radius),p.front.anchor),.00001f);
                Assert.AreEqual(Vector3.zero,view.RearRenderer.transform.localPosition);Assert.AreEqual(Vector3.zero,view.FrontRenderer.transform.localPosition);
                Assert.AreEqual(p.rear.collider.radius*2,view.RearRenderer.sprite.bounds.size.x*view.RearRenderer.transform.localScale.x,.0001f);
                Assert.AreEqual(p.front.collider.radius*2,view.FrontRenderer.sprite.bounds.size.x*view.FrontRenderer.transform.localScale.x,.0001f);
                Assert.IsTrue(view.BodyRenderer.sharedMaterial.shader.isSupported);
                var mesh = view.BodyRenderer.GetComponent<MeshFilter>().sharedMesh;
                Assert.IsNotNull(mesh);
                Assert.AreEqual(256, Mathf.Max(skin.sprite.texture.width, skin.sprite.texture.height), $"{c.id}/{skin.key}");
                var uv = mesh.uv;
                Assert.AreEqual(new Vector2(0f, 1f), uv[0]);
                Assert.AreEqual(new Vector2(1f, 0f), uv[^1]);
            }
            UnityEngine.Object.DestroyImmediate(root);
        }
        var littlefootFront = catalog.Car("littlefoot").frontWheel.uv;
        Assert.AreEqual(26f / 479f, littlefootFront.Min(point => point.x), .0001f);
        Assert.AreEqual(468f / 479f, littlefootFront.Max(point => point.x), .0001f);
        Assert.AreEqual(2f / 447f, littlefootFront.Min(point => point.y), .0001f);
        Assert.AreEqual(436f / 447f, littlefootFront.Max(point => point.y), .0001f);
    }
    [Test] public void DeathInkUsesTheSameUnscaledSkinAndWheelFitAsEveryOtherOriginalCar()
    {
        var assets=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");
        var visual=ModernVehicleVisualCatalog.Load().Car("death_ink");
        var root=UnityEngine.Object.Instantiate(assets.Car("death_ink").racePrefab);
        var vehicle=root.GetComponent<RRVehicleController>();
        foreach(var skin in visual.bodies)
        {
            Assert.IsTrue(ModernVehicleAppearance.Apply(vehicle,assets,"death_ink",skin.key));
            var view=vehicle.GetComponent<ModernVehicleAppearance>();
            Assert.AreEqual(Vector3.zero,view.RearRenderer.transform.localPosition,skin.key+" rear wheel must follow its native wheel transform");
            Assert.AreEqual(Vector3.zero,view.FrontRenderer.transform.localPosition,skin.key+" front wheel must follow its native wheel transform");
            Assert.AreEqual(vehicle.rear.collider.radius*2,view.RearRenderer.sprite.bounds.size.x*view.RearRenderer.transform.localScale.x,.0001f,skin.key+" rear tyre diameter");
            Assert.AreEqual(vehicle.front.collider.radius*2,view.FrontRenderer.sprite.bounds.size.x*view.FrontRenderer.transform.localScale.x,.0001f,skin.key+" front tyre diameter");
        }
        UnityEngine.Object.DestroyImmediate(root);
    }
    [UnityTest] public IEnumerator LevelOneRoutemasterUsesMeasuredWheelAnchors()
    {
        GarageRaceSession.Active=false;yield return SceneManager.LoadSceneAsync(GarageRaceSession.ScenePath(1));yield return null;
        var replay=UnityEngine.Object.FindObjectsByType<RRReplayGhost>(FindObjectsSortMode.None)
            .FirstOrDefault(g=>g.GetComponent<ModernVehicleAppearance>()?.Visual.id=="routemaster");
        Assert.NotNull(replay,"Level 1 must contain the Routemaster replay");
        var view=replay.GetComponent<ModernVehicleAppearance>();
        var type=typeof(ModernVehicleAppearance);
        var rear=(ArtWheelArch)type.GetField("rearArtArch",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(view);
        var front=(ArtWheelArch)type.GetField("frontArtArch",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(view);
        Assert.AreEqual(204.82f,rear.x,.01f);Assert.AreEqual(83.81f,rear.radius,.01f);
        Assert.AreEqual(714.20f,front.x,.01f);Assert.AreEqual(82.90f,front.radius,.01f);
    }
    [UnityTest] public IEnumerator RacingNeverUsesAnUnownedPaidSkinFromSavedSelection()
    {
        var assets=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");var service=new GarageService(GarageCatalog.Load(),GarageSettings.Load(),new Store(),(c,s)=>assets.PreviewSkin(c,s),p=>false);
        service.Profile.equippedSkins.Add(new EquippedSkin{car="morris",skin="gold"});Assert.IsFalse(service.OwnsSkin("morris","gold"));
        GarageRaceSession.Active=false;yield return SceneManager.LoadSceneAsync(GarageRaceSession.ScenePath(1));GarageRaceSession.Install(SceneManager.GetActiveScene(),service,assets);yield return null;
        Assert.AreEqual("default",UnityEngine.Object.FindFirstObjectByType<RRVehicleController>().GetComponent<ModernVehicleAppearance>().Skin);
    }
    [UnityTest] public IEnumerator VisibleWheelsRotateWithOriginalAndCustomRivals()
    {
        string report="level,vehicle,distance,visible_rotation_degrees\n";
        foreach(int level in new[]{1,19})
        {
            GarageRaceSession.Active=false;yield return SceneManager.LoadSceneAsync(GarageRaceSession.ScenePath(level));yield return new WaitForSeconds(.4f);
            var ghosts=UnityEngine.Object.FindObjectsByType<RRReplayGhost>(FindObjectsSortMode.None);Assert.IsNotEmpty(ghosts);
            var views=ghosts.Select(g=>g.GetComponent<ModernVehicleAppearance>()).ToArray();
            foreach(var v in views){Assert.AreSame(v.RearRenderer.transform,v.RearRenderer.transform.parent.GetChild(0));Assert.AreSame(v.FrontRenderer.transform,v.FrontRenderer.transform.parent.GetChild(0));}
            var last=views.Select(v=>v.RearRenderer.transform.eulerAngles.z).ToArray();var angles=new float[views.Length];var start=ghosts.Select(g=>g.transform.position.x).ToArray();
            var player=UnityEngine.Object.FindFirstObjectByType<RRVehicleController>();var playerView=player.GetComponent<ModernVehicleAppearance>();float playerX=player.body.position.x,playerAngle=playerView.RearRenderer.transform.eulerAngles.z,playerTurns=0;
            float until=Time.time+8;
            while(Time.time<until)
            {
                RRMobileControls.Accelerate=true;yield return null;
                float playerNow=playerView.RearRenderer.transform.eulerAngles.z;playerTurns+=Mathf.Abs(Mathf.DeltaAngle(playerAngle,playerNow));playerAngle=playerNow;
                for(int i=0;i<views.Length;i++){float current=views[i].RearRenderer.transform.eulerAngles.z;angles[i]+=Mathf.Abs(Mathf.DeltaAngle(last[i],current));last[i]=current;}
            }
            RRMobileControls.Accelerate=false;Assert.Greater(player.body.position.x-playerX,.1f);Assert.Greater(playerTurns,5,"Driven player wheels must rotate visibly");
            report+=level+",player,"+(player.body.position.x-playerX)+","+playerTurns+"\n";
            for(int i=0;i<views.Length;i++){Assert.Greater(ghosts[i].transform.position.x-start[i],.1f);Assert.Greater(angles[i],5,"Moving rival must rotate visible wheels, level "+level+" "+ghosts[i].name);report+=level+",rival "+i+","+(ghosts[i].transform.position.x-start[i])+","+angles[i]+"\n";}
        }
        File.WriteAllText("Diagnostics/GarageStore/RaceVisuals/rotation-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".csv",report);
        yield break;
    }
    [UnityTest] public IEnumerator EveryOriginalCarRendersOnTheActualStartingGrid()
    {
        var assets=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");var catalog=GarageCatalog.Load();var service=new GarageService(catalog,GarageSettings.Load(),new Store(),(c,s)=>assets.PreviewSkin(c,s),p=>false);
        service.ClaimReward("visual-grid-seed",500000,24,out _);foreach(var c in catalog.original_cars)if(c.id!="morris")Assert.IsTrue(service.BuyCar(c.id,out _));
        string folder="Diagnostics/GarageStore/RaceVisuals/GridCars/"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(folder);
        foreach(var c in catalog.original_cars)
        {
            GarageRaceSession.Active=false;Assert.IsTrue(service.Equip(c.id,c.id=="morris"?"default":"default",out _));
            yield return SceneManager.LoadSceneAsync(GarageRaceSession.ScenePath(1));GarageRaceSession.Install(SceneManager.GetActiveScene(),service,assets);yield return null;yield return new WaitForSeconds(.5f);
            var player=UnityEngine.Object.FindFirstObjectByType<RRVehicleController>();Assert.AreEqual(c.original_body_gfx,player.car.bodyGfx);var view=player.GetComponent<ModernVehicleAppearance>();Assert.NotNull(view,c.id);Assert.AreEqual(c.id,view.Visual.id);Assert.IsTrue(view.BodyRenderer.enabled);
            yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(folder+"/"+c.id+".png");yield return null;
        }
        GarageRaceSession.Active=false;
    }
    [UnityTest] public IEnumerator EveryExistingLevelLoadsModernPlayerAndRivalArtWithoutRegeneration()
    {
        string folder="Diagnostics/GarageStore/RaceVisuals/Levels/"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(folder);string manifest="level,modern_players,replays,modern_replays\n";
        for(int level=1;level<=24;level++)
        {
            string path=GarageRaceSession.ScenePath(level);Assert.IsNotNull(path,"Existing scene required: "+level);GarageRaceSession.Active=false;yield return SceneManager.LoadSceneAsync(path);yield return new WaitForSeconds(.4f);
            var players=UnityEngine.Object.FindObjectsByType<RRVehicleController>(FindObjectsSortMode.None);var ghosts=UnityEngine.Object.FindObjectsByType<RRReplayGhost>(FindObjectsSortMode.None);
            Assert.IsNotEmpty(players);foreach(var p in players)Assert.NotNull(p.GetComponent<ModernVehicleAppearance>(),"Level "+level+" player missing visuals");
            foreach(var g in ghosts)
            {
                var visual=g.GetComponent<ModernVehicleAppearance>();Assert.NotNull(visual,"Level "+level+" replay missing visuals");
                float radius=g.recording?g.rearRadius/100:g.rearRadius;
                Assert.AreEqual(radius*2,visual.RearRenderer.sprite.bounds.size.x*visual.RearRenderer.transform.localScale.x,.0001f,"Original Flash radii and custom Unity radii must not be confused");
                Assert.Less(visual.BodyRenderer.bounds.size.x,10,"Rival body must stay at car scale");Assert.Less(visual.BodyRenderer.bounds.size.y,8,"Rival body must stay at car scale");
            }
            manifest+=level+","+players.Length+","+ghosts.Length+","+ghosts.Count(g=>g.GetComponent<ModernVehicleAppearance>())+"\n";
            yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(folder+"/Level"+level.ToString("00")+".png");yield return null;
        }
        File.WriteAllText(folder+"/coverage.csv",manifest);
    }
}
