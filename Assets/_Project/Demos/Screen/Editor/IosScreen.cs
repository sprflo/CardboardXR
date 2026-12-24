using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;
using UnityEngine;

namespace ProjectBootstrap
{
    // PC Screen opens a TCP socket to the PC on the local network. iOS kills the app when that
    // happens without a local-network usage description, so add it during the iOS build.
    public class IosScreen : IPostprocessBuildWithReport
    {
        public int callbackOrder => 6;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
                return;

            var plistPath = Path.Combine(report.summary.outputPath, "Info.plist");
            if (!File.Exists(plistPath))
            {
                Debug.LogError($"[Screen] No Info.plist at {plistPath}; the PC Screen feature may be denied local network access");
                return;
            }

            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetString("NSLocalNetworkUsageDescription",
                "CardboardXR connects to your PC on the local network to show its screen in the room.");
            plist.WriteToFile(plistPath);
            Debug.Log("[Screen] Added NSLocalNetworkUsageDescription to Info.plist");
        }
    }
}
