using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace KarmaPrototype.EditorTools
{
    public static class KarmaDesktopBuild
    {
        public static void Public() => Build(Array.Empty<string>());
        public static void Presentation() => Build(new[] { "KARMA_PRESENTATION" });

        static void Build(string[] defines)
        {
            if (KarmaWebBuild.HasStagedAssets)
                throw new BuildFailedException("Restore the source assets from the interrupted Web build before building desktop players.");
            var target = EditorUserBuildSettings.activeBuildTarget;
            if (target != BuildTarget.StandaloneWindows64 && target != BuildTarget.StandaloneOSX)
                throw new BuildFailedException("Select StandaloneWindows64 or StandaloneOSX.");

            var args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "-buildOutput");
            if (flag < 0 || flag + 1 >= args.Length)
                throw new BuildFailedException("Specify the player destination with unity build --output.");

#if UNITY_STANDALONE_OSX
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.x64ARM64;
#endif
            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0) throw new BuildFailedException("The build has no enabled scenes.");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                target = target,
                scenes = scenes,
                locationPathName = Path.GetFullPath(args[flag + 1]),
                options = BuildOptions.StrictMode,
                extraScriptingDefines = defines
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Desktop build {report.summary.result} ({report.summary.totalErrors} errors).");
        }
    }
}
