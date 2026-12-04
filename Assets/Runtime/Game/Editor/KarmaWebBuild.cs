using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace KarmaPrototype
{
    public static class KarmaWebBuild
    {
        const string TemporaryFolder = "KarmaWebBuildTemporary";
        static readonly string TemporaryRoot = "Assets/Data/" + TemporaryFolder;
        static readonly string[] StreamCandidates =
        {
            "Assets/Data/Resources/Motions12",
            "Assets/Data/Resources/GameScale_HD_StageStyle",
            "Assets/Data/Resources/BossArtwork",
            "Assets/Arts/SwordWave/Resources/SwordWave"
        };

        // Called by Unity CLI with --execute-method KarmaPrototype.KarmaWebBuild.Run.
        public static void Run()
        {
            var arguments = Environment.GetCommandLineArgs();
            int outputFlag = Array.IndexOf(arguments, "-buildOutput");
            if (outputFlag < 0 || outputFlag == arguments.Length - 1)
                throw new BuildFailedException("Provide the Web output directory with unity build --output.");

            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0)
                throw new BuildFailedException("Enable at least one game scene in the build settings.");

            string output = Path.GetFullPath(arguments[outputFlag + 1]);
            string packing = Path.GetFullPath("Library/KarmaWebBuild/streamed/encounters");
            Directory.CreateDirectory(packing);
            if (AssetDatabase.IsValidFolder(TemporaryRoot))
                throw new BuildFailedException($"Restore the previous build's assets from {TemporaryRoot} first.");
            var files = StreamCandidates.SelectMany(directory => Directory.GetFiles(directory, "*.asset", SearchOption.AllDirectories))
                .Select(file => file.Replace('\\', '/')).OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => (path, key: ResourceKey(path)))
                .Select(file => (file.path, file.key, pack: KarmaWebMotionPacks.ForKey(file.key)))
                .Where(file => file.pack != null).ToArray();
            var moves = new List<(string source, string temporary)>();
            var packs = new Dictionary<string, List<(string path, string key)>>();
            AssetDatabase.CreateFolder("Assets/Data", TemporaryFolder);
            try
            {
                // Keep each original filename. Unity renames ScriptableObjects when their filenames change.
                var folders = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var directory in files.Select(file => SourceDirectory(file.path)).Distinct(StringComparer.Ordinal))
                {
                    string name = directory.Substring("Assets/".Length).Replace('/', '_');
                    string folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(TemporaryRoot, name));
                    if (string.IsNullOrEmpty(folder)) throw new BuildFailedException($"Could not stage {directory}.");
                    folders.Add(directory, folder);
                }
                AssetDatabase.StartAssetEditing();
                try
                {
                    // Runtime poses use KarmaPlayerTimeline. These editor-authored clips never play at runtime.
                    foreach (string folder in new[] { "Animation", "Animation12" })
                    {
                        string clips = "Assets/Data/Resources/Player/" + folder;
                        string tempClips = TemporaryRoot + "/" + folder;
                        Move(clips, tempClips);
                        moves.Add((clips, tempClips));
                    }
                    foreach (var file in files)
                    {
                        string temporary = folders[SourceDirectory(file.path)] + "/" + Path.GetFileName(file.path);
                        Move(file.path, temporary);
                        moves.Add((file.path, temporary));
                        if (!packs.TryGetValue(file.pack, out var entries))
                            packs.Add(file.pack, entries = new List<(string, string)>());
                        entries.Add((temporary, file.key));
                    }
                }
                finally { AssetDatabase.StopAssetEditing(); }

                var definitions = packs.OrderBy(pack => pack.Key).Select(pack => new AssetBundleBuild
                {
                    assetBundleName = pack.Key + ".bundle",
                    assetNames = pack.Value.Select(asset => asset.path).ToArray(),
                    addressableNames = pack.Value.Select(asset => asset.key).ToArray()
                }).ToArray();
                if (definitions.Length != 4 || BuildPipeline.BuildAssetBundles(packing, definitions,
                    BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, BuildTarget.WebGL) == null)
                    throw new BuildFailedException("Could not build the K4RMA encounter packs.");

                BuildGame(output, scenes, Path.Combine(packing, "encounters.manifest"));
                string streaming = Path.Combine(output, "StreamingAssets", "encounters");
                Directory.CreateDirectory(streaming);
                foreach (var pack in definitions)
                    File.Copy(Path.Combine(packing, pack.assetBundleName), Path.Combine(streaming, pack.assetBundleName), true);
            }
            finally
            {
                AssetDatabase.StartAssetEditing();
                try
                {
                    foreach (var pair in moves) Move(pair.temporary, pair.source);
                }
                finally { AssetDatabase.StopAssetEditing(); }
                AssetDatabase.DeleteAsset(TemporaryRoot);
            }
        }

        static string SourceDirectory(string path) => path.Substring(0, path.LastIndexOf('/'));

        static string ResourceKey(string path)
        {
            const string resources = "/Resources/";
            int start = path.IndexOf(resources, StringComparison.Ordinal) + resources.Length;
            return path.Substring(start, path.Length - start - ".asset".Length);
        }

        static void Move(string from, string to)
        {
            string error = AssetDatabase.MoveAsset(from, to);
            if (!string.IsNullOrEmpty(error)) throw new BuildFailedException(error);
        }

        static void BuildGame(string output, string[] scenes, string manifest)
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                target = BuildTarget.WebGL, scenes = scenes, locationPathName = output,
                options = BuildOptions.StrictMode, assetBundleManifestPath = manifest,
                extraScriptingDefines = new[] { "KARMA_WEB_MOTION_PACKS" }
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"K4RMA Web build failed: {report.summary.result}.");
        }
    }
}
