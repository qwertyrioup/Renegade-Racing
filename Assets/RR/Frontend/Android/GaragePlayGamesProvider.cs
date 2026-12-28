#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using GooglePlayGames;
using GooglePlayGames.BasicApi;
using UnityEngine;

namespace RR.Frontend
{
    internal static class GaragePlayGamesProvider
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            var settings = PlayGamesSettings.LoadInstance();
            if (!settings || string.IsNullOrWhiteSpace(settings.AppId))
            {
                GarageGoogleIdentity.Configure(null);
                return;
            }

            GarageGoogleIdentity.Configure(Authenticate);
        }

        private static void Authenticate(bool interactive, Action<bool, string> completed)
        {
            try
            {
                var platform = PlayGamesPlatform.Instance;
                void OnResult(SignInStatus status)
                {
                    bool signedIn = status == SignInStatus.Success;
                    completed(signedIn, signedIn ? platform.GetUserDisplayName() : null);
                }

                if (interactive) platform.ManuallyAuthenticate(OnResult);
                else platform.Authenticate(OnResult);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Google Play Games sign-in was unavailable: " + exception.GetType().Name);
                completed(false, null);
            }
        }
    }
}
#endif
