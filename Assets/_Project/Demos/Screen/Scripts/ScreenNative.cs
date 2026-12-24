using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace CardboardXR.Demos.Screen
{
    // The one native piece PC Screen needs: an iOS alert with a text field for the PC's address, and
    // a way to open this app's Settings page (Local Network permission). The frame stream itself is
    // plain C# sockets in ScreenStreamClient.
    public static class ScreenNative
    {
        public static bool IsAvailable => Application.platform == RuntimePlatform.IPhonePlayer;

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern void CardboardXRStream_AskHost(string callbackObject, string currentHost);

        [DllImport("__Internal")]
        static extern void CardboardXRStream_OpenSettings();
#endif

        public static void AskHost(string callbackObject, string currentHost)
        {
#if UNITY_IOS && !UNITY_EDITOR
            CardboardXRStream_AskHost(callbackObject ?? "", currentHost ?? "");
#endif
        }

        public static void OpenSettings()
        {
#if UNITY_IOS && !UNITY_EDITOR
            CardboardXRStream_OpenSettings();
#endif
        }
    }
}
