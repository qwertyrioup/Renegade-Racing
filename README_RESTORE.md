# Emergency restore — Levels 01–04 before the Level 5 patch

This ZIP was created from the **RenegadeRacing-Codex(1).zip** you uploaded before the Level 5 Stunt Caves first-pass patch. It restores the previous four C# scripts and four saved scene files. **It does not restore or overwrite the entire project.**

**What we verified:** the Level 5 ZIP replaced 4 shared `.cs` files. Comparing the text of these files to your uploaded baseline showed no direct edits to car-scale constants, car sprite files, or player camera zoom values. So this rollback is a safe *diagnostic recovery step*, NOT proof of the cause of the size bug. The generated Level 5 scene still needs investigation.

## Windows instructions

1. **STOP Play Mode and close Unity.**
2. Back up your entire project if practical.
3. Extract the ZIP into your Unity project root (next to `Assets`, `Packages`, `ProjectSettings`). You should see `Restore-Levels01-04.ps1` and `PreLevel05` at the root. Do **not** copy `PreLevel05/Assets` into `Assets` manually.
4. Open PowerShell in the Unity project root and run:

    ```powershell
    powershell -ExecutionPolicy Bypass -File .\Restore-Levels01-04.ps1
    ```

5. The script **backs up the eight current files** into `RR_Backup_Before_Level05_Rollback_YYYYMMDD_HHMMSS` before replacing any of them.
6. Reopen Unity; double-click **Level01.unity** and check car sizes. Repeat Level02, Level03 and Level04.

Optional: to restore only the four shared scripts and leave saved scenes unchanged, run:

```powershell
powershell -ExecutionPolicy Bypass -File .\Restore-Levels01-04.ps1 -ScriptsOnly
```

## Important

- We **do not touch Level05.unity** or original Flash files, nor remove the Level 5 image/shader assets. Level 5 may lose some first-pass cave effects until it is fixed separately.
- The reference snapshots were from your last uploaded ZIP, not from a fresh live scan of your PC. If you've made newer progress in Levels 1–4 since uploading, it's preserved by the script's timestamped backup, but the restored scenes will reflect the uploaded snapshot.
- If car sizes are still wrong in the restored original levels, the issue is elsewhere (camera/state/import settings/saved scene or other local edits). Send a Game screenshot of Level01 and the Unity Console errors, if any.
- No Unity compile or Play Mode verification was possible in this environment.
