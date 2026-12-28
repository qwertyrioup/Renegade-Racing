using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using RR.Frontend;
using UnityEditor;
using UnityEngine;

public static class GaragePreviewAudit
{
    [MenuItem("Renegade Racing/Project Cleanup/Validate garage and campaign assets")]
    public static void Validate()
    {
        var errors = new List<string>();
        var catalog = GarageCatalog.Load();
        var race = ModernVehicleVisualCatalog.Load();
        var assets = Resources.Load<GarageAssets>("RRFrontend/GarageAssets");
        if (!race) errors.Add("Missing race artwork catalog.");
        if (!assets) errors.Add("Missing GarageAssets.");

        int previewCount = 0;
        foreach (var car in catalog.Cars)
        {
            var visual = race ? race.Car(car.id) : null;
            if (!car.Premium && (visual == null || !visual.rearWheel || !visual.frontWheel))
                errors.Add("Missing race visuals or wheels for " + car.id);
            foreach (var skin in car.skins)
            {
                var sprite = GarageVehiclePreviews.Load(car.id, skin.id);
                if (sprite) previewCount++;
                else errors.Add("Missing garage sprite " + car.id + "/" + skin.id);
                if (!car.Premium && (visual == null || !visual.Body(skin.id)))
                    errors.Add("Missing race body " + car.id + "/" + skin.id);
            }
        }

        var levels = new HashSet<int>();
        foreach (var entry in EditorBuildSettings.scenes.Where(s => s.enabled))
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(entry.path))
                errors.Add("Unresolved build scene " + entry.path);
            var name = System.IO.Path.GetFileNameWithoutExtension(entry.path);
            var match = Regex.Match(name, @"^Level(\d{2})(_|$)");
            if (match.Success) levels.Add(int.Parse(match.Groups[1].Value));
        }
        foreach (var level in Enumerable.Range(1, 24))
            if (!levels.Contains(level)) errors.Add("Missing build level " + level);

        if (errors.Count > 0)
            throw new InvalidOperationException(string.Join("\n", errors));

        Debug.Log($"Validated {previewCount} garage sprites across {catalog.Cars.Count()} cars and {levels.Count} build levels.");
        if (!levels.Contains(25))
            Debug.LogWarning("Level 25 is absent from build settings. It was also absent from the supplied project.");
    }
}
