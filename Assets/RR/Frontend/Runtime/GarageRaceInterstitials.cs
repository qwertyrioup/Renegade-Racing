using System;
using UnityEngine;

namespace RR.Frontend
{
    public static class GarageRaceInterstitials
    {
        public static Func<Action, bool> ShowIfReady { get; set; }
        public static Func<bool> PrivacyOptionsRequired { get; set; }
        public static Action ShowPrivacyOptions { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            ShowIfReady = null;
            PrivacyOptionsRequired = null;
            ShowPrivacyOptions = null;
        }
    }
}
