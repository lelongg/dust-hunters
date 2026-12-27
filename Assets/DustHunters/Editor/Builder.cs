using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DustHunters.Editor
{
    public static class Builder
    {
        [MenuItem("Dust Hunters/Build Android APK")]
        public static void BuildFromMenu() => Build(Path.GetFullPath("Builds/DustHunters.apk"), PlayerSettings.bundleVersion, PlayerSettings.Android.bundleVersionCode);

        public static void BuildAndroid()
        {
            try
            {
                var arguments = ReadArguments(Environment.GetCommandLineArgs());
                if (!arguments.TryGetValue("customBuildPath", out var path)) throw new BuildFailedException("Missing -customBuildPath");
                if (!arguments.TryGetValue("buildVersion", out var version)) throw new BuildFailedException("Missing -buildVersion");
                if (!arguments.TryGetValue("androidVersionCode", out var text) || !int.TryParse(text, out var code) || code <= 0)
                    throw new BuildFailedException("Missing or invalid -androidVersionCode");
                Build(path, version, code);
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        static void Build(string path, string version, int versionCode)
        {
            ProjectConfigurator.Apply();
            PlayerSettings.bundleVersion = version;
            PlayerSettings.Android.bundleVersionCode = versionCode;
            PlayerSettings.Android.useCustomKeystore = false;
            EditorUserBuildSettings.development = false;
            EditorUserBuildSettings.allowDebugging = false;
            EditorUserBuildSettings.connectProfiler = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Public;

            if (!path.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) path += ".apk";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ProjectConfigurator.MainScene },
                locationPathName = path,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.CompressWithLz4HC
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Build " + report.summary.result + " with " + report.summary.totalErrors + " errors");
            Debug.Log("Built " + path + " version " + version + " (" + versionCode + "), " + report.summary.totalSize / (1024 * 1024) + " MB");
        }

        static Dictionary<string, string> ReadArguments(string[] arguments)
        {
            var values = new Dictionary<string, string>();
            for (var i = 0; i < arguments.Length - 1; i++)
                if (arguments[i].StartsWith("-", StringComparison.Ordinal) && !arguments[i + 1].StartsWith("-", StringComparison.Ordinal))
                    values[arguments[i].Substring(1)] = arguments[i + 1];
            return values;
        }
    }
}
