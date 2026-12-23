using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;
using UnityEngine;

namespace ProjectBootstrap
{
    // Adds what PhotoKit needs to the generated Xcode project: the photo library usage description,
    // which iOS kills the app without the moment it asks for access, and the frameworks the native
    // Photos plugin links against. IosProMotion writes the other Info.plist keys; these callbacks run
    // one after the other.
    public class IosPhotos : IPostprocessBuildWithReport
    {
        public int callbackOrder => 5;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
                return;

            var output = report.summary.outputPath;
            var plistPath = Path.Combine(output, "Info.plist");
            if (File.Exists(plistPath))
            {
                var plist = new PlistDocument();
                plist.ReadFromFile(plistPath);
                plist.root.SetString("NSPhotoLibraryUsageDescription",
                    "CardboardXR shows the photos you choose on a photo wall in your room.");
                plist.WriteToFile(plistPath);
                Debug.Log("[Photos] Added NSPhotoLibraryUsageDescription to Info.plist");
            }
            else
            {
                Debug.LogError($"[Photos] No Info.plist at {plistPath}; the Photos demo may crash when it asks for access");
            }

            var projectPath = PBXProject.GetPBXProjectPath(output);
            if (!File.Exists(projectPath))
            {
                Debug.LogError($"[Photos] No Xcode project at {projectPath}; PhotoKit frameworks are not linked");
                return;
            }

            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            AddFrameworks(project, project.GetUnityMainTargetGuid());
            var frameworkTarget = project.GetUnityFrameworkTargetGuid();
            if (!string.IsNullOrEmpty(frameworkTarget))
                AddFrameworks(project, frameworkTarget);
            project.WriteToFile(projectPath);
            Debug.Log("[Photos] Linked Photos and PhotosUI frameworks");
        }

        static void AddFrameworks(PBXProject project, string target)
        {
            if (string.IsNullOrEmpty(target))
                return;
            project.AddFrameworkToProject(target, "Photos.framework", false);
            project.AddFrameworkToProject(target, "PhotosUI.framework", false);
            project.AddFrameworkToProject(target, "UniformTypeIdentifiers.framework", false);
            project.AddFrameworkToProject(target, "ImageIO.framework", false);
        }
    }
}
