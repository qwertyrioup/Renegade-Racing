using System;
using UnityEngine;

namespace RR.Frontend
{
    public static class GarageGoogleIdentity
    {
        private static Action<bool, Action<bool, string>> authenticate;
        private static bool signingIn;
        private static bool signedIn;
        private static string status;

        public static event Action Changed;
#if UNITY_EDITOR
        public static bool CanPressAccountButton => true;
        public static string Status => signedIn ? "Editor mock · Test Racer" : "Editor mock · guest";
        public static string ButtonLabel => signedIn ? "MOCK SIGN-OUT" : "MOCK GOOGLE SIGN-IN";
#else
        public static bool CanPressAccountButton => !signingIn && !signedIn;
        public static string Status => status ?? "Playing as guest";
        public static string ButtonLabel => signedIn ? "GOOGLE PLAY GAMES" : signingIn ? "CONNECTING…" : "GOOGLE SIGN-IN";
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            authenticate = null;
            signingIn = signedIn = false;
            status = null;
            Changed = null;
        }

        public static void Configure(Action<bool, Action<bool, string>> signIn)
        {
            authenticate = signIn;
            status = signIn == null ? "Guest · Google Play Games setup required" : "Playing as guest";
            if (signIn != null)
            {
                Begin(false);
                return;
            }
            Changed?.Invoke();
        }

        public static void PressAccountButton()
        {
#if UNITY_EDITOR
            signedIn = !signedIn;
            Changed?.Invoke();
#else
            Begin(true);
#endif
        }

        private static void Begin(bool interactive)
        {
            if (signingIn || signedIn) return;
            if (authenticate == null)
            {
                if (interactive)
                {
                    status = Application.platform == RuntimePlatform.Android
                        ? "Play Games setup required"
                        : "Sign-in needs an Android build";
                    Changed?.Invoke();
                }
                return;
            }

            signingIn = true;
            status = "Connecting to Google Play Games…";
            Changed?.Invoke();
            authenticate(interactive, Complete);
        }

        private static void Complete(bool success, string displayName)
        {
            signingIn = false;
            signedIn = success;
            status = !success ? "Playing as guest · sign-in available" :
                string.IsNullOrWhiteSpace(displayName) ? "Connected to Google Play Games" : $"Signed in as {displayName}";
            Changed?.Invoke();
        }
    }
}
