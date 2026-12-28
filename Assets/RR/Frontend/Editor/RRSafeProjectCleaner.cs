#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// Conservative cleanup helper for Renegade Racing.
// Never rewrites garage scripts, scenes, prefabs, catalogs, or asset GUIDs.
// No automatic deletion. Only manually selected, audited media may be moved.
public static class RRSafeProjectCleaner
{
    private const string MenuRoot = "Renegade Racing/Project Cleanup/";
    private const string Quarantine = "Assets/_RR_Quarantine";
    private const string FinalPreviews = "Assets/RR/Cars/Garage/Resources/RRFrontend/Garage/VehiclePreviews/";

    private static readonly HashSet<string> MediaExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".tga", ".psd", ".tif", ".tiff", ".webp", ".bmp",
        ".wav", ".mp3", ".ogg"
    };

    // These file types may hold references to other assets. Keep EVERY such file
    // as a root, even if it is not in the build settings, to protect old levels.
    private static readonly HashSet<string> RootExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".unity", ".prefab", ".asset", ".mat", ".controller", ".overridecontroller",
        ".anim", ".playable", ".rendertexture", ".scenetemplate", ".timeline",
        ".shadergraph", ".vfx", ".uxml", ".uss", ".asmdef"
    };

    private sealed class Snapshot
    {
        public string[] All;
        public HashSet<string> Referenced;
        public HashSet<string> CodeTokens;
        public string[] Roots;
    }

    private static string ProjectRoot
    {
        get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); }
    }

    [MenuItem(MenuRoot + "1 - Audit everything (NO changes)")]
    public static void Audit()
    {
        try
        {
            var s = Inspect();
            string folder = NewReportFolder();
            string inventory = Path.Combine(folder, "AssetInventory.csv");
            string scripts = Path.Combine(folder, "ScriptReview.csv");
            string summary = Path.Combine(folder, "README.txt");
            int candidates = 0, protectedCount = 0, scriptCount = 0;
            var scriptRows = new List<string> { "Path,SerializedReference,Folder,Warning" };
            var rows = new List<string> { "Path,Extension,Classification,ReferencedByAssetGraph,NameAppearsInCode,ApproxBytes" };

            foreach (string path in s.All)
            {
                string ext = Path.GetExtension(path);
                bool referenced = s.Referenced.Contains(path);
                bool nameInCode = NameReferencedByCode(s.CodeTokens, path);
                string classification = Classify(path, referenced, nameInCode);
                if (classification == "REVIEW_UNREFERENCED_MEDIA") candidates++;
                if (classification.StartsWith("PROTECT_", StringComparison.Ordinal)) protectedCount++;
                if (ext.Equals(".cs", StringComparison.OrdinalIgnoreCase))
                {
                    scriptCount++;
                    scriptRows.Add(Csv(path) + "," + (referenced ? "YES" : "NO") + "," +
                        Csv(path.Contains("/Editor/") ? "EDITOR" : "RUNTIME_OR_OTHER") +
                        "," + Csv("NEVER auto-delete: code can be used via C# references, reflection, or startup hooks"));
                }
                long size = 0;
                try { var f = new FileInfo(Path.Combine(ProjectRoot, path)); if (f.Exists) size = f.Length; }
                catch { /* size is informational only */ }
                rows.Add(string.Join(",", Csv(path), Csv(ext), Csv(classification),
                    referenced ? "YES" : "NO", nameInCode ? "YES" : "NO", size.ToString()));
            }

            File.WriteAllLines(inventory, rows.ToArray(), Encoding.UTF8);
            File.WriteAllLines(scripts, scriptRows.ToArray(), Encoding.UTF8);
            File.WriteAllText(summary,
                "RENEGADE RACING - NON-DESTRUCTIVE PROJECT AUDIT\r\n" +
                "Date: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" +
                "Assets scanned: " + s.All.Length + "\r\n" +
                "Root assets (scenes/prefabs/catalogs/materials/etc.): " + s.Roots.Length + "\r\n" +
                "Assets marked protected: " + protectedCount + "\r\n" +
                "Media candidates for MANUAL review: " + candidates + "\r\n" +
                "Scripts for manual review ONLY: " + scriptCount + "\r\n\r\n" +
                "REVIEW_UNREFERENCED_MEDIA means NO serialized dependency was found AND no matching " +
                "filename token was seen in scanned source. IT DOES NOT PROVE THE FILE IS UNUSED.\r\n" +
                "Code-generated paths, reflection, Addressables, build processors and external tools " +
                "can still require these assets.\r\n\r\n" +
                "This audit does not move or delete anything. Never bulk-delete C# scripts or whole asset folders.\r\n" +
                "Protect all 25 levels, the garage previews, premium cars and their original race sprites.\r\n",
                Encoding.UTF8);
            Debug.Log("[RR CLEANUP] Audit complete. " + s.All.Length + " assets; " +
                      candidates + " media for manual review; " + scriptCount + " C# scripts. " + folder);
            EditorUtility.RevealInFinder(inventory);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorUtility.DisplayDialog("RR cleanup audit failed", ex.Message, "OK"); }
        finally { EditorUtility.ClearProgressBar(); }
    }

    [MenuItem(MenuRoot + "2 - Find byte-identical media (NO changes)")]
    public static void FindDuplicates()
    {
        try
        {
            string folder = NewReportFolder();
            var assets = AssetDatabase.GetAllAssetPaths()
                .Where(p => p.StartsWith("Assets/", StringComparison.Ordinal) &&
                            MediaExtensions.Contains(Path.GetExtension(p)))
                .ToArray();
            var bySize = new Dictionary<long, List<string>>();
            foreach (string path in assets)
            {
                string full = Path.Combine(ProjectRoot, path);
                if (!File.Exists(full)) continue;
                long size = new FileInfo(full).Length;
                if (!bySize.ContainsKey(size)) bySize[size] = new List<string>();
                bySize[size].Add(path);
            }
            var hashes = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            using (var sha = SHA256.Create())
            {
                var pairs = bySize.Where(p => p.Value.Count > 1).SelectMany(p => p.Value).ToArray();
                for (int i = 0; i < pairs.Length; i++)
                {
                    EditorUtility.DisplayProgressBar("Checking byte-identical artwork", pairs[i], (float)i / Math.Max(1, pairs.Length));
                    using (var fs = File.OpenRead(Path.Combine(ProjectRoot, pairs[i])))
                    {
                        string digest = BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "");
                        if (!hashes.ContainsKey(digest)) hashes[digest] = new List<string>();
                        hashes[digest].Add(pairs[i]);
                    }
                }
            }
            var rows = new List<string> { "SHA256,Bytes,Path,Important" };
            int groups = 0;
            foreach (var item in hashes.Where(p => p.Value.Count > 1).OrderByDescending(p => p.Value.Count))
            {
                groups++;
                foreach (string path in item.Value)
                    rows.Add(Csv(item.Key) + "," + new FileInfo(Path.Combine(ProjectRoot, path)).Length + "," +
                             Csv(path) + "," + Csv("Same bytes does NOT mean same Unity GUID or safe deletion"));
            }
            string output = Path.Combine(folder, "IdenticalMedia.csv");
            File.WriteAllLines(output, rows.ToArray(), Encoding.UTF8);
            Debug.Log("[RR CLEANUP] Byte-identical media groups: " + groups + ". Report: " + output);
            EditorUtility.RevealInFinder(output);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorUtility.DisplayDialog("Duplicate scan failed", ex.Message, "OK"); }
        finally { EditorUtility.ClearProgressBar(); }
    }

    [MenuItem(MenuRoot + "3 - Quarantine SELECTED safe candidates (no deletion)")]
    public static void QuarantineSelected()
    {
        var selected = Selection.objects.Select(AssetDatabase.GetAssetPath)
            .Where(p => !string.IsNullOrEmpty(p)).Distinct().ToArray();
        if (selected.Length == 0)
        {
            EditorUtility.DisplayDialog("Select assets first", "Select one or more individual PNG/audio files in the Unity Project window, then run this command.", "OK");
            return;
        }
        if (selected.Any(AssetDatabase.IsValidFolder))
        {
            EditorUtility.DisplayDialog("Folders are intentionally blocked", "Select individual artwork files only. Whole-folder removal is too risky for scenes and dynamically loaded assets.", "OK");
            return;
        }
        try
        {
            var s = Inspect();
            var safe = new List<string>();
            var blocked = new List<string>();
            foreach (string path in selected)
            {
                string status = Classify(path, s.Referenced.Contains(path), NameReferencedByCode(s.CodeTokens, path));
                if (status == "REVIEW_UNREFERENCED_MEDIA" && path.StartsWith("Assets/RR/", StringComparison.Ordinal))
                    safe.Add(path);
                else
                    blocked.Add(path + " (" + status + ")");
            }
            if (safe.Count == 0)
            {
                EditorUtility.DisplayDialog("No candidates can be quarantined",
                    "The selected files have references or are protected. Nothing was moved.\n\n" +
                    string.Join("\n", blocked.Take(8).ToArray()), "OK");
                return;
            }
            string sample = string.Join("\n", safe.Take(8).ToArray());
            if (!EditorUtility.DisplayDialog("Move selected media into quarantine?",
                    "This will MOVE " + safe.Count + " unreferenced media file(s) to " + Quarantine +
                    " while retaining Unity GUIDs. It will NOT delete anything.\n\n" + sample +
                    (safe.Count > 8 ? "\n..." : "") +
                    "\n\nUntracked runtime references may exist. Make sure your project is backed up and retest every scene before deletion.",
                    "Quarantine these files", "Cancel")) return;

            EnsureFolder(Quarantine);
            int moved = 0;
            var failed = new List<string>();
            foreach (string path in safe)
            {
                // Mirrors the original location, permitting exact-path restoration.
                string dest = Quarantine + "/" + path.Substring("Assets/".Length);
                EnsureFolder(Path.GetDirectoryName(dest).Replace('\\', '/'));
                if (AssetDatabase.LoadMainAssetAtPath(dest) != null || File.Exists(Path.Combine(ProjectRoot, dest)))
                { failed.Add(path + " (destination exists)"); continue; }
                string err = AssetDatabase.MoveAsset(path, dest);
                if (string.IsNullOrEmpty(err)) moved++;
                else failed.Add(path + " (" + err + ")");
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[RR CLEANUP] Quarantined " + moved + " media files; blocked " +
                      blocked.Count + "; failed " + failed.Count +
                      ". Restore via menu 4 if any scene or garage preview changes.");
            if (failed.Count > 0) Debug.LogWarning("[RR CLEANUP] Failed moves:\n" + string.Join("\n", failed.ToArray()));
            EditorUtility.DisplayDialog("Quarantine finished", moved + " files moved without deletion.\n" +
                blocked.Count + " protected files skipped.\n" + failed.Count + " move failures.\n\n" +
                "Test garage, all scenes and an Android build before removing anything permanently.", "OK");
        }
        catch (Exception ex) { Debug.LogException(ex); EditorUtility.DisplayDialog("Quarantine failed", ex.Message, "OK"); }
        finally { EditorUtility.ClearProgressBar(); }
    }

    [MenuItem(MenuRoot + "4 - Restore ALL quarantined media")]
    public static void RestoreAll()
    {
        if (!AssetDatabase.IsValidFolder(Quarantine))
        {
            EditorUtility.DisplayDialog("Nothing to restore", "No quarantine directory exists.", "OK");
            return;
        }
        string prefix = Quarantine + "/";
        var paths = AssetDatabase.GetAllAssetPaths()
            .Where(p => p.StartsWith(prefix, StringComparison.Ordinal) &&
                        !AssetDatabase.IsValidFolder(p) && MediaExtensions.Contains(Path.GetExtension(p)))
            .ToArray();
        if (paths.Length == 0) { EditorUtility.DisplayDialog("No quarantined media", "There are no eligible images/audio files to restore.", "OK"); return; }
        if (!EditorUtility.DisplayDialog("Restore quarantined media", "Restore " + paths.Length + " media files to their original locations?", "Restore all", "Cancel")) return;
        int restored = 0;
        var failures = new List<string>();
        foreach (string src in paths)
        {
            string dest = "Assets/" + src.Substring(prefix.Length);
            EnsureFolder(Path.GetDirectoryName(dest).Replace('\\', '/'));
            if (AssetDatabase.LoadMainAssetAtPath(dest) != null || File.Exists(Path.Combine(ProjectRoot, dest)))
            { failures.Add(src + " (original destination occupied)"); continue; }
            string err = AssetDatabase.MoveAsset(src, dest);
            if (string.IsNullOrEmpty(err)) restored++;
            else failures.Add(src + " (" + err + ")");
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[RR CLEANUP] Restored " + restored + " media files; failures " + failures.Count);
        if (failures.Count > 0) Debug.LogWarning(string.Join("\n", failures.ToArray()));
        EditorUtility.DisplayDialog("Restore complete", restored + " files restored, " + failures.Count + " failures. See Unity Console.", "OK");
    }

    [MenuItem(MenuRoot + "5 - Remove EMPTY folders (with confirmation)")]
    public static void RemoveEmptyFolders()
    {
        try
        {
            string rrFull = Path.Combine(Application.dataPath, "RR");
            if (!Directory.Exists(rrFull)) return;
            var folders = Directory.GetDirectories(rrFull, "*", SearchOption.AllDirectories)
                .OrderByDescending(p => p.Length).ToArray();
            var candidates = new List<string>();
            foreach (string folder in folders)
            {
                string assetPath = "Assets/" + folder.Substring(Application.dataPath.Length + 1)
                    .Replace('\\', '/');
                if (assetPath.Contains("/Resources/") || assetPath.Contains("/Editor/") ||
                    assetPath.StartsWith("Assets/RR/Frontend/Resources", StringComparison.Ordinal) ||
                    assetPath.StartsWith(Quarantine, StringComparison.Ordinal)) continue;
                if (Directory.GetFileSystemEntries(folder).Length == 0)
                    candidates.Add(assetPath);
            }
            if (candidates.Count == 0)
            {
                EditorUtility.DisplayDialog("No empty folders", "No removable empty folder was found under Assets/RR.", "OK");
                return;
            }
            string folderReport = NewReportFolder();
            File.WriteAllLines(Path.Combine(folderReport, "EmptyFoldersBeforeCleanup.txt"), candidates.ToArray(), Encoding.UTF8);
            if (!EditorUtility.DisplayDialog("Remove empty Unity folders?",
                    candidates.Count + " EMPTY folders were found. Their list is saved in " + folderReport +
                    ".\nThis deletes only empty folders and their Unity folder .meta files. " +
                    "Back up your project first; scripts that refer to a folder GUID could be affected.\n\n" +
                    string.Join("\n", candidates.Take(6).ToArray()),
                    "Remove empty folders", "Cancel")) return;
            int deleted = 0;
            foreach (string folder in candidates)
            {
                string full = Path.Combine(ProjectRoot, folder);
                if (!Directory.Exists(full) || Directory.GetFileSystemEntries(full).Length != 0) continue;
                if (AssetDatabase.DeleteAsset(folder)) deleted++;
            }
            AssetDatabase.Refresh();
            Debug.Log("[RR CLEANUP] Removed " + deleted + " empty folder(s). List: " + folderReport);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorUtility.DisplayDialog("Empty-folder cleanup failed", ex.Message, "OK"); }
    }

    private static Snapshot Inspect()
    {
        var paths = AssetDatabase.GetAllAssetPaths()
            .Where(p => p.StartsWith("Assets/", StringComparison.Ordinal) &&
                        !p.StartsWith(Quarantine + "/", StringComparison.Ordinal) &&
                        !AssetDatabase.IsValidFolder(p))
            .ToArray();
        var roots = paths.Where(p => IsRoot(p)).ToArray();
        var referenced = new HashSet<string>(StringComparer.Ordinal);
        if (roots.Length > 0)
        {
            EditorUtility.DisplayProgressBar("RR project audit", "Checking Unity asset dependency graph", .15f);
            foreach (string item in AssetDatabase.GetDependencies(roots, true))
                referenced.Add(item);
        }
        // Gather exact filename tokens seen in C# or project configuration source files.
        // This is a conservative false-positive filter, NOT proof of dynamic dependencies.
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var codePaths = paths.Where(p => p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
                                         p.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
                                         p.EndsWith(".asmdef", StringComparison.OrdinalIgnoreCase) ||
                                         p.EndsWith(".uxml", StringComparison.OrdinalIgnoreCase) ||
                                         p.EndsWith(".txt", StringComparison.OrdinalIgnoreCase));
        foreach (string path in codePaths)
        {
            string full = Path.Combine(ProjectRoot, path);
            try
            {
                string content = File.ReadAllText(full);
                foreach (Match token in Regex.Matches(content, @"[A-Za-z_][A-Za-z0-9_]*"))
                    tokens.Add(token.Value);
            }
            catch (IOException) { /* inaccessible files will remain review-only; never auto-delete */ }
            catch (UnauthorizedAccessException) { }
        }
        return new Snapshot { All = paths, Referenced = referenced, CodeTokens = tokens, Roots = roots };
    }

    private static bool IsRoot(string path)
    {
        if (RootExtensions.Contains(Path.GetExtension(path))) return true;
        if (path.IndexOf("/Resources/", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (path.IndexOf("/StreamingAssets/", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    private static bool NameReferencedByCode(HashSet<string> tokens, string path)
    {
        string stem = Path.GetFileNameWithoutExtension(path);
        // Generic filenames like default.png are usually referenced dynamically.
        if (string.IsNullOrEmpty(stem) || stem.Equals("default", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("flame", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("frost", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("gold", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("shadow", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("neon", StringComparison.OrdinalIgnoreCase)) return true;
        return tokens.Contains(stem);
    }

    private static string Classify(string path, bool referenced, bool nameInCode)
    {
        string ext = Path.GetExtension(path);
        if (path.StartsWith(Quarantine + "/", StringComparison.Ordinal)) return "PROTECT_QUARANTINED";
        if (path.StartsWith(FinalPreviews, StringComparison.Ordinal) ||
            path.IndexOf("/Resources/", StringComparison.OrdinalIgnoreCase) >= 0 ||
            path.IndexOf("/StreamingAssets/", StringComparison.OrdinalIgnoreCase) >= 0)
            return "PROTECT_RUNTIME_LOADED";
        if (path.IndexOf("/Editor/", StringComparison.OrdinalIgnoreCase) >= 0) return "PROTECT_EDITOR_TOOLS";
        if (ext.Equals(".cs", StringComparison.OrdinalIgnoreCase)) return "SCRIPT_REVIEW_ONLY";
        if (IsRoot(path)) return "PROTECT_SCENE_PREFAB_CONFIG_OR_MATERIAL";
        if (referenced) return "PROTECT_SERIALIZED_REFERENCE";
        if (nameInCode) return "PROTECT_POSSIBLE_CODE_REFERENCE";
        if (MediaExtensions.Contains(ext)) return "REVIEW_UNREFERENCED_MEDIA";
        return "REVIEW_OTHER_NO_AUTO_ACTION";
    }

    private static void EnsureFolder(string path)
    {
        path = path.Replace('\\', '/').TrimEnd('/');
        if (AssetDatabase.IsValidFolder(path)) return;
        string[] pieces = path.Split('/');
        if (pieces.Length == 0 || pieces[0] != "Assets")
            throw new InvalidOperationException("Folder must be under Assets: " + path);
        string cursor = "Assets";
        for (int i = 1; i < pieces.Length; i++)
        {
            string next = cursor + "/" + pieces[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                string id = AssetDatabase.CreateFolder(cursor, pieces[i]);
                if (string.IsNullOrEmpty(id)) throw new IOException("Couldn't create " + next);
            }
            cursor = next;
        }
    }

    private static string NewReportFolder()
    {
        string folder = Path.Combine(ProjectRoot, "RR_Cleanup_Reports", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static string Csv(string text)
    {
        return "\"" + (text ?? "").Replace("\"", "\"\"") + "\"";
    }
}
#endif
