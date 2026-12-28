using System.Collections;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using RR.Frontend;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class CarPerformanceTests
{
    [UnityTest, Timeout(600000)] public IEnumerator MeasureOriginalCarsOnIdenticalFlatRoad()
    {
        GarageRaceSession.Active=false;
        yield return SceneManager.LoadSceneAsync("MainMenu");
        if(GarageFrontend.Instance)Object.Destroy(GarageFrontend.Instance.gameObject);
        yield return null;
        var assets=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");
        var catalog=GarageCatalog.Load();
        var road=new GameObject("Temporary flat benchmark road").AddComponent<BoxCollider2D>();
        road.size=new Vector2(2000,2);road.transform.position=new Vector3(500,-1,0);
        var material=new PhysicsMaterial2D("Benchmark road"){friction=.5f,bounciness=0};
        road.sharedMaterial=material;
        float originalScale=Time.timeScale;
        Vector2 gravity=Physics2D.gravity;
        Physics2D.gravity=new Vector2(0,-20);
        Directory.CreateDirectory("Diagnostics/CarPerformance");
        string file="Diagnostics/CarPerformance/flat-road.csv";
        File.WriteAllText(file,"car,drive_force_setting,speed_limit_setting,mass,distance_at_3s,speed_at_3s,average_speed_9_to_12s,peak_speed,grounded_fraction\n");
        string N(float value)=>value.ToString("F4",CultureInfo.InvariantCulture);
        try
        {
            Time.timeScale=3;
            foreach(var car in catalog.original_cars)
            {
                RRMobileControls.Accelerate=RRMobileControls.Brake=RRMobileControls.TiltLeft=RRMobileControls.TiltRight=false;
                var root=Object.Instantiate(assets.Car(car.id).racePrefab);
                var player=root.GetComponent<RRVehicleController>();
                player.GetComponent<RRVehicleEffects>().enabled=false;
                player.startDelay=0;player.levelBottom=-100;
                float bottom=Mathf.Min(player.rear.Body.position.y-player.rear.collider.radius,
                    player.front.Body.position.y-player.front.collider.radius);
                root.transform.position+=new Vector3(-player.body.position.x,.03f-bottom,0);
                root.SetActive(true);
                Physics2D.SyncTransforms();
                yield return new WaitForSeconds(1);
                Assert.IsTrue(player.Grounded,car.id+" should settle on flat road");
                float start=Time.fixedTime,startX=player.body.position.x,distance3=-1,speed3=0,peak=0,sum=0;
                int samples=0,grounded=0,total=0;
                RRMobileControls.Accelerate=true;
                while(Time.fixedTime-start<12)
                {
                    yield return new WaitForFixedUpdate();
                    float elapsed=Time.fixedTime-start,speed=Mathf.Abs(player.body.linearVelocity.x);
                    peak=Mathf.Max(peak,speed);total++;if(player.Grounded)grounded++;
                    if(elapsed>=3&&distance3<0){distance3=player.body.position.x-startX;speed3=speed;}
                    if(elapsed>=9){sum+=speed;samples++;}
                }
                RRMobileControls.Accelerate=false;
                Assert.Greater(samples,0);Assert.Greater(distance3,0);Assert.AreEqual(0,player.TurboLevel,"Flat test must not gain turbo");
                File.AppendAllText(file,string.Join(",",car.id,N(player.car.velocity),N(player.car.maxVelocity),N(player.body.mass),
                    N(distance3),N(speed3),N(sum/samples),N(peak),N((float)grounded/total))+"\n");
                Object.Destroy(root);
                yield return null;
            }
        }
        finally
        {
            RRMobileControls.Accelerate=false;Time.timeScale=originalScale;Physics2D.gravity=gravity;
            Object.Destroy(road.gameObject);Object.Destroy(material);
        }
    }
}
