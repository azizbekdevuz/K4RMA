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
        const string ResourceRoot = "Assets/Data/Resources";
        const string OpeningFolder = "KarmaWebOpening";
        const string OpeningAssets = ResourceRoot + "/" + OpeningFolder;
        static readonly string[] StreamCandidates =
        {
            "Assets/Data/Resources/Motions12",
            "Assets/Data/Resources/GameScale_HD_StageStyle",
            "Assets/Data/Resources/BossArtwork",
            "Assets/Arts/SwordWave/Resources/SwordWave",
            "Assets/Arts/Resources/Backgrounds",
            "Assets/Data/Resources/Guard",
            "Assets/Data/Resources/RisingSlash",
            "Assets/Data/Resources/SwordWave",
            "Assets/Arts/RisingSlash/Resources/RisingSlash"
        };

        internal static bool HasStagedAssets => AssetDatabase.IsValidFolder(TemporaryRoot) || AssetDatabase.IsValidFolder(OpeningAssets);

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
            if (HasStagedAssets)
                throw new BuildFailedException($"Restore the previous build's assets from {TemporaryRoot} first.");
            var files = StreamCandidates.SelectMany(directory => Directory.GetFiles(directory, "*", SearchOption.AllDirectories))
                .Select(file => file.Replace('\\', '/'))
                .Where(path => Path.GetExtension(path) is ".asset" or ".swordlook" or ".swordrevival"
                    || path.StartsWith("Assets/Arts/Resources/Backgrounds/", StringComparison.Ordinal) && Path.GetExtension(path) == ".png")
                .Concat(new[] { "Assets/Data/Resources/KarmaArtworkSettings.asset", "Assets/Data/Resources/KarmaSpriteLibrary.asset",
                    "Assets/Audio/Resources/KarmaSfxLibrary.asset",
                    "Assets/Data/Resources/Shared/Effects/ParrySuccess.asset",
                    "Assets/Arts/Resources/Shared/Props.png",
                    "Assets/Arts/Resources/Shared/ReferencePoses.png",
                    "Assets/Arts/Resources/Shared/Effects/Personalization.png",
                    "Assets/Arts/Resources/Shared/Effects/Parry.png",
                    "Assets/Arts/Resources/Shared/Effects/Guardian.png",
                    "Assets/Arts/Resources/Shared/Effects/StunStars.png" })
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => (path, key: ResourceKey(path)))
                .Select(file => (file.path, file.key, pack: KarmaWebMotionPacks.ForKey(file.key)))
                .Where(file => file.pack != null).ToArray();
            var moves = new List<(string source, string temporary)>();
            var packs = new Dictionary<string, List<(string path, string key)>>();
            AssetDatabase.CreateFolder("Assets/Data", TemporaryFolder);
            try
            {
                CreateOpeningArtwork();
                CreateOpeningAudio();
                CreateOpeningScreens();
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
                    string gate = "Assets/Data/Resources/" + KarmaWebMotionPacks.GateScreen + ".bytes";
                    string stagedGate = TemporaryRoot + "/04_Boss_Gate.bytes";
                    Move(gate, stagedGate);
                    moves.Add((gate, stagedGate));
                    packs.Add(KarmaWebMotionPacks.Training, new List<(string, string)> { (stagedGate, KarmaWebMotionPacks.GateScreen) });
                    foreach (string key in KarmaOpeningTextures.ResourcePaths)
                    {
                        string source = "Assets/Arts/Resources/" + key + ".png";
                        string temporary = TemporaryRoot + "/" + Path.GetFileName(source);
                        Move(source, temporary);
                        moves.Add((source, temporary));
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
                if (definitions.Length != 5 || BuildPipeline.BuildAssetBundles(packing, definitions,
                    BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, BuildTarget.WebGL) == null)
                    throw new BuildFailedException("Could not build the K4RMA encounter packs.");

                BuildGame(output, scenes, Path.Combine(packing, "encounters.manifest"));
                string streaming = Path.Combine(output, "StreamingAssets", "encounters");
                Directory.CreateDirectory(streaming);
                foreach (var pack in definitions)
                    File.Copy(Path.Combine(packing, pack.assetBundleName), Path.Combine(streaming, pack.assetBundleName), true);
                string music = Path.Combine(output, "StreamingAssets", "music");
                Directory.CreateDirectory(music);
                foreach (string name in new[] { "title.flac", "arena.flac" })
                    File.Copy(Path.Combine("Library/KarmaWebBuild/music", name), Path.Combine(music, name), true);
            }
            finally
            {
                AssetDatabase.StartAssetEditing();
                try
                {
                    for (int i = moves.Count - 1; i >= 0; i--) Move(moves[i].temporary, moves[i].source);
                }
                finally { AssetDatabase.StopAssetEditing(); }
                AssetDatabase.DeleteAsset(TemporaryRoot);
                AssetDatabase.DeleteAsset(OpeningAssets);
            }
        }

        // The title and training room only need player, tutorial and interface art.
        // Full-resolution arenas and guardian sheets stay in the encounter bundles.
        static void CreateOpeningArtwork()
        {
            AssetDatabase.CreateFolder(ResourceRoot, OpeningFolder);
            var full = AssetDatabase.LoadAssetAtPath<KarmaArtworkSettings>("Assets/Data/Resources/KarmaArtworkSettings.asset");
            var opening = UnityEngine.Object.Instantiate(full);
            var sprites = UnityEngine.ScriptableObject.CreateInstance<KarmaSpriteLibrary>();
            sprites.sheets = full.spriteLibrary.sheets.Where(sheet =>
                sheet.id is "PlayerVFX" or "HitVFX" or "UI").ToArray();
            opening.spriteLibrary = sprites;
            opening.dojoBackground = opening.mountainBackground = null;
            opening.dojoPanorama = opening.mountainPanorama = null;
            opening.menuBackground = null;
            opening.neutralGuardian = null;
            opening.playerHurt = opening.playerDeath = null;
            AssetDatabase.CreateAsset(sprites, OpeningAssets + "/Sprites.asset");
            AssetDatabase.CreateAsset(opening, OpeningAssets + "/Artwork.asset");
        }

        [Serializable]
        sealed class OpeningMedia
        {
            public string screens, music, title, arena;
            public string[] images;
        }

        static void CreateOpeningScreens()
        {
            AssetDatabase.CreateFolder(OpeningAssets, "Screens");
            var audio = AssetDatabase.LoadAssetAtPath<KarmaSfxLibrary>("Assets/Audio/Resources/KarmaSfxLibrary.asset");
            var settings = new OpeningMedia
            {
                screens = OpeningAssets + "/Screens",
                music = "Library/KarmaWebBuild/music",
                title = AssetDatabase.GetAssetPath(audio.Clips[(int)KarmaSfxId.MenuMainTheme + audio.DefaultMenuTrack]),
                arena = AssetDatabase.GetAssetPath(audio.Clips[(int)KarmaSfxId.AmbArenaLoop]),
                images = KarmaOpeningTextures.ResourcePaths.Select(key => "Assets/Arts/Resources/" + key + ".png").ToArray()
            };
            var start = new System.Diagnostics.ProcessStartInfo
            {
                FileName = UnityEngine.Application.platform == UnityEngine.RuntimePlatform.WindowsEditor ? "python" : "python3",
                Arguments = "tools/web/prepare-opening.py",
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardError = true
            };
            using (var encoder = System.Diagnostics.Process.Start(start))
            {
                encoder.StandardInput.WriteLine(UnityEngine.JsonUtility.ToJson(settings));
                encoder.StandardInput.Close();
                string error = encoder.StandardError.ReadToEnd();
                encoder.WaitForExit();
                if (encoder.ExitCode != 0) throw new BuildFailedException("Could not prepare opening media: " + error);
            }
            foreach (string source in settings.images)
                AssetDatabase.ImportAsset(settings.screens + "/" + Path.GetFileNameWithoutExtension(source) + ".bytes",
                    ImportAssetOptions.ForceSynchronousImport);
        }

        static void CreateOpeningAudio()
        {
            var full = AssetDatabase.LoadAssetAtPath<KarmaSfxLibrary>("Assets/Audio/Resources/KarmaSfxLibrary.asset");
            var opening = UnityEngine.Object.Instantiate(full);
            var first = (int)KarmaSfxId.MenuMainTheme;
            for (int index = first; index <= (int)KarmaSfxId.MenuFourGuardiansB; index++)
                if (index != first + full.DefaultMenuTrack) opening.Clips[index] = null;
            for (int index = 0; index < opening.Clips.Length; index++)
            {
                var cue = (KarmaSfxId)index;
                bool guardianAttack = cue >= KarmaSfxId.RsDashStart && cue <= KarmaSfxId.GdUltimate
                    || cue >= KarmaSfxId.SwPerSwordThunder && cue <= KarmaSfxId.GdDomeFailure;
                if (guardianAttack && cue is not (KarmaSfxId.SwWaveLaunch or KarmaSfxId.SwWaveImpact
                    or KarmaSfxId.GdShieldActivate or KarmaSfxId.GdBasicSwing))
                    opening.Clips[index] = null;
            }
            opening.Clips[(int)KarmaSfxId.CombatBossSpinningStars] = null;
            opening.Clips[first + full.DefaultMenuTrack] = null;
            opening.Clips[(int)KarmaSfxId.AmbArenaLoop] = null;
            AssetDatabase.CreateAsset(opening, OpeningAssets + "/Audio.asset");
        }

        static string SourceDirectory(string path) => path.Substring(0, path.LastIndexOf('/'));

        static string ResourceKey(string path)
        {
            const string resources = "/Resources/";
            int start = path.IndexOf(resources, StringComparison.Ordinal) + resources.Length;
            return path.Substring(start, path.LastIndexOf('.') - start);
        }

        static void Move(string from, string to)
        {
            string error = AssetDatabase.MoveAsset(from, to);
            if (!string.IsNullOrEmpty(error)) throw new BuildFailedException(error);
        }

        static void BuildGame(string output, string[] scenes, string manifest)
        {
            var previous = PlayerSettings.WebGL.compressionFormat;
            var previousCodegen = PlayerSettings.GetIl2CppCodeGeneration(NamedBuildTarget.WebGL);
#if UNITY_WEBGL
            var previousOptimization = UnityEditor.WebGL.UserBuildSettings.codeOptimization;
#endif
            try
            {
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
                PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);
#if UNITY_WEBGL
                UnityEditor.WebGL.UserBuildSettings.codeOptimization = UnityEditor.WebGL.WasmCodeOptimization.DiskSizeLTO;
#endif
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    target = BuildTarget.WebGL, scenes = scenes, locationPathName = output,
                    options = BuildOptions.StrictMode, assetBundleManifestPath = manifest,
                    extraScriptingDefines = new[] { "KARMA_WEB_MOTION_PACKS" }
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException($"K4RMA Web build failed: {report.summary.result}.");
            }
            finally
            {
                PlayerSettings.WebGL.compressionFormat = previous;
                PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, previousCodegen);
#if UNITY_WEBGL
                UnityEditor.WebGL.UserBuildSettings.codeOptimization = previousOptimization;
#endif
            }
        }
    }
}
