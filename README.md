# Renegade Racing Unity project

Clone this repository with Git LFS installed, then run `git lfs pull` inside the checkout. Open the checkout in Unity Hub with Unity `6000.6.5f1`. The main menu scene is `Assets/RR/Frontend/Scenes/MainMenu.unity`.

Restore `titleMusic.mp3`, `levelMusic.mp3`, `levelMusic2.mp3`, and `levelCompleteMusic.mp3` from your local project copy into `Assets/RR/Audio` before importing the project if you want the legacy soundtrack. The tracked `.meta` files preserve the existing Unity asset references. The original Flash reference material lives in the separate local archive. Source comparison tests that use its extracted data need their fixtures under `OriginalFlash/Extracted/binaryData`.

See [Android setup](ANDROID_SETUP.md) for the development build settings and [Android QA](Diagnostics/AndroidQA-2026-12-07/Report.txt) for the emulator results and current Play Mode findings.
