using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos.Photos
{
    // Photos: the phone's photo library and pictures imported from Files, as a wall in the room.
    // The wall is placed once in front of the user and stays in the room, so walking closer (6DoF)
    // is how you look at a picture. The gaze picks a tile or a control and a pinch clicks it; because
    // the wall is 6DoF, that pinch comes from hand tracking (DemoRequirements.Hands), while a screen
    // tap works as it does everywhere else. The Library tab browses every visible image PhotoKit
    // returns, the Albums tab browses the Hidden smart album and the other smart and user albums,
    // and Files shows pictures imported from the Files app through a document picker; those live in
    // Application.persistentDataPath/Photos, which is the app's Documents/Photos folder. Opening a
    // picture asks PhotoKit for a larger copy.
    //
    // The Hidden album is an iOS privacy boundary: while the Photos "Use Face ID" lock is on (the
    // default) PhotoKit returns no hidden assets, even with includeHiddenAssets. The wall still
    // lists Hidden and tells the user how to unlock it. Logs [Photos].
    public class PhotosDemo : Demo
    {
        const int k_PhotosSource = 0;
        const int k_AlbumsSource = 1;
        const int k_FilesSource = 2;
        const int k_PageSize = PhotosRules.k_PageSize;
        const int k_AlbumPageSize = PhotosRules.k_AlbumPageSize;
        const int k_Columns = 4;
        const int k_Rows = 3;
        const float k_TileWidth = 180f;
        const float k_TileHeight = 128f;
        const float k_TileGap = 12f;
        const float k_GridCenterY = -20f;
        const float k_AlbumCenterY = -20f;
        const float k_AlbumRowHeight = 64f;
        const float k_AlbumRowGap = 8f;
        const float k_PanelDistance = 1.9f;
        const float k_PanelPitch = -3f;
        const int k_ThumbnailPixels = PhotosRules.k_ThumbnailPixels;
        const int k_FullImagePixels = PhotosRules.k_FullImagePixels;
        static readonly Vector2 k_PanelSize = new Vector2(820f, 700f);
        static readonly Vector2 k_TileImageArea = new Vector2(k_TileWidth - 6f, k_TileHeight - 6f);
        static readonly Vector2 k_FullStageSize = new Vector2(760f, 540f);
        static readonly Vector2 k_FullImageArea = new Vector2(740f, 512f);

        class AlbumEntry
        {
            public string Id;
            public string Title;
            public int Count;
            public bool Hidden;
            public bool Smart;
        }

        class Tile
        {
            public RectTransform Root;
            public RawImage Photo;
            public TMP_Text Placeholder;
        }

        class AlbumRow
        {
            public M3Button Item;
            public TMP_Text Supporting;
            public TMP_Text Icon;
        }

        CoreServices m_Core;
        PhotosBridge m_Bridge;
        RectTransform m_Panel;
        RectTransform m_Header;
        RectTransform m_GridPage;
        RectTransform m_AlbumsPage;
        RectTransform m_PermissionGroup;
        RectTransform m_FullPage;
        TMP_Text m_Title;
        TMP_Text m_Status;
        M3Button m_RefreshButton;
        M3Button m_BackToAlbums;
        M3Button[] m_Tabs;
        Tile[] m_Tiles;
        AlbumRow[] m_AlbumRows;
        TMP_Text m_EmptyMessage;
        TMP_Text m_AlbumEmptyMessage;
        M3Button m_PreviousPage;
        M3Button m_NextPage;
        M3Button m_ImportButton;
        M3Button m_ManageButton;
        M3Button m_AlbumPreviousPage;
        M3Button m_AlbumNextPage;
        M3Button m_AlbumManageButton;
        TMP_Text m_PageLabel;
        TMP_Text m_AlbumPageLabel;
        TMP_Text m_PermissionMessage;
        M3Button m_OpenSettingsButton;
        M3Button m_TryAgainButton;
        M3Button m_FullBack;
        TMP_Text m_FullCounter;
        RawImage m_FullImage;
        Texture2D m_FullTexture;
        TMP_Text m_FullStatus;
        M3Button m_FullPrevious;
        M3Button m_FullNext;

        readonly string[] m_PageIds = new string[k_PageSize];
        readonly Dictionary<string, Texture2D> m_ThumbTextures = new Dictionary<string, Texture2D>();
        readonly List<string> m_FileItems = new List<string>();
        readonly List<AlbumEntry> m_AlbumItems = new List<AlbumEntry>();
        int m_Source;
        int m_Page;
        int m_AlbumPage;
        int m_AlbumCount;
        int m_Auth = (int)PhotoAccess.NotDetermined;
        string m_FullId;
        int m_CurrentIndex = -1;
        bool m_FullOpen;
        bool m_AlbumOpen;
        string m_SelectedAlbumId;
        string m_SelectedAlbumTitle;
        bool m_SelectedAlbumHidden;
        bool m_Ready;
        int m_PageGeneration;

        string FilesFolder => Path.Combine(Application.persistentDataPath, PhotosRules.k_FilesFolderName);
        string BridgeName => m_Bridge != null ? m_Bridge.gameObject.name : "";
        bool IsFilesMode => m_Source == k_FilesSource;
        bool IsAlbumListMode => m_Source == k_AlbumsSource && !m_AlbumOpen;
        bool IsNativePhotoMode => !IsFilesMode && !IsAlbumListMode;
        bool CanReadPhotos => PhotosNative.IsAvailable &&
                              (m_Auth == (int)PhotoAccess.Authorized || m_Auth == (int)PhotoAccess.Limited);
        int PhotoCount => IsFilesMode ? m_FileItems.Count : m_AlbumCount;

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            // This demo doesn't place objects on surfaces.
            core.Placer.ObjectPrefab = null;

            m_Bridge = PhotosBridge.Ensure(core.Demos.transform);
            m_Bridge.AuthorizationChanged += OnAuthorizationChanged;
            m_Bridge.ThumbnailReady += OnThumbnailReady;
            m_Bridge.ImageReady += OnImageReady;
            m_Bridge.FilesImported += OnFilesImported;

            m_Source = k_PhotosSource;
            m_Page = 0;
            m_AlbumPage = 0;
            m_CurrentIndex = -1;
            m_FullOpen = false;
            m_AlbumOpen = false;
            m_AlbumCount = 0;
            m_SelectedAlbumId = "";
            m_SelectedAlbumTitle = "";
            m_SelectedAlbumHidden = false;
            m_AlbumItems.Clear();
            m_FileItems.Clear();
            m_Auth = (int)PhotosNative.AuthorizationStatus();
            m_Ready = true;

            BuildPanel();
            PlacePanel();
            UpdateVisibility();
            UpdateChrome();

            if (!PhotosNative.IsAvailable)
            {
                Debug.Log("[Photos] Ready; the photo library needs an iPhone, the Files tab can show the Photos folder");
                return;
            }

            if (CanReadPhotos)
                RefreshAllPhotos();
            else
                RequestPhotoAccess();
            Debug.Log($"[Photos] Ready, photo access {(PhotoAccess)m_Auth}");
        }

        public override void OnDemoExit(CoreServices core)
        {
            m_Ready = false;
            DetachBridge();
            ClearPageTextures();
            ClearFullTexture();
            if (m_Panel != null)
                Destroy(m_Panel.gameObject);
            m_Panel = null;
            m_Header = null;
            m_GridPage = null;
            m_AlbumsPage = null;
            m_PermissionGroup = null;
            m_FullPage = null;
            m_FullImage = null;
            m_FullStatus = null;
            m_Tiles = null;
            m_AlbumRows = null;
            m_Title = null;
            m_BackToAlbums = null;
            m_PageLabel = null;
            m_AlbumPageLabel = null;
            m_Status = null;
            m_EmptyMessage = null;
            m_AlbumEmptyMessage = null;
            m_PermissionMessage = null;
            m_FullCounter = null;
            m_AlbumItems.Clear();
            m_AlbumOpen = false;
            m_FullOpen = false;
            m_Core = null;
            Debug.Log("[Photos] Leaving");
        }

        void OnDestroy()
        {
            if (m_Bridge != null)
            {
                DetachBridge();
                ClearPageTextures();
                ClearFullTexture();
            }
        }

        void DetachBridge()
        {
            if (m_Bridge == null)
                return;
            m_Bridge.AuthorizationChanged -= OnAuthorizationChanged;
            m_Bridge.ThumbnailReady -= OnThumbnailReady;
            m_Bridge.ImageReady -= OnImageReady;
            m_Bridge.FilesImported -= OnFilesImported;
            m_Bridge = null;
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus || !m_Ready || !PhotosNative.IsAvailable || m_Bridge == null)
                return;
            var status = (int)PhotosNative.AuthorizationStatus();
            if (status != m_Auth)
                OnAuthorizationChanged(status);
        }

        void BuildPanel()
        {
            m_Panel = WorldUi.Panel("Photos Panel", m_Core.Boundary.transform, k_PanelSize, k_PanelDistance);

            // The header stays up in the Library, Albums and Files pages, and while access is being asked for.
            m_Header = WorldUi.CreateGroup("Header", m_Panel);
            m_Title = M3.Text("Title", m_Header, "Photos", M3Theme.Type.TitleLarge, new Vector2(0f, 306f),
                new Vector2(400f, 32f));
            m_BackToAlbums = M3.IconButton("Back to albums", m_Header, "arrow_back", M3Button.Variant.Text,
                new Vector2(-366f, 306f), BackToAlbums);
            m_RefreshButton = M3.IconButton("Refresh", m_Header, "refresh", M3Button.Variant.Text, new Vector2(366f, 306f),
                RefreshCurrent);
            m_Status = M3.Text("Status", m_Header, "", M3Theme.Type.BodyMedium, new Vector2(0f, 272f),
                new Vector2(740f, 22f), M3Theme.OnSurfaceVariant);
            m_Tabs = M3.Segments("Sources", m_Header, new[] { "Library", "Albums", "Files" }, new Vector2(0f, 228f),
                140f, OnSourcePicked);

            m_GridPage = WorldUi.CreateGroup("Grid", m_Panel);
            m_EmptyMessage = M3.Text("Empty", m_GridPage, "", M3Theme.Type.BodyLarge, new Vector2(0f, -20f),
                new Vector2(700f, 300f), M3Theme.OnSurfaceVariant);

            m_Tiles = new Tile[k_PageSize];
            for (var i = 0; i < k_PageSize; i++)
                m_Tiles[i] = MakeTile(i);

            m_PreviousPage = M3.IconButton("Previous page", m_GridPage, "chevron_left", M3Button.Variant.Tonal,
                new Vector2(-210f, -310f), () => Page(-1));
            m_PageLabel = M3.Text("Page", m_GridPage, "", M3Theme.Type.BodyMedium, new Vector2(-130f, -310f),
                new Vector2(100f, 24f), M3Theme.OnSurfaceVariant);
            m_NextPage = M3.IconButton("Next page", m_GridPage, "chevron_right", M3Button.Variant.Tonal,
                new Vector2(-50f, -310f), () => Page(1));

            m_ImportButton = M3.Button("Import", m_GridPage, "Import", M3Button.Variant.Tonal,
                new Vector2(250f, -310f), ImportFromFiles, "add_photo_alternate", 200f);
            m_ManageButton = M3.Button("Manage access", m_GridPage, "Manage access", M3Button.Variant.Outlined,
                new Vector2(250f, -310f), ManageAccess, "photo_album", 220f);

            // The Albums tab: a page of five rows; spotting an album opens its pictures in the grid.
            m_AlbumsPage = WorldUi.CreateGroup("Albums", m_Panel);
            m_AlbumEmptyMessage = M3.Text("Empty", m_AlbumsPage, "", M3Theme.Type.BodyLarge, new Vector2(0f, -20f),
                new Vector2(700f, 300f), M3Theme.OnSurfaceVariant);
            m_AlbumRows = new AlbumRow[k_AlbumPageSize];
            for (var i = 0; i < k_AlbumPageSize; i++)
                m_AlbumRows[i] = MakeAlbumRow(i);

            m_AlbumPreviousPage = M3.IconButton("Previous albums", m_AlbumsPage, "chevron_left", M3Button.Variant.Tonal,
                new Vector2(-210f, -310f), () => AlbumPage(-1));
            m_AlbumPageLabel = M3.Text("Album page", m_AlbumsPage, "", M3Theme.Type.BodyMedium,
                new Vector2(-130f, -310f), new Vector2(100f, 24f), M3Theme.OnSurfaceVariant);
            m_AlbumNextPage = M3.IconButton("Next albums", m_AlbumsPage, "chevron_right", M3Button.Variant.Tonal,
                new Vector2(-50f, -310f), () => AlbumPage(1));
            m_AlbumManageButton = M3.Button("Album manage access", m_AlbumsPage, "Manage access",
                M3Button.Variant.Outlined, new Vector2(250f, -310f), ManageAccess, "photo_album", 220f);

            // Shown in the grid's/albums' place when the library can't be read: no permission, or not an iPhone.
            m_PermissionGroup = WorldUi.CreateGroup("Permission", m_Panel);
            m_PermissionMessage = M3.Text("Message", m_PermissionGroup, "", M3Theme.Type.BodyLarge, new Vector2(0f, -20f),
                new Vector2(700f, 280f), M3Theme.OnSurfaceVariant);
            m_OpenSettingsButton = M3.Button("Open Settings", m_PermissionGroup, "Open Settings", M3Button.Variant.Filled,
                new Vector2(-110f, -160f), OpenSettings, null, 190f);
            m_TryAgainButton = M3.Button("Try Again", m_PermissionGroup, "Try Again", M3Button.Variant.Tonal,
                new Vector2(110f, -160f), RequestPhotoAccess, null, 170f);

            // One picture, large, with its place in the list.
            m_FullPage = WorldUi.CreateGroup("Full", m_Panel);
            m_FullBack = M3.Button("Back", m_FullPage, "Back", M3Button.Variant.Tonal, new Vector2(-320f, 306f),
                BackToGrid, "arrow_back", 150f);
            m_FullCounter = M3.Text("Counter", m_FullPage, "", M3Theme.Type.TitleMedium, new Vector2(0f, 306f),
                new Vector2(400f, 24f));
            M3.Surface("Stage", m_FullPage, new Vector2(0f, 0f), k_FullStageSize, M3Theme.SurfaceContainerHigh,
                M3Theme.k_ShapeLarge, false);
            var imageObject = new GameObject("Photo", typeof(RectTransform));
            var imageRect = (RectTransform)imageObject.transform;
            imageRect.SetParent(m_FullPage, false);
            imageRect.anchoredPosition = Vector2.zero;
            imageRect.sizeDelta = Vector2.zero;
            m_FullImage = imageObject.AddComponent<RawImage>();
            m_FullImage.raycastTarget = false;
            m_FullImage.color = new Color(1f, 1f, 1f, 0f);
            m_FullStatus = M3.Text("Full Status", m_FullPage, "", M3Theme.Type.BodyLarge, new Vector2(0f, 0f),
                new Vector2(700f, 100f), M3Theme.OnSurfaceVariant);
            m_FullPrevious = M3.IconButton("Previous photo", m_FullPage, "chevron_left", M3Button.Variant.Tonal,
                new Vector2(-80f, -310f), () => StepFull(-1));
            m_FullNext = M3.IconButton("Next photo", m_FullPage, "chevron_right", M3Button.Variant.Tonal,
                new Vector2(80f, -310f), () => StepFull(1));
        }

        void PlacePanel()
        {
            WorldUi.PlaceInFront(m_Panel, m_Core.Head, k_PanelDistance, k_PanelPitch);
        }

        Tile MakeTile(int slot)
        {
            var root = new GameObject($"Photo {slot + 1}", typeof(RectTransform));
            var rect = (RectTransform)root.transform;
            rect.SetParent(m_GridPage, false);
            rect.anchoredPosition = TilePosition(slot);
            rect.sizeDelta = new Vector2(k_TileWidth, k_TileHeight);

            var background = root.AddComponent<Image>();
            background.color = M3Theme.SurfaceContainerHigh;
            background.raycastTarget = true;
            M3Shapes.Apply(background, M3Theme.k_ShapeCard);

            var button = root.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = background;

            var placeholder = M3.Icon("Placeholder", rect, "photo", 40f, Vector2.zero, M3Theme.OutlineVariant);

            var imageObject = new GameObject("Photo", typeof(RectTransform));
            var imageRect = (RectTransform)imageObject.transform;
            imageRect.SetParent(rect, false);
            imageRect.anchoredPosition = Vector2.zero;
            imageRect.sizeDelta = Vector2.zero;
            var photo = imageObject.AddComponent<RawImage>();
            photo.raycastTarget = false;
            photo.color = new Color(1f, 1f, 1f, 0f);

            var stateImage = M3.Surface("State Layer", rect, Vector2.zero, new Vector2(k_TileWidth, k_TileHeight),
                Color.clear, M3Theme.k_ShapeCard, false);
            var state = root.AddComponent<M3StateLayer>();
            state.Initialize(stateImage, button, M3Theme.OnSurface);

            var slotIndex = slot;
            button.onClick.AddListener(() => OnTileClicked(slotIndex));

            return new Tile { Root = rect, Photo = photo, Placeholder = placeholder };
        }

        static Vector2 TilePosition(int slot)
        {
            var column = slot % k_Columns;
            var row = slot / k_Columns;
            var x = (column - (k_Columns - 1) * 0.5f) * (k_TileWidth + k_TileGap);
            var y = k_GridCenterY + ((k_Rows - 1) * 0.5f - row) * (k_TileHeight + k_TileGap);
            return new Vector2(x, y);
        }

        AlbumRow MakeAlbumRow(int slot)
        {
            var (item, supporting) = M3.ListItem($"Album {slot + 1}", m_AlbumsPage, "photo_album",
                AlbumRowPosition(slot), 700f, () => OnAlbumClicked(slot));
            var icon = item.transform.Find("Icon")?.GetComponent<TMP_Text>();
            return new AlbumRow { Item = item, Supporting = supporting, Icon = icon };
        }

        static Vector2 AlbumRowPosition(int slot)
        {
            var y = k_AlbumCenterY + ((k_AlbumPageSize - 1) * 0.5f - slot) * (k_AlbumRowHeight + k_AlbumRowGap);
            return new Vector2(0f, y);
        }

        void UpdateVisibility()
        {
            if (m_Panel == null)
                return;

            if (m_FullOpen)
            {
                m_Header.gameObject.SetActive(false);
                m_GridPage.gameObject.SetActive(false);
                m_AlbumsPage.gameObject.SetActive(false);
                m_PermissionGroup.gameObject.SetActive(false);
                m_FullPage.gameObject.SetActive(true);
                return;
            }

            m_Header.gameObject.SetActive(true);
            m_FullPage.gameObject.SetActive(false);

            if (m_Source == k_FilesSource)
            {
                m_GridPage.gameObject.SetActive(true);
                m_AlbumsPage.gameObject.SetActive(false);
                m_PermissionGroup.gameObject.SetActive(false);
                return;
            }

            if (!PhotosNative.IsAvailable)
            {
                m_GridPage.gameObject.SetActive(false);
                m_AlbumsPage.gameObject.SetActive(false);
                ShowPermission("The photo library needs an iPhone.\nPictures in the app's Photos folder still show under Files.", false, false);
                return;
            }

            if (CanReadPhotos)
            {
                m_GridPage.gameObject.SetActive(!IsAlbumListMode);
                m_AlbumsPage.gameObject.SetActive(IsAlbumListMode);
                m_PermissionGroup.gameObject.SetActive(false);
                return;
            }

            m_GridPage.gameObject.SetActive(false);
            m_AlbumsPage.gameObject.SetActive(false);
            if (m_Auth == (int)PhotoAccess.NotDetermined)
                ShowPermission("Allow photo access to put your library on the wall.\nChoose \"Allow Full Access\" to see every photo.", false, true);
            else
                ShowPermission("Photo access is off.\nOpen Settings -> CardboardXR -> Photos and allow access.", true, true);
        }

        void ShowPermission(string message, bool canOpenSettings, bool canTryAgain)
        {
            m_GridPage.gameObject.SetActive(false);
            m_AlbumsPage.gameObject.SetActive(false);
            m_PermissionGroup.gameObject.SetActive(true);
            m_PermissionMessage.text = message;
            m_OpenSettingsButton.gameObject.SetActive(canOpenSettings);
            m_TryAgainButton.gameObject.SetActive(canTryAgain);
        }

        void UpdateChrome()
        {
            if (m_Panel == null)
                return;

            var files = IsFilesMode;
            var albumsList = IsAlbumListMode;
            var albumCount = m_AlbumItems.Count;

            if (files)
            {
                m_Title.text = "Files";
                m_Status.text = CountText(m_FileItems.Count, "file", "files");
                UpdatePhotoPageChrome(m_FileItems.Count);
            }
            else if (albumsList)
            {
                m_Title.text = "Albums";
                if (!PhotosNative.IsAvailable)
                    m_Status.text = "Photo library needs an iPhone";
                else if (m_Auth == (int)PhotoAccess.NotDetermined)
                    m_Status.text = "Waiting for photo access...";
                else if (m_Auth == (int)PhotoAccess.Denied || m_Auth == (int)PhotoAccess.Restricted)
                    m_Status.text = "Photo access is off";
                else
                    m_Status.text = CountText(albumCount, "album", "albums") +
                                    (m_Auth == (int)PhotoAccess.Limited ? " - Limited access" : "");
                UpdateAlbumPageChrome(albumCount);
            }
            else
            {
                var count = m_AlbumCount;
                m_Title.text = m_Source == k_AlbumsSource && m_AlbumOpen
                    ? (string.IsNullOrEmpty(m_SelectedAlbumTitle) ? "Album" : m_SelectedAlbumTitle)
                    : "Photos";
                if (!PhotosNative.IsAvailable)
                    m_Status.text = "Photo library needs an iPhone";
                else if (m_Auth == (int)PhotoAccess.NotDetermined)
                    m_Status.text = "Waiting for photo access...";
                else if (m_Auth == (int)PhotoAccess.Denied || m_Auth == (int)PhotoAccess.Restricted)
                    m_Status.text = "Photo access is off";
                else
                    m_Status.text = CountText(count, "photo", "photos") +
                                    (m_Auth == (int)PhotoAccess.Limited ? " - Limited access" : "");
                UpdatePhotoPageChrome(count);
            }

            m_ImportButton.gameObject.SetActive(files && PhotosNative.IsAvailable);
            m_ManageButton.gameObject.SetActive(!files && !albumsList && PhotosNative.IsAvailable &&
                                                m_Auth == (int)PhotoAccess.Limited);
            m_AlbumManageButton.gameObject.SetActive(albumsList && PhotosNative.IsAvailable &&
                                                     m_Auth == (int)PhotoAccess.Limited);
            m_BackToAlbums.gameObject.SetActive(m_Source == k_AlbumsSource && m_AlbumOpen);
            for (var i = 0; i < m_Tabs.Length; i++)
                m_Tabs[i].Selected = i == m_Source;
        }

        void UpdatePhotoPageChrome(int count)
        {
            m_Page = PhotosRules.ClampPage(m_Page, count);
            var pages = PhotosRules.PageCount(count);
            m_PageLabel.text = $"{m_Page + 1} of {pages}";
            m_PreviousPage.Interactable = m_Page > 0;
            m_NextPage.Interactable = m_Page < pages - 1;
        }

        void UpdateAlbumPageChrome(int count)
        {
            m_AlbumPage = PhotosRules.ClampPage(m_AlbumPage, count, k_AlbumPageSize);
            var pages = PhotosRules.PageCount(count, k_AlbumPageSize);
            m_AlbumPageLabel.text = $"{m_AlbumPage + 1} of {pages}";
            m_AlbumPreviousPage.Interactable = m_AlbumPage > 0;
            m_AlbumNextPage.Interactable = m_AlbumPage < pages - 1;
        }

        static string CountText(int count, string singular, string plural) =>
            $"{count} {(count == 1 ? singular : plural)}";

        void RequestPhotoAccess()
        {
            if (!PhotosNative.IsAvailable || m_Bridge == null)
                return;
            Debug.Log("[Photos] Asking for photo access");
            PhotosNative.RequestAuthorization(BridgeName);
        }

        void RefreshCurrent()
        {
            if (IsFilesMode)
            {
                RefreshFiles();
                UpdateVisibility();
                PopulatePage();
                Debug.Log($"[Photos] Files refreshed: {m_FileItems.Count} pictures");
                return;
            }

            if (!PhotosNative.IsAvailable)
            {
                UpdateVisibility();
                UpdateChrome();
                return;
            }

            if (!CanReadPhotos)
            {
                RequestPhotoAccess();
                return;
            }

            if (m_Source == k_AlbumsSource)
            {
                RefreshAlbumList();
                if (m_AlbumOpen && !string.IsNullOrEmpty(m_SelectedAlbumId))
                    m_AlbumCount = PhotosNative.SelectAlbum(m_SelectedAlbumId);
                else if (!m_AlbumOpen)
                    m_AlbumCount = 0;

                UpdateVisibility();
                if (m_AlbumOpen)
                    PopulatePage();
                else
                    PopulateAlbumsPage();
                UpdateChrome();
                Debug.Log($"[Photos] Albums refreshed: {m_AlbumItems.Count} albums");
                return;
            }

            m_AlbumCount = PhotosNative.Refresh();
            UpdateVisibility();
            PopulatePage();
            UpdateChrome();
            Debug.Log($"[Photos] Library has {m_AlbumCount} photos");
        }

        void RefreshAllPhotos()
        {
            if (!PhotosNative.IsAvailable)
                return;
            m_AlbumCount = PhotosNative.Refresh();
            UpdateVisibility();
            if (m_Source == k_PhotosSource)
                PopulatePage();
            else
                UpdateChrome();
            Debug.Log($"[Photos] Library has {m_AlbumCount} photos");
        }

        void RefreshAlbumList()
        {
            m_AlbumItems.Clear();
            if (!PhotosNative.IsAvailable)
                return;

            var count = PhotosNative.RefreshAlbums();
            for (var i = 0; i < count; i++)
            {
                var id = PhotosNative.AlbumIdentifierAt(i);
                if (string.IsNullOrEmpty(id))
                    continue;
                m_AlbumItems.Add(new AlbumEntry
                {
                    Id = id,
                    Title = PhotosNative.AlbumTitleAt(i),
                    Count = PhotosNative.AlbumPhotoCountAt(i),
                    Hidden = PhotosNative.AlbumIsHiddenAt(i),
                    Smart = PhotosNative.AlbumIsSmartAt(i),
                });
            }
            m_AlbumPage = PhotosRules.ClampPage(m_AlbumPage, m_AlbumItems.Count, k_AlbumPageSize);
            Debug.Log($"[Photos] Album list has {m_AlbumItems.Count} albums");
        }

        void OnAuthorizationChanged(int status)
        {
            m_Auth = status;
            if (CanReadPhotos && m_Source != k_FilesSource)
            {
                if (m_Source == k_AlbumsSource)
                {
                    RefreshAlbumList();
                    if (m_AlbumOpen && !string.IsNullOrEmpty(m_SelectedAlbumId))
                        m_AlbumCount = PhotosNative.SelectAlbum(m_SelectedAlbumId);
                    else
                        m_AlbumCount = 0;
                }
                else
                {
                    m_AlbumCount = PhotosNative.Refresh();
                }
            }
            else if (!CanReadPhotos)
            {
                m_AlbumCount = 0;
            }
            Debug.Log($"[Photos] Photo access {(PhotoAccess)status}; {m_AlbumCount} photos");

            UpdateVisibility();
            if (IsAlbumListMode)
                PopulateAlbumsPage();
            else
                PopulatePage();
            UpdateChrome();
        }

        void OnSourcePicked(int index)
        {
            if (m_FullOpen)
                return;
            if (index == m_Source)
            {
                if (m_Source == k_AlbumsSource && m_AlbumOpen)
                    BackToAlbums();
                return;
            }

            m_Source = index;
            m_AlbumOpen = false;
            m_Page = 0;
            if (m_Source == k_FilesSource)
                RefreshFiles();
            else if (CanReadPhotos)
            {
                if (m_Source == k_AlbumsSource)
                    RefreshAlbumList();
                else
                    m_AlbumCount = PhotosNative.Refresh();
            }
            UpdateVisibility();
            if (m_Source == k_AlbumsSource)
                PopulateAlbumsPage();
            else
                PopulatePage();
            UpdateChrome();
            Debug.Log($"[Photos] Source: {SourceName}");
        }

        string SourceName
        {
            get
            {
                if (m_Source == k_FilesSource)
                    return "Files";
                if (m_Source == k_AlbumsSource)
                    return m_AlbumOpen
                        ? (string.IsNullOrEmpty(m_SelectedAlbumTitle) ? "Album" : m_SelectedAlbumTitle)
                        : "Albums";
                return "Photos";
            }
        }

        void RefreshFiles()
        {
            m_FileItems.Clear();
            var folder = FilesFolder;
            try
            {
                Directory.CreateDirectory(folder);
                var paths = new List<string>();
                foreach (var path in Directory.GetFiles(folder, "*", SearchOption.TopDirectoryOnly))
                {
                    var name = Path.GetFileName(path);
                    if (string.IsNullOrEmpty(name) || name.StartsWith(".") || !PhotosRules.IsSupportedImageFile(name))
                        continue;
                    paths.Add(path);
                }
                paths.Sort((a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
                m_FileItems.AddRange(paths);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[Photos] Couldn't read {folder}: {exception.Message}");
            }
        }

        void PopulatePage()
        {
            if (m_Panel == null)
                return;

            ClearPageTextures();
            if (m_FullOpen)
                return;

            if (IsAlbumListMode)
            {
                UpdateChrome();
                return;
            }

            var count = PhotoCount;
            m_Page = PhotosRules.ClampPage(m_Page, count);

            if (IsNativePhotoMode && !CanReadPhotos)
            {
                UpdateChrome();
                return;
            }

            m_EmptyMessage.gameObject.SetActive(count == 0);
            if (count == 0)
            {
                if (IsFilesMode)
                    m_EmptyMessage.text = "No pictures yet.\nPinch Import to bring them in from the Files app.";
                else if (m_Source == k_AlbumsSource && m_AlbumOpen && m_SelectedAlbumHidden)
                    m_EmptyMessage.text =
                        "No hidden photos are visible.\nIf you use the Hidden album, turn off Use Face ID for Photos in Settings and allow full photo access, then tap Refresh.";
                else if (m_Source == k_AlbumsSource && m_AlbumOpen)
                    m_EmptyMessage.text = "No photos in this album.";
                else
                    m_EmptyMessage.text = "No photos in your library yet.";
            }

            var start = PhotosRules.PageStart(m_Page);
            var end = PhotosRules.PageEnd(m_Page, count);
            for (var slot = 0; slot < k_PageSize; slot++)
            {
                var tile = m_Tiles[slot];
                var index = start + slot;
                if (index >= end)
                {
                    tile.Root.gameObject.SetActive(false);
                    continue;
                }

                var id = IsFilesMode ? m_FileItems[index] : PhotosNative.AssetIdentifier(index);
                if (string.IsNullOrEmpty(id))
                {
                    tile.Root.gameObject.SetActive(false);
                    continue;
                }

                tile.Root.gameObject.SetActive(true);
                m_PageIds[slot] = id;
                if (IsNativePhotoMode)
                    PhotosNative.RequestThumbnail(id, k_ThumbnailPixels, BridgeName);
            }

            if (IsFilesMode)
                StartCoroutine(LoadFileThumbnails(m_PageGeneration));

            UpdateChrome();
        }

        IEnumerator LoadFileThumbnails(int generation)
        {
            for (var slot = 0; slot < k_PageSize; slot++)
            {
                if (generation != m_PageGeneration || m_Source != k_FilesSource)
                    yield break;

                var id = m_PageIds[slot];
                if (string.IsNullOrEmpty(id))
                    continue;

                var texture = LoadTexture(ThumbnailPathFor(id));
                if (generation != m_PageGeneration || m_Source != k_FilesSource)
                {
                    if (texture != null)
                        Destroy(texture);
                    yield break;
                }
                if (texture == null)
                    continue;
                if (m_ThumbTextures.ContainsKey(id))
                {
                    Destroy(texture);
                    continue;
                }

                m_ThumbTextures[id] = texture;
                ApplyTileTexture(m_Tiles[slot], texture);
                yield return null;
            }
        }

        string ThumbnailPathFor(string path)
        {
            var name = Path.GetFileName(path);
            var thumb = Path.Combine(FilesFolder, ".thumbs", PhotosRules.ThumbName(name));
            return File.Exists(thumb) ? thumb : path;
        }

        void Page(int step)
        {
            if (m_FullOpen)
                return;
            m_Page = PhotosRules.ClampPage(m_Page + step, PhotoCount);
            PopulatePage();
            Debug.Log($"[Photos] Page {m_Page + 1} of {PhotosRules.PageCount(PhotoCount)} in {SourceName}");
        }

        void AlbumPage(int step)
        {
            if (m_FullOpen)
                return;
            m_AlbumPage = PhotosRules.ClampPage(m_AlbumPage + step, m_AlbumItems.Count, k_AlbumPageSize);
            PopulateAlbumsPage();
            Debug.Log($"[Photos] Album page {m_AlbumPage + 1} of {PhotosRules.PageCount(m_AlbumItems.Count, k_AlbumPageSize)}");
        }

        void PopulateAlbumsPage()
        {
            if (m_Panel == null || m_FullOpen)
                return;
            if (!IsAlbumListMode)
            {
                UpdateChrome();
                return;
            }
            if (!CanReadPhotos)
            {
                UpdateChrome();
                return;
            }

            var count = m_AlbumItems.Count;
            m_AlbumPage = PhotosRules.ClampPage(m_AlbumPage, count, k_AlbumPageSize);
            m_AlbumEmptyMessage.gameObject.SetActive(count == 0);
            if (count == 0)
                m_AlbumEmptyMessage.text = "No albums with photos yet.";

            var start = PhotosRules.PageStart(m_AlbumPage, k_AlbumPageSize);
            var end = PhotosRules.PageEnd(m_AlbumPage, count, k_AlbumPageSize);
            for (var slot = 0; slot < k_AlbumPageSize; slot++)
            {
                var row = m_AlbumRows[slot];
                var index = start + slot;
                if (index >= end)
                {
                    row.Item.gameObject.SetActive(false);
                    continue;
                }

                var entry = m_AlbumItems[index];
                row.Item.gameObject.SetActive(true);
                row.Item.Label.text = string.IsNullOrEmpty(entry.Title) ? "Album" : entry.Title;
                row.Supporting.text = CountText(entry.Count, "photo", "photos");
                if (row.Icon != null)
                    row.Icon.text = M3Icons.Glyph(entry.Smart ? "photo_album" : "folder_open");
            }

            UpdateChrome();
        }

        void OnAlbumClicked(int slot)
        {
            if (m_FullOpen || !IsAlbumListMode)
                return;
            var index = m_AlbumPage * k_AlbumPageSize + slot;
            if (index < 0 || index >= m_AlbumItems.Count)
                return;
            var entry = m_AlbumItems[index];

            m_AlbumOpen = true;
            m_SelectedAlbumId = entry.Id;
            m_SelectedAlbumTitle = entry.Title;
            m_SelectedAlbumHidden = entry.Hidden;
            m_Page = 0;
            m_AlbumCount = CanReadPhotos ? PhotosNative.SelectAlbum(entry.Id) : 0;
            UpdateVisibility();
            PopulatePage();
            UpdateChrome();
            Debug.Log($"[Photos] Album {entry.Title}: {m_AlbumCount} photos");
        }

        void BackToAlbums()
        {
            if (!m_AlbumOpen)
                return;
            m_AlbumOpen = false;
            m_AlbumCount = 0;
            UpdateVisibility();
            PopulateAlbumsPage();
            UpdateChrome();
            Debug.Log("[Photos] Back to the album list");
        }

        void OnTileClicked(int slot)
        {
            if (m_FullOpen)
                return;
            var index = m_Page * k_PageSize + slot;
            if (index < 0 || index >= PhotoCount)
                return;
            OpenFull(index);
        }

        void OpenFull(int index)
        {
            var count = PhotoCount;
            index = PhotosRules.ClampIndex(index, count);
            if (index < 0)
                return;

            m_FullOpen = true;
            m_CurrentIndex = index;
            m_FullId = null;
            UpdateVisibility();

            m_FullCounter.text = $"{SourceName}: {index + 1} / {count}";
            m_FullPrevious.Interactable = count > 1;
            m_FullNext.Interactable = count > 1;
            ClearFullTexture();
            m_FullStatus.text = "Loading photo...";
            m_FullStatus.gameObject.SetActive(true);

            if (IsFilesMode)
            {
                var path = m_FileItems[index];
                var texture = LoadTexture(path);
                if (texture != null)
                    SetFullTexture(texture);
                else
                {
                    m_FullStatus.text = "Couldn't load this picture.";
                    Debug.LogWarning($"[Photos] Couldn't load {path}");
                }
            }
            else
            {
                var id = PhotosNative.AssetIdentifier(index);
                if (string.IsNullOrEmpty(id))
                {
                    m_FullStatus.text = "Couldn't load this photo.";
                    Debug.LogWarning("[Photos] No identifier for the selected photo");
                }
                else
                {
                    m_FullId = id;
                    PhotosNative.RequestImage(id, k_FullImagePixels, BridgeName);
                }
            }

            Debug.Log($"[Photos] Opened {index + 1} of {count} from {SourceName}");
        }

        void StepFull(int step)
        {
            var count = PhotoCount;
            if (count <= 0 || m_CurrentIndex < 0)
                return;
            var index = (m_CurrentIndex + step + count) % count;
            OpenFull(index);
        }

        void BackToGrid()
        {
            if (!m_FullOpen)
                return;
            m_FullOpen = false;
            m_FullId = null;
            ClearFullTexture();
            UpdateVisibility();
            UpdateChrome();
        }

        void ImportFromFiles()
        {
            if (!PhotosNative.IsAvailable || m_Bridge == null)
                return;
            Debug.Log("[Photos] Opening the Files picker");
            PhotosNative.OpenFilePicker(BridgeName);
        }

        void ManageAccess()
        {
            if (!PhotosNative.IsAvailable || m_Auth != (int)PhotoAccess.Limited)
                return;
            Debug.Log("[Photos] Opening limited access picker");
            PhotosNative.PresentLimitedPicker();
        }

        void OpenSettings()
        {
            if (!PhotosNative.IsAvailable)
                return;
            Debug.Log("[Photos] Opening Settings");
            PhotosNative.OpenSettings();
        }

        void OnFilesImported(NativeImportResult result)
        {
            if (result == null)
                return;
            Debug.Log($"[Photos] Files import: {result.imported} imported, {result.failed} failed");
            if (result.imported <= 0)
                return;
            m_Source = k_FilesSource;
            m_AlbumOpen = false;
            m_Page = 0;
            RefreshFiles();
            UpdateVisibility();
            PopulatePage();
        }

        void OnThumbnailReady(NativePhotoResult result)
        {
            if (result == null || m_Panel == null || !IsNativePhotoMode)
                return;
            var slot = FindSlot(result.id);
            if (slot < 0 || m_ThumbTextures.ContainsKey(result.id))
                return;
            if (!string.IsNullOrEmpty(result.error) || string.IsNullOrEmpty(result.path))
            {
                Debug.LogWarning($"[Photos] No thumbnail for {result.id}: {result.error}");
                return;
            }
            var texture = LoadTexture(result.path);
            if (texture == null)
                return;
            m_ThumbTextures[result.id] = texture;
            ApplyTileTexture(m_Tiles[slot], texture);
        }

        void OnImageReady(NativePhotoResult result)
        {
            if (result == null || !m_FullOpen || !IsNativePhotoMode || result.id != m_FullId)
                return;
            if (!string.IsNullOrEmpty(result.error) || string.IsNullOrEmpty(result.path))
            {
                m_FullStatus.text = "Couldn't load this photo.";
                m_FullStatus.gameObject.SetActive(true);
                Debug.LogWarning($"[Photos] No full photo for {result.id}: {result.error}");
                return;
            }
            var texture = LoadTexture(result.path);
            if (texture == null)
            {
                m_FullStatus.text = "Couldn't load this photo.";
                m_FullStatus.gameObject.SetActive(true);
                return;
            }
            SetFullTexture(texture);
        }

        int FindSlot(string id)
        {
            if (string.IsNullOrEmpty(id))
                return -1;
            for (var i = 0; i < k_PageSize; i++)
                if (m_PageIds[i] == id)
                    return i;
            return -1;
        }

        void ApplyTileTexture(Tile tile, Texture2D texture)
        {
            if (tile == null || tile.Photo == null)
                return;
            tile.Photo.texture = texture;
            tile.Photo.color = texture != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            FitRawImage(tile.Photo, texture, k_TileImageArea);
            if (tile.Placeholder != null)
                tile.Placeholder.gameObject.SetActive(texture == null);
        }

        void SetFullTexture(Texture2D texture)
        {
            if (m_FullImage == null)
            {
                if (texture != null)
                    Destroy(texture);
                return;
            }
            ClearFullTexture();
            m_FullTexture = texture;
            m_FullImage.texture = texture;
            m_FullImage.color = Color.white;
            FitRawImage(m_FullImage, texture, k_FullImageArea);
            m_FullStatus.gameObject.SetActive(false);
        }

        void ClearPageTextures()
        {
            if (m_Tiles != null)
                foreach (var tile in m_Tiles)
                    if (tile != null)
                        ApplyTileTexture(tile, null);
            foreach (var texture in m_ThumbTextures.Values)
                if (texture != null)
                    Destroy(texture);
            m_ThumbTextures.Clear();
            for (var i = 0; i < m_PageIds.Length; i++)
                m_PageIds[i] = null;
            m_PageGeneration++;
        }

        void ClearFullTexture()
        {
            if (m_FullImage != null)
            {
                m_FullImage.texture = null;
                m_FullImage.color = new Color(1f, 1f, 1f, 0f);
                m_FullImage.rectTransform.sizeDelta = Vector2.zero;
            }
            if (m_FullTexture != null)
            {
                Destroy(m_FullTexture);
                m_FullTexture = null;
            }
        }

        static Texture2D LoadTexture(string path)
        {
            if (string.IsNullOrEmpty(path))
                return null;
            try
            {
                if (!File.Exists(path))
                    return null;
                var bytes = File.ReadAllBytes(path);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(texture, bytes))
                {
                    UnityEngine.Object.Destroy(texture);
                    return null;
                }
                texture.name = Path.GetFileName(path);
                return texture;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[Photos] Couldn't read image {path}: {exception.Message}");
                return null;
            }
        }

        static void FitRawImage(RawImage image, Texture2D texture, Vector2 area)
        {
            var rect = image.rectTransform;
            if (texture == null)
            {
                rect.sizeDelta = Vector2.zero;
                return;
            }
            var aspect = (float)texture.width / Mathf.Max(1, texture.height);
            var width = area.x;
            var height = width / aspect;
            if (height > area.y)
            {
                height = area.y;
                width = height * aspect;
            }
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = Vector2.zero;
        }
    }
}
