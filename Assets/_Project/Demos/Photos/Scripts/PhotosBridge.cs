using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace CardboardXR.Demos.Photos
{
    // The one object native PhotoKit code sends UnitySendMessage calls to. It lives under Core, so
    // thumbnails and imports that finish after the Photos wall has closed don't try to message a
    // destroyed scene object; the demo unsubscribes from its events instead. The methods' names must
    // match the ones CardboardXRPhotos.mm sends.
    public class PhotosBridge : MonoBehaviour
    {
        public static PhotosBridge Instance { get; private set; }

        public event Action<int> AuthorizationChanged;
        public event Action<NativePhotoResult> ThumbnailReady;
        public event Action<NativePhotoResult> ImageReady;
        public event Action<NativeImportResult> FilesImported;

        public static PhotosBridge Ensure(Transform parent)
        {
            if (Instance != null)
                return Instance;
            var host = new GameObject("PhotosNativeBridge");
            host.transform.SetParent(parent, false);
            Instance = host.AddComponent<PhotosBridge>();
            return Instance;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        // PhotoKit authorization status, as PhotoAccess. [Preserve]: UnitySendMessage calls these by
        // name, so IL2CPP stripping must keep them.
        [Preserve]
        public void OnPhotoAuthorization(string status)
        {
            if (int.TryParse(status, out var value))
                AuthorizationChanged?.Invoke(value);
        }

        [Preserve]
        public void OnPhotoThumbnail(string json)
        {
            var result = Parse<NativePhotoResult>(json);
            if (result != null)
                ThumbnailReady?.Invoke(result);
        }

        [Preserve]
        public void OnPhotoImage(string json)
        {
            var result = Parse<NativePhotoResult>(json);
            if (result != null)
                ImageReady?.Invoke(result);
        }

        [Preserve]
        public void OnPhotoFilesImported(string json)
        {
            var result = Parse<NativeImportResult>(json);
            if (result != null)
                FilesImported?.Invoke(result);
        }

        static T Parse<T>(string json) where T : class
        {
            if (string.IsNullOrEmpty(json))
                return null;
            try
            {
                return JsonUtility.FromJson<T>(json);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[Photos] Bad native message {json}: {exception.Message}");
                return null;
            }
        }
    }
}
