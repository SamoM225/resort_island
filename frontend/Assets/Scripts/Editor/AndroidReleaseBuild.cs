using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ResortIsland.Editor
{
    /// <summary>
    /// Release build of the game for Android (the playtest build), for when CI has no Unity license.
    /// From the menu (Resort Island → Build Android APK) or the command line:
    ///   Unity -batchmode -quit -projectPath frontend -buildTarget Android
    ///         -executeMethod ResortIsland.Editor.AndroidReleaseBuild.BuildFromCommandLine
    ///         -buildVersion 0.1.0 -out build/ResortIsland-0.1.0.apk
    /// (not "-version": Unity reads that one itself, prints its own version and quits).
    /// A release build (not a Development Build) talks to the production backend (BackendEnvironment).
    /// The version code follows the CI scheme (GameCI, versioning: Semantic): major * 1000000 + minor * 1000 + patch.
    /// Without a keystore in the Player settings the build is signed with the debug key: fine for sideloading,
    /// not for Google Play.
    /// </summary>
    public static class AndroidReleaseBuild
    {
        [MenuItem("Resort Island/Build Android APK (release)")]
        private static void BuildFromMenu()
        {
            string version = PlayerSettings.bundleVersion;
            string path = EditorUtility.SaveFilePanel("Android release build", "", $"ResortIsland-{version}.apk", "apk");
            if (!string.IsNullOrEmpty(path)) Build(version, path);
        }

        public static void BuildFromCommandLine()
        {
            string version = Argument("-buildVersion") ?? PlayerSettings.bundleVersion;
            string output = Argument("-out") ?? $"build/ResortIsland-{version}.apk";
            BuildReport report = Build(version, output);
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        /// <summary>The Android version code of "major.minor.patch" (a leading "v" is allowed).</summary>
        public static int VersionCode(string version)
        {
            string[] parts = (version ?? "").Trim().TrimStart('v').Split('.');
            if (parts.Length < 2 || parts.Length > 3) throw new ArgumentException($"Version '{version}' is not major.minor[.patch].");
            int[] numbers = parts.Select(part => int.Parse(part)).ToArray();
            int patch = numbers.Length == 3 ? numbers[2] : 0;
            if (numbers[1] >= 1000 || patch >= 1000) throw new ArgumentException($"Version '{version}': minor and patch must be below 1000.");
            return numbers[0] * 1000000 + numbers[1] * 1000 + patch;
        }

        public static BuildReport Build(string version, string output)
        {
            PlayerSettings.bundleVersion = version.TrimStart('v');
            PlayerSettings.Android.bundleVersionCode = VersionCode(version);
            EditorUserBuildSettings.buildAppBundle = output.EndsWith(".aab", StringComparison.OrdinalIgnoreCase);
            string directory = Path.GetDirectoryName(Path.GetFullPath(output));
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = output,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[AndroidReleaseBuild] {report.summary.result}: {output} (version {PlayerSettings.bundleVersion}, " +
                      $"code {PlayerSettings.Android.bundleVersionCode}, {report.summary.totalSize / (1024 * 1024)} MB, " +
                      $"{report.summary.totalErrors} errors)");
            return report;
        }

        private static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }
    }
}
