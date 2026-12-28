using System.IO;
using UnityEditor;
using UnityEngine;

// Applies supplied art only. Existing race scenes and vehicle prefabs are never saved.
[InitializeOnLoad]
public static class WorldMatchedMorrisInstaller
{
    static WorldMatchedMorrisInstaller(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        const string request="Diagnostics/GarageStore/WorldMatched/import.request";
        if(!File.Exists(request)||EditorApplication.isCompiling||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(request);
        try{Import();}catch(System.Exception e){File.WriteAllText("Diagnostics/GarageStore/WorldMatched/import.result",e.ToString());Debug.LogException(e);}
    }
    public static void Import()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        ModernVehicleArtInstaller.Import();
        File.WriteAllText("Diagnostics/GarageStore/WorldMatched/import.result","PASS");
    }
}
