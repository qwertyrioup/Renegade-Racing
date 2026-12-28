#if UNITY_ANDROID
using System;
using System.Collections;
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

namespace RR.Frontend
{
    internal sealed class GarageAdMobInterstitials : MonoBehaviour
    {
        private const string TestAdUnit = "ca-app-pub-3940256099942544/1033173712";
        private string adUnit;
        private InterstitialAd ready;
        private bool initialized, loading;
        private float loadedAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (Application.platform != RuntimePlatform.Android) return;
            var settings = GarageSettings.Load();
            var unit = Debug.isDebugBuild ? TestAdUnit : settings.enableProductionInterstitialAds
                ? settings.androidInterstitialAdUnit : null;
            if (string.IsNullOrWhiteSpace(unit)) return;
            var instance = new GameObject("Android race ads").AddComponent<GarageAdMobInterstitials>();
            DontDestroyOnLoad(instance.gameObject);
            instance.adUnit = unit;
            GarageRaceInterstitials.ShowIfReady = instance.TryShow;
            GarageRaceInterstitials.PrivacyOptionsRequired = () =>
                ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;
            GarageRaceInterstitials.ShowPrivacyOptions = instance.ShowPrivacy;
        }

        private void Start()
        {
            // Consent callbacks arrive before MobileAds.Initialize creates the dispatcher.
            MobileAdsEventExecutor.Initialize();
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            ConsentInformation.Update(new ConsentRequestParameters(), error =>
            {
                if (error == null)
                    ConsentForm.LoadAndShowConsentFormIfRequired(formError =>
                    {
                        if (formError != null && Debug.isDebugBuild)
                            Debug.LogWarning($"AdMob consent form: {formError.ErrorCode}");
                        InitializeIfAllowed();
                    });
                else
                {
                    if (Debug.isDebugBuild) Debug.LogWarning($"AdMob consent update: {error.ErrorCode}");
                    InitializeIfAllowed();
                }
            });
        }

        private void ShowPrivacy()
        {
            ConsentForm.ShowPrivacyOptionsForm(_ =>
            {
                ready?.Destroy();
                ready = null;
                InitializeIfAllowed();
            });
        }

        private void InitializeIfAllowed()
        {
            if (!ConsentInformation.CanRequestAds())
            {
                if (Debug.isDebugBuild) Debug.Log("AdMob consent does not allow ad requests yet.");
                return;
            }
            if (initialized)
            {
                LoadAd();
                return;
            }
            initialized = true;
            MobileAds.Initialize(_ => LoadAd());
        }

        private void LoadAd()
        {
            if (!initialized || loading || ready != null || !ConsentInformation.CanRequestAds()) return;
            loading = true;
            InterstitialAd.Load(adUnit, new AdRequest(), (ad, error) =>
            {
                loading = false;
                if (error != null || ad == null)
                {
                    if (Debug.isDebugBuild) Debug.LogWarning($"AdMob interstitial failed to load: {error?.GetMessage()}");
                    ad?.Destroy();
                    StartCoroutine(RetryLoad());
                    return;
                }
                ready = ad;
                loadedAt = Time.realtimeSinceStartup;
                if (Debug.isDebugBuild) Debug.Log("AdMob test interstitial loaded.");
            });
        }

        private IEnumerator RetryLoad()
        {
            yield return new WaitForSecondsRealtime(30);
            LoadAd();
        }

        private bool TryShow(Action continueRace)
        {
            if (!ConsentInformation.CanRequestAds()) return false;
            if (ready == null || !ready.CanShowAd() || Time.realtimeSinceStartup - loadedAt >= 3300f)
            {
                if (Debug.isDebugBuild) Debug.Log("AdMob interstitial skipped because no ad was ready.");
                ready?.Destroy();
                ready = null;
                LoadAd();
                return false;
            }

            var showing = ready;
            ready = null;
            bool finished = false;
            void Finished()
            {
                if (finished) return;
                finished = true;
                showing.Destroy();
                continueRace();
                LoadAd();
            }
            showing.OnAdFullScreenContentClosed += Finished;
            showing.OnAdFullScreenContentOpened += () =>
            {
                if (Debug.isDebugBuild) Debug.Log("AdMob test interstitial opened.");
            };
            showing.OnAdFullScreenContentFailed += error =>
            {
                if (Debug.isDebugBuild) Debug.LogWarning($"AdMob interstitial failed to show: {error.GetMessage()}");
                Finished();
            };
            try { showing.Show(); }
            catch (Exception) { Finished(); }
            return true;
        }

        private void OnDestroy() => ready?.Destroy();
    }
}
#endif
