using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace ColadaSdk.Editor
{
    internal sealed class ColadaBuildCheck : IPreprocessBuildWithReport
    {
        private const int MinAndroidApi = 35;
        private static readonly Version MinIos = new Version(13, 0);

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            var problem = FindProblem(report.summary.platform);
            if (problem != null) throw new BuildFailedException("[Colada] " + problem);
        }

        private static string FindProblem(BuildTarget platform)
        {
            if (platform == BuildTarget.Android)
            {
                var api = (int)PlayerSettings.Android.targetSdkVersion;
                if (api != 0 && api < MinAndroidApi)
                    return "Colada needs Android API level " + MinAndroidApi + " or higher, but this project uses " + api +
                           ". Change Project Settings > Player > Android > Other Settings > Target API Level.";
            }
            if (platform == BuildTarget.iOS)
            {
                var text = PlayerSettings.iOS.targetOSVersionString;
                if (Version.TryParse(text.Contains(".") ? text : text + ".0", out var version) && version < MinIos)
                    return "Colada needs iOS " + MinIos + " or higher, but this project uses " + text +
                           ". Change Project Settings > Player > iOS > Other Settings > Target minimum iOS Version.";
            }
            return null;
        }
    }
}
