REMOVE FOUR PREMIUM CARS — TARGETED MIGRATION

Cars: Neon Phantom, Blaze Runner, Shadow Drift, Gold Reaper.
The six other premium cars remain. The 12 original cars remain.

Requires: Windows Python 3 (no third-party libraries).
1. CLOSE Unity completely.
2. Back up the project (recommended).
3. Copy these files into the project ROOT:
   C:\Users\Majri\Documents\RenegadeRacing-Cleaned\
4. Double-click RUN_REMOVE_PREMIUM_CARS.bat.
5. Read the preview, type DELETE when prompted.
6. Reopen Unity, check Console, check Garage and Store,
   test original cars and all six remaining premium entries.

The script:
 - Backups all changed/deleted files into _PremiumRemovalBackup\TIMESTAMP outside Assets
 - Removes 4 car entries from all known premium JSON/CSV sources and bundle contents
 - Disables the outdated 10-car bundle (does not reprice an existing IAP SKU)
 - Removes 4 cars from GarageAssets and PremiumSevenReview serialized objects
 - Updates catalog size checks, editor installer allowlist, selected-car fallback and known tests
 - Deletes only assets belonging to those 4 car IDs, including duplicated game, garage,
   review, fallback, sprite bindings, previews and .meta files
 - Scans all retained project text for references to deleted Unity GUIDs
 - Refuses to apply if such references exist (prevents broken scenes/prefabs)

Limitations:
 - Does NOT automatically unpublish or refund Google Play Console products.
 - Existing verified purchase transaction records in saved profiles are not deleted.
 - Shared composite source sheets (if any) are retained to protect other vehicles.
 - Unity Play Mode testing is not possible here.
 - Script is based on RenegadeRacing-Cleaned(4).zip. If your local file structure
   differs, the script refuses to apply instead of guessing.

Use terminal dry run:
  py -3 REMOVE_FOUR_PREMIUM_CARS.py --project .

For troubleshooting copy the ERROR output; no files are modified until
all preflight checks pass and backup is created.
