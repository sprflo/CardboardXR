using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace CardboardXR.Demos.Screen
{
    // The persistent object native code sends the address prompt's result to. It lives under Core,
    // so a prompt that closes after the Screen demo has gone doesn't message a destroyed object.
    public class ScreenBridge : MonoBehaviour
    {
        public static ScreenBridge Instance { get; private set; }

        public event Action<string> HostEntered;

        public static ScreenBridge Ensure(Transform parent)
        {
            if (Instance != null)
                return Instance;
            var host = new GameObject("ScreenNativeBridge");
            host.transform.SetParent(parent, false);
            Instance = host.AddComponent<ScreenBridge>();
            return Instance;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        [Preserve]
        public void OnScreenHostEntered(string host)
        {
            HostEntered?.Invoke(host ?? "");
        }
    }
}
