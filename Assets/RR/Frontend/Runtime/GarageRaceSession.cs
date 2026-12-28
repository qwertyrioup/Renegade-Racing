using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RR.Frontend
{
    public static class GarageRaceSession
    {
        public static bool Active;
        public static string ScenePath(int level)
        {
            for(int i=0;i<SceneManager.sceneCountInBuildSettings;i++)
            {
                string path=SceneUtility.GetScenePathByBuildIndex(i);
                var name=System.IO.Path.GetFileNameWithoutExtension(path);
                if(name=="Level"+level.ToString("00")||name.StartsWith("Level"+level.ToString("00")+"_",StringComparison.Ordinal))return path;
            }
            return null;
        }
        public static void Install(Scene scene,GarageService service,GarageAssets assets)
        {
            var old=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<RRVehicleController>(true)).FirstOrDefault();
            if(!old)return;
            var entry=assets.Car(service.Profile.selectedCar);
            if(entry?.racePrefab==null||!service.OwnsCar(entry.id))return;
            var player=old;
            if(old.car.bodyGfx!=entry.configuration.bodyGfx)
            {
                var root=UnityEngine.Object.Instantiate(entry.racePrefab);SceneManager.MoveGameObjectToScene(root,scene);
                player=root.GetComponent<RRVehicleController>();
                player.levelBottom=old.levelBottom;player.startDelay=old.startDelay;player.waterVolumes=old.waterVolumes;
                player.trackBackWheelies=old.trackBackWheelies;player.trackCampaignStunts=old.trackCampaignStunts;
                // Preserve the authored grid's left edge and rear tire contact height.
                var oldContact=old.rear.Body.position.y-old.rear.collider.radius;
                Vector2 position=new Vector2(old.body.position.x-old.car.width/200+player.car.width/200,
                    oldContact-player.rear.anchor.y+player.rear.collider.radius);
                root.transform.position+=new Vector3(position.x,position.y,0);
                var oldFx=old.GetComponent<RRVehicleEffects>();var fx=player.GetComponent<RRVehicleEffects>();
                fx.hud=oldFx.hud;fx.asphaltDust=oldFx.asphaltDust;fx.groundParticleMaxSpeed=oldFx.groundParticleMaxSpeed;fx.skid=oldFx.skid;fx.spinSound=oldFx.spinSound;
                TransferParticles(oldFx.grass,fx.grass,root.transform);fx.grass=oldFx.grass;
                TransferParticles(oldFx.splash,fx.splash,root.transform);fx.splash=oldFx.splash;
                TransferParticles(oldFx.recoveryBurst,fx.recoveryBurst,root.transform);fx.recoveryBurst=oldFx.recoveryBurst;
                var replacements=new Dictionary<UnityEngine.Object,UnityEngine.Object>{{old,player},{oldFx,fx},{old.body,player.body},{old.body.transform,player.body.transform},{old.chassis,player.chassis},{old.transform,player.transform}};
                foreach(var behaviour in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MonoBehaviour>(true)))
                {
                    if(!behaviour||behaviour.transform.IsChildOf(old.transform)||behaviour.transform.IsChildOf(player.transform))continue;
                    for(var type=behaviour.GetType();type!=null&&type!=typeof(MonoBehaviour);type=type.BaseType)
                    foreach(var field in type.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly))
                    {
                        if(field.IsInitOnly||!typeof(UnityEngine.Object).IsAssignableFrom(field.FieldType))continue;
                        var value=field.GetValue(behaviour) as UnityEngine.Object;
                        if(value&&replacements.TryGetValue(value,out var replacement)&&field.FieldType.IsInstanceOfType(replacement))field.SetValue(behaviour,replacement);
                    }
                }
                Vector2 checkpointOffset=position-old.body.position;
                foreach(var checkpoint in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<RRCheckpoint>(true)))checkpoint.position+=checkpointOffset;
                old.gameObject.SetActive(false);root.SetActive(true);UnityEngine.Object.Destroy(old.gameObject);
            }
            var selectedSkin=service.SelectedSkin(service.Profile.selectedCar);
            ApplySkin(player,assets,service.Profile.selectedCar,service.OwnsSkin(service.Profile.selectedCar,selectedSkin)?selectedSkin:"default");
            var bridge=new GameObject("Garage race persistence").AddComponent<GarageRaceBridge>();bridge.Initialize(service,player);
        }
        public static void ApplySkin(RRVehicleController player,GarageAssets assets,string car,string skin)
        {
            if(ModernVehicleAppearance.Apply(player,assets,car,skin))return;
            if(skin=="default")return;
            var sprite=assets.Skin(car,skin);if(!sprite)return;
            foreach(var renderer in player.body.GetComponentsInChildren<SpriteRenderer>(true))
                if(renderer!=player.GetComponent<RRVehicleEffects>().turboFlame)renderer.enabled=false;
            var art=new GameObject("Equipped cosmetic skin");art.transform.SetParent(player.body.transform,false);
            var view=art.AddComponent<SpriteRenderer>();view.sprite=sprite;view.sortingOrder=30;
            art.transform.localScale=new Vector3(player.car.width/100/sprite.bounds.size.x,player.car.height/100/sprite.bounds.size.y,1);
        }
        private static void TransferParticles(ParticleSystem original,ParticleSystem replacement,Transform parent)
        {
            if(replacement)UnityEngine.Object.Destroy(replacement.gameObject);
            if(original)original.transform.SetParent(parent,true);
        }
    }
    public class GarageRaceBridge:MonoBehaviour
    {
        private GarageService service;private RRVehicleController player;private RRCameraAndHUD hud;
        private string run;private bool paid;
        public void Initialize(GarageService service,RRVehicleController player)
        {
            this.service=service;this.player=player;hud=FindFirstObjectByType<RRCameraAndHUD>();run="race:"+Guid.NewGuid().ToString("N");
            if (hud && GarageFrontend.Instance) hud.externalFinishMenu = true;
            ApplyAudio();
        }
        private void ApplyAudio()
        {
            foreach(var audio in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            {
                bool music=audio.clip&&audio.clip.name.IndexOf("music",StringComparison.OrdinalIgnoreCase)>=0;
                audio.mute=music?!service.Profile.music:!service.Profile.effects;
            }
        }
        private void Update()
        {
            if (!hud || paid || !hud.finished || !player.RaceFinished) return;
            paid = true;
            var stage = GarageCampaign.Stage(hud.levelIndex);
            if (stage == null) return;
            float bonusProgress = hud.ProgressForMission(stage.BonusType);
            int place = hud.FinishPosition;
            int raceCoins = hud.RaceCoinEarnings;
            int pickups = hud.coins, coinTotal = hud.coinTotal, racers = hud.RacerCount;
            float seconds = hud.FinishTime;
            bool bonusPreviouslyCompleted = service.Profile.rewards.Contains($"campaign:{stage.Level}:bonus");
            bool Save(out int award, out string error) =>
                service.FinishCampaignRace(run, stage, place, bonusProgress, raceCoins, out award, out error, seconds, pickups, coinTotal, racers);
            bool saved = Save(out int coins, out string failure);
            if (GarageFrontend.Instance)
            {
                foreach (var controls in FindObjectsByType<RRMobileControls>(FindObjectsSortMode.None))
                    controls.enabled = false;
                GarageFrontend.Instance.ShowRaceResults(stage, place, hud.RacerCount, hud.FinishTime,
                    hud.coins, hud.coinTotal, bonusProgress, bonusPreviouslyCompleted,
                    saved, coins, failure, Save);
            }
            else if (!saved) Debug.LogWarning("Race reward save failed: " + failure);
        }
        private void OnGUI()
        {
            if(!hud || (hud.finished && hud.externalFinishMenu))return;
            if(GUI.Button(new Rect(12,UnityEngine.Screen.height-38,140,30),"MENU / GARAGE"))
            {
                if (GarageFrontend.Instance) GarageFrontend.Instance.ReturnFromRace("garage");
                else
                {
                    Time.timeScale=1;GarageRaceSession.Active=false;SceneManager.LoadScene("MainMenu");
                }
            }
        }
    }
}
