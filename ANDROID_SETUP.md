# Renegade Racing Android setup

The Android build uses the official Google Play Games Unity plugin 2.2.1. The home screen and Settings show the Play Games profile after sign-in and offer a retry if the player is a guest. Local saves and racing are available without signing in.

1. In Unity Hub, add Android Build Support, Android SDK & NDK Tools, and OpenJDK to Unity 6000.6.5f1. Review and accept the installer licenses.
2. The Android application ID is `com.majrirace.dev`. Use this ID in Play Console and its Play Games Services Android credential.
3. Set up Play Games Services in Play Console, link the Android app, add the SHA-1 of the certificate that signs the build being tested, and add test accounts. For builds installed from Play, use the Play App Signing certificate.
4. Copy the Android resources from Play Console. Switch Unity to Android and use **Window > Google Play Games > Setup > Android Setup** to paste those resources. Resolve dependencies with **Assets > External Dependency Manager > Android Resolver > Force Resolve** if required.
5. Build and install an Android test build. Open Settings, check the Google Play Games status, and test signing in and declining on a device. Play an offline race and confirm that the same local profile loads after restart.

This integration connects the device to Google Play Games. It does not create a separate game account, sync saves to MongoDB, or turn on live billing.

[Official Google Play Games Unity setup](https://developer.android.com/games/pgs/unity/unity-start)

## Interstitials and No Ads

- Android Development Builds use Google's sample AdMob app ID and interstitial unit. Finish two campaign races, then tap Next Race, Retry, Garage or Levels on Pit Lane Report. The game continues immediately if a test ad is unavailable.
- Store → Coin Shop → Enable Test Billing previews the permanent `premium.no_ads` product in the Editor. The reference price is US$2.99. Register it in Play Console as a one-time non-consumable and test purchase and restore using the same backend verification as permanent unlocks.
- To open production ads, set the real Android AdMob app ID in **Assets → Google Mobile Ads → Settings**, create the needed privacy messages in AdMob, and supply the real interstitial unit and enable `enableProductionInterstitialAds` in `runtime_settings.json`.
- Test consent, no-fill, closing the interstitial, and a verified No Ads entitlement on a phone before enabling production. Rewarded ads are a separate placement.
