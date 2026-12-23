using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace CardboardXR.Demos.Photos
{
    // The PhotoKit side of the Photos wall. The native code is Assets/Plugins/iOS/CardboardXRPhotos.mm;
    // it lists the library, asks for access, writes JPEG thumbnails and full-sized copies to the
    // cache, and imports pictures from the Files app. Everything here is a no-op outside an iPhone.
    public enum PhotoAccess
    {
        NotDetermined = 0,
        Restricted = 1,
        Denied = 2,
        Authorized = 3,
        Limited = 4,
    }

    [Serializable]
    public class NativePhotoResult
    {
        public string id;
        public string path;
        public string error;
    }

    [Serializable]
    public class NativeImportResult
    {
        public int imported;
        public int failed;
    }

    public static class PhotosNative
    {
        public static bool IsAvailable => Application.platform == RuntimePlatform.IPhonePlayer;

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern int CardboardXRPhotos_AuthorizationStatus();

        [DllImport("__Internal")]
        static extern void CardboardXRPhotos_RequestAuthorization(string callbackObject);

        [DllImport("__Internal")]
        static extern int CardboardXRPhotos_Refresh();

        [DllImport("__Internal")]
        static extern int CardboardXRPhotos_RefreshAlbums();

        [DllImport("__Internal")]
        static extern IntPtr CardboardXRPhotos_AlbumIdentifierAt(int index);

        [DllImport("__Internal")]
        static extern IntPtr CardboardXRPhotos_AlbumTitleAt(int index);

        [DllImport("__Internal")]
        static extern int CardboardXRPhotos_AlbumPhotoCountAt(int index);

        [DllImport("__Internal")]
        static extern int CardboardXRPhotos_AlbumIsHiddenAt(int index);

        [DllImport("__Internal")]
        static extern int CardboardXRPhotos_AlbumIsSmartAt(int index);

        [DllImport("__Internal")]
        static extern int CardboardXRPhotos_SelectAlbum(string identifier);

        [DllImport("__Internal")]
        static extern int CardboardXRPhotos_AssetCount();

        [DllImport("__Internal")]
        static extern IntPtr CardboardXRPhotos_AssetIdentifier(int index);

        [DllImport("__Internal")]
        static extern void CardboardXRPhotos_RequestThumbnail(string identifier, int maxDimension, string callbackObject);

        [DllImport("__Internal")]
        static extern void CardboardXRPhotos_RequestImage(string identifier, int maxDimension, string callbackObject);

        [DllImport("__Internal")]
        static extern void CardboardXRPhotos_OpenFilePicker(string callbackObject);

        [DllImport("__Internal")]
        static extern void CardboardXRPhotos_PresentLimitedPicker();

        [DllImport("__Internal")]
        static extern void CardboardXRPhotos_OpenSettings();
#endif

        // The PhotosBridge object that native messages are sent to.
        public static PhotoAccess AuthorizationStatus()
        {
#if UNITY_IOS && !UNITY_EDITOR
            return (PhotoAccess)CardboardXRPhotos_AuthorizationStatus();
#else
            return PhotoAccess.NotDetermined;
#endif
        }

        public static void RequestAuthorization(string callbackObject)
        {
#if UNITY_IOS && !UNITY_EDITOR
            CardboardXRPhotos_RequestAuthorization(callbackObject);
#endif
        }

        // Re-read the library. Returns how many pictures are now in the list.
        public static int Refresh()
        {
#if UNITY_IOS && !UNITY_EDITOR
            return CardboardXRPhotos_Refresh();
#else
            return 0;
#endif
        }

        // Re-read the album list: the hidden smart album, the other smart albums with pictures,
        // and the user/synced/shared albums with pictures. Returns how many albums are listed.
        public static int RefreshAlbums()
        {
#if UNITY_IOS && !UNITY_EDITOR
            return CardboardXRPhotos_RefreshAlbums();
#else
            return 0;
#endif
        }

        public static int AlbumPhotoCountAt(int index)
        {
#if UNITY_IOS && !UNITY_EDITOR
            return CardboardXRPhotos_AlbumPhotoCountAt(index);
#else
            return 0;
#endif
        }

        public static bool AlbumIsHiddenAt(int index)
        {
#if UNITY_IOS && !UNITY_EDITOR
            return CardboardXRPhotos_AlbumIsHiddenAt(index) != 0;
#else
            return false;
#endif
        }

        public static bool AlbumIsSmartAt(int index)
        {
#if UNITY_IOS && !UNITY_EDITOR
            return CardboardXRPhotos_AlbumIsSmartAt(index) != 0;
#else
            return false;
#endif
        }

        public static string AlbumIdentifierAt(int index)
        {
#if UNITY_IOS && !UNITY_EDITOR
            var pointer = CardboardXRPhotos_AlbumIdentifierAt(index);
            if (pointer == IntPtr.Zero)
                return "";
            return Marshal.PtrToStringAnsi(pointer) ?? "";
#else
            return "";
#endif
        }

        public static string AlbumTitleAt(int index)
        {
#if UNITY_IOS && !UNITY_EDITOR
            var pointer = CardboardXRPhotos_AlbumTitleAt(index);
            if (pointer == IntPtr.Zero)
                return "";
            return Marshal.PtrToStringAnsi(pointer) ?? "";
#else
            return "";
#endif
        }

        // Set the photo list (the AssetCount/AssetIdentifier functions) to one album's pictures.
        // The Hidden album is requested with includeHiddenAssets by the native code.
        public static int SelectAlbum(string identifier)
        {
#if UNITY_IOS && !UNITY_EDITOR
            return CardboardXRPhotos_SelectAlbum(identifier ?? "");
#else
            return 0;
#endif
        }

        public static int AssetCount()
        {
#if UNITY_IOS && !UNITY_EDITOR
            return CardboardXRPhotos_AssetCount();
#else
            return 0;
#endif
        }

        public static string AssetIdentifier(int index)
        {
#if UNITY_IOS && !UNITY_EDITOR
            var pointer = CardboardXRPhotos_AssetIdentifier(index);
            if (pointer == IntPtr.Zero)
                return "";
            return Marshal.PtrToStringAnsi(pointer) ?? "";
#else
            return "";
#endif
        }

        public static void RequestThumbnail(string identifier, int maxDimension, string callbackObject)
        {
#if UNITY_IOS && !UNITY_EDITOR
            CardboardXRPhotos_RequestThumbnail(identifier, maxDimension, callbackObject);
#endif
        }

        public static void RequestImage(string identifier, int maxDimension, string callbackObject)
        {
#if UNITY_IOS && !UNITY_EDITOR
            CardboardXRPhotos_RequestImage(identifier, maxDimension, callbackObject);
#endif
        }

        public static void OpenFilePicker(string callbackObject)
        {
#if UNITY_IOS && !UNITY_EDITOR
            CardboardXRPhotos_OpenFilePicker(callbackObject);
#endif
        }

        public static void PresentLimitedPicker()
        {
#if UNITY_IOS && !UNITY_EDITOR
            CardboardXRPhotos_PresentLimitedPicker();
#endif
        }

        public static void OpenSettings()
        {
#if UNITY_IOS && !UNITY_EDITOR
            CardboardXRPhotos_OpenSettings();
#endif
        }
    }
}
