#if UNITY_IOS
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;

namespace ColadaSdk.Editor
{
    internal sealed class ColadaIosBuild : IPostprocessBuildWithReport
    {
        private const string SwiftVersion = "SWIFT_VERSION";

        public int callbackOrder => 100;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != UnityEditor.BuildTarget.iOS) return;

            var path = PBXProject.GetPBXProjectPath(report.summary.outputPath);
            var project = new PBXProject();
            project.ReadFromFile(path);

            var framework = project.GetUnityFrameworkTargetGuid();
            if (string.IsNullOrEmpty(project.GetBuildPropertyForAnyConfig(framework, SwiftVersion)))
                project.SetBuildProperty(framework, SwiftVersion, "5.0");

            project.SetBuildProperty(project.GetUnityMainTargetGuid(), "ALWAYS_EMBED_SWIFT_STANDARD_LIBRARIES", "YES");
            project.WriteToFile(path);
        }
    }
}
#endif
