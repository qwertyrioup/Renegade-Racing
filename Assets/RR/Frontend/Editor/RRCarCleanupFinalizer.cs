#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

/// <summary>Finishes the canonical two-root car-art layout without breaking GUID references.</summary>
public static class RRCarCleanupFinalizer
{
    [MenuItem("Renegade Racing/Cleanup/Delete migrated legacy car duplicates")]
    public static void DeleteMigratedLegacyDuplicates()
    {
        // All serialized references were first redirected to byte-identical
        // FlashFallback assets under Cars/Game. Keep the environment sibling.
        const string legacyCars="Assets/CustomArt/Enhanced/Vehicles";
        if(AssetDatabase.IsValidFolder(legacyCars) && !AssetDatabase.DeleteAsset(legacyCars))
            throw new InvalidOperationException("Unity refused to delete the migrated legacy vehicle duplicate tree.");

        // These are empty staging shells left by interrupted import jobs. Do
        // not delete populated review folders: they may still hold approved
        // premium review assets.
        string[] emptyFolders={
            "Assets/RR/Cars/Game/Premium/ProvisionalReview/CroppedFull",
            "Assets/RR/Cars/Game/Premium/ProvisionalReview/Data",
            "Assets/RR/Cars/Game/Premium/ProvisionalReview/WheelLayers/Body",
            "Assets/RR/Cars/Game/Premium/ProvisionalReview/WheelLayers/Wheels",
            "Assets/RR/Cars/Game/Premium/ProvisionalReview/WheelLayers",
            "Assets/RR/Cars/Garage/Bindings/PremiumReview/crimson_viper",
            "Assets/RR/Cars/Garage/Bindings/PremiumReview/desert_fang",
            "Assets/RR/Cars/Garage/Bindings/PremiumReview/iron_scorpion"
        };
        foreach(string folder in emptyFolders)
        {
            if(!AssetDatabase.IsValidFolder(folder)) continue;
            string absolute=System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(),folder);
            if(System.IO.Directory.GetFileSystemEntries(absolute).Length!=0)
                throw new InvalidOperationException("Refusing to remove non-empty cleanup folder: "+folder);
            AssetDatabase.DeleteAsset(folder);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("[RR CLEANUP] Removed migrated legacy vehicle duplicates and empty staging shells.");
    }

    [MenuItem("Renegade Racing/Cleanup/Finalize canonical car folders")]
    public static void Run()
    {
        const string source="Assets/RR/Cars/Garage/Bindings/ThunderBeastPreviewCrops/thunder_beast";
        const string destination="Assets/RR/Cars/Garage/Bindings/PremiumReview/thunder_beast";
        if(AssetDatabase.IsValidFolder(source))
        {
            // Unity may have retained an empty destination folder from an
            // interrupted earlier move. It contains no assets or GUIDs, so
            // remove only that empty shell before the real GUID-preserving move.
            if(AssetDatabase.IsValidFolder(destination))
            {
                string absolute=System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(),destination);
                if(System.IO.Directory.GetFileSystemEntries(absolute).Length!=0)
                    throw new InvalidOperationException("Canonical Thunder Beast binding contains assets; refusing to overwrite it.");
                AssetDatabase.DeleteAsset(destination);
            }
            string error=AssetDatabase.MoveAsset(source,destination);
            if(!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
        }
        // The parent is now intentionally empty; delete just that empty folder.
        const string emptyParent="Assets/RR/Cars/Garage/Bindings/ThunderBeastPreviewCrops";
        if(AssetDatabase.IsValidFolder(emptyParent)) AssetDatabase.DeleteAsset(emptyParent);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("[RR CLEANUP] Canonical Garage and Game car folders finalized.");
    }
}
#endif
