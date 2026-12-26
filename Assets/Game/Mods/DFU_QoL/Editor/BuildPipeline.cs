#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System;

namespace DFU_QoL.Editor
{
    public class ModBuildPipeline
    {
        const string MOD_DIR = "Assets/Game/Mods/DFU_QoL";
        const string BUILD_OUTPUT_DIR = "Builds/StandaloneWindows";

        static readonly string GAME_DIR = Environment.GetEnvironmentVariable("DFU_GAME_DIR");
        const string GAME_MODS_DIR_SUFFIX = "/DaggerfallUnity_Data/StreamingAssets/Mods";
        const string GAME_EXE_SUFFIX = "/DaggerfallUnity.exe";

        static readonly string GAME_MODS_DIR = GAME_DIR + GAME_MODS_DIR_SUFFIX;
        static readonly string GAME_EXE = GAME_DIR + GAME_EXE_SUFFIX;

        [MenuItem("DFU_Iliac Bay Enhancements/Quality of Life/Build Mod (Batch)")]
        public static void BuildMod()
        {
            BuildBundle();
        }

        [MenuItem("DFU_Iliac Bay Enhancements/Quality of Life/Build Mod & Deploy")]
        public static void BuildModAndDeploy()
        {
            string bundle = BuildBundle();
            if (bundle != null)
                DeployAndLaunch(bundle);
        }

        internal static string BuildBundle()
        {
            string projectPath = Directory.GetParent(Application.dataPath).FullName;
            string modDir = Path.Combine(projectPath, MOD_DIR);
            string outputDir = Path.Combine(projectPath, BUILD_OUTPUT_DIR);
            Directory.CreateDirectory(outputDir);

            string manifestPath = Path.Combine(modDir, "DFU_QoL.dfmod.json");
            if (!File.Exists(manifestPath))
            {
                UnityEngine.Debug.LogError($"DFU_QoL: Manifest not found: {manifestPath}");
                return null;
            }

            string manifestJson = File.ReadAllText(manifestPath);
            var manifest = JsonUtility.FromJson<ModManifest>(manifestJson);
            if (manifest == null || manifest.Files == null || string.IsNullOrWhiteSpace(manifest.ModTitle))
            {
                UnityEngine.Debug.LogError("DFU_QoL: Invalid manifest JSON");
                return null;
            }

            // Collect asset paths from manifest Files list
            List<string> assetPaths = new List<string>();
            foreach (var fileRel in manifest.Files)
            {
                // Files in manifest are relative to project root (e.g., "Assets/Game/Mods/DFU_QoL/Scripts/...")
                string fullPath = Path.Combine(projectPath, fileRel.Replace("/", Path.DirectorySeparatorChar.ToString()));
                if (File.Exists(fullPath))
                    assetPaths.Add(fileRel.Replace("\\", "/")); // Keep as Unity asset path
                else
                {
                    UnityEngine.Debug.LogError($"DFU_QoL: Required file not found: {fullPath}");
                    return null;
                }
            }

            if (assetPaths.Count == 0)
            {
                UnityEngine.Debug.LogError("DFU_QoL: No assets to build");
                return null;
            }

            string catalogPath = MOD_DIR + "/quest_objectives.json";
            if (!assetPaths.Contains(catalogPath) ||
                AssetDatabase.LoadAssetAtPath<TextAsset>(catalogPath) == null)
            {
                UnityEngine.Debug.LogError("DFU_QoL: quest_objectives.json must be included as a text asset.");
                return null;
            }

            // Each build owns its staging assets, even when import or compilation fails.
            string stagingPath = "Assets/Untracked/ModBuilder/DFU_QoL-" + Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(Path.Combine(projectPath, stagingPath));
            try
            {
                List<string> bundleAssetPaths = new List<string>();
                foreach (var assetPath in assetPaths)
                {
                    string ext = Path.GetExtension(assetPath).ToLowerInvariant();
                    string destPath = assetPath;

                    if (ext == ".cs")
                    {
                        // Copy .cs as .txt text asset
                        string fileName = Path.GetFileName(assetPath) + ".txt";
                        string newAssetPath = stagingPath + "/" + fileName;
                        File.Copy(Path.Combine(projectPath, assetPath), Path.Combine(projectPath, newAssetPath), true);
                        AssetDatabase.ImportAsset(newAssetPath, ImportAssetOptions.ForceSynchronousImport);
                        if (AssetDatabase.LoadAssetAtPath<TextAsset>(newAssetPath) == null)
                        {
                            UnityEngine.Debug.LogError($"DFU_QoL: Failed to import source as text: {assetPath}");
                            return null;
                        }
                        destPath = newAssetPath;
                    }

                    bundleAssetPaths.Add(destPath);
                }

                // Add manifest file itself to bundle (standard ModBuilder behavior)
                string manifestAssetPath = "Assets/Game/Mods/DFU_QoL/DFU_QoL.dfmod.json";
                bundleAssetPaths.Add(manifestAssetPath);

                // Build AssetBundle using UnityEditor.BuildPipeline
                AssetBundleBuild[] buildMap = new AssetBundleBuild[1];
                // Use mod title as bundle name (matching standard ModBuilder behavior)
                string bundleName = manifest.ModTitle.ToLowerInvariant() + ".dfmod";
                buildMap[0].assetBundleName = bundleName;
                buildMap[0].assetBundleVariant = "";
                buildMap[0].assetNames = bundleAssetPaths.ToArray();

                var result = UnityEditor.BuildPipeline.BuildAssetBundles(
                    outputDir, buildMap, BuildAssetBundleOptions.None, BuildTarget.StandaloneWindows64);
                string builtBundle = Path.Combine(outputDir, bundleName);
                if (result == null || Array.IndexOf(result.GetAllAssetBundles(), bundleName) < 0 ||
                    !File.Exists(builtBundle) || new FileInfo(builtBundle).Length == 0)
                {
                    UnityEngine.Debug.LogError($"DFU_QoL: Build failed: {builtBundle}");
                    return null;
                }

                UnityEngine.Debug.Log($"DFU_QoL: Build complete: {builtBundle}");

                return builtBundle;
            }
            finally
            {
                AssetDatabase.DeleteAsset(stagingPath);
            }
        }

        internal static string InstallBundle(string source, string mods, string legacyName)
        {
            string target = Path.Combine(mods, Path.GetFileName(source));
            File.Copy(source, target, true);
            string legacy = Path.Combine(mods, legacyName);
            if (!string.Equals(target, legacy, StringComparison.OrdinalIgnoreCase) && File.Exists(legacy))
                File.Move(legacy, legacy + "." + Guid.NewGuid().ToString("N") + ".bak");
            return target;
        }

        static void DeployAndLaunch(string builtBundlePath)
        {
            if (string.IsNullOrEmpty(GAME_DIR) || !Directory.Exists(GAME_MODS_DIR))
            {
                UnityEngine.Debug.LogError($"DFU_QoL: Game Mods directory not found: {GAME_MODS_DIR}");
                return;
            }

            try
            {
                string destMod = InstallBundle(builtBundlePath, GAME_MODS_DIR, "DFU_QoL.dfmod");
                UnityEngine.Debug.Log($"DFU_QoL: Copied mod to {destMod}");
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogError($"DFU_QoL: Failed to copy mod: {e.Message}");
                return;
            }

            if (!File.Exists(GAME_EXE))
            {
                UnityEngine.Debug.LogError($"DFU_QoL: Game executable not found: {GAME_EXE}");
                return;
            }

            try
            {
                Process.Start(GAME_EXE);
                UnityEngine.Debug.Log("DFU_QoL: Launched Daggerfall Unity");
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogError($"DFU_QoL: Failed to launch game: {e.Message}");
            }
        }

        [System.Serializable]
        class ModManifest
        {
            public string ModTitle;
            public string[] Files;
        }
    }
}
#endif
