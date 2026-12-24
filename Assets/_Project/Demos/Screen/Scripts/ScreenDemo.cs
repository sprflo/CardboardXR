using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos.Screen
{
    // PC Screen: the Windows PC's desktop, live in the room. The PC-side sender encodes JPEG frames
    // and streams them over TCP; ScreenStreamClient receives them and this demo decodes them with
    // Unity's image loader. The wall is world-anchored like Photos, so walking closer (6DoF) lets
    // the user inspect the screen. The PC's IP comes from a native text-field alert, because typing
    // a hostname on a world-space keyboard would be worse than the system keyboard. Logs [Screen].
    public class ScreenDemo : Demo
    {
        const float k_PanelDistance = 2.05f;
        const float k_PanelPitch = -4f;
        const float k_StatusInterval = 0.2f;
        static readonly Vector2 k_PanelSize = new Vector2(1000f, 760f);
        static readonly Vector2 k_StageSize = new Vector2(920f, 520f);
        static readonly Vector2 k_ImageArea = new Vector2(896f, 496f);

        CoreServices m_Core;
        ScreenBridge m_Bridge;
        ScreenStreamClient m_Client;
        RectTransform m_Panel;
        RawImage m_Image;
        Texture2D m_Texture;
        TMP_Text m_Status;
        TMP_Text m_StageMessage;
        M3Button m_SetHostButton;
        M3Button m_ReconnectButton;
        M3Button m_SettingsButton;

        string m_Host = "";
        int m_Port = ScreenRules.k_DefaultPort;
        string m_Notice = "";
        float m_NoticeUntil;
        float m_NextStatusUpdate;
        string m_LastStatus;
        string m_LastStageText;
        bool m_StageShown;
        bool m_Ready;
        bool m_HasFrame;
        ScreenStreamState m_LastState = ScreenStreamState.Idle;

        string BridgeName => m_Bridge != null ? m_Bridge.gameObject.name : "";
        string Address => string.IsNullOrEmpty(m_Host) ? "" : $"{m_Host}:{m_Port}";
        static Color ImageInvisible => new Color(1f, 1f, 1f, 0f);
        static Color ImageVisible => Color.white;

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            core.Placer.ObjectPrefab = null;

            m_Bridge = ScreenBridge.Ensure(core.Demos.transform);
            m_Bridge.HostEntered += OnHostEntered;
            m_Client = new ScreenStreamClient();
            m_Ready = true;

            LoadSavedHost();
            BuildPanel();
            WorldUi.PlaceInFront(m_Panel, m_Core.Head, k_PanelDistance, k_PanelPitch);
            UpdateUi(true);

            if (ScreenNative.IsAvailable && !string.IsNullOrEmpty(m_Host))
                StartClient();
            Debug.Log($"[Screen] Ready, PC address {(string.IsNullOrEmpty(m_Host) ? "(none)" : Address)}");
        }

        public override void OnDemoExit(CoreServices core)
        {
            m_Ready = false;
            if (m_Bridge != null)
            {
                m_Bridge.HostEntered -= OnHostEntered;
                m_Bridge = null;
            }
            if (m_Client != null)
            {
                m_Client.Stop();
                m_Client = null;
            }
            if (m_Texture != null)
            {
                Destroy(m_Texture);
                m_Texture = null;
            }
            if (m_Panel != null)
                Destroy(m_Panel.gameObject);
            m_Panel = null;
            m_Image = null;
            m_Status = null;
            m_StageMessage = null;
            m_SetHostButton = null;
            m_ReconnectButton = null;
            m_SettingsButton = null;
            m_Core = null;
            Debug.Log("[Screen] Leaving");
        }

        void OnDestroy()
        {
            if (m_Client != null)
            {
                m_Client.Stop();
                m_Client = null;
            }
            if (m_Bridge != null)
            {
                m_Bridge.HostEntered -= OnHostEntered;
                m_Bridge = null;
            }
            if (m_Texture != null)
            {
                Destroy(m_Texture);
                m_Texture = null;
            }
        }

        void LoadSavedHost()
        {
            var saved = PlayerPrefs.GetString(ScreenRules.k_HostPrefsKey, "");
            if (ScreenRules.TryParseHostPort(saved, out var host, out var port))
            {
                m_Host = host;
                m_Port = port;
            }
        }

        void BuildPanel()
        {
            m_Panel = WorldUi.Panel("PC Screen Panel", m_Core.Boundary.transform, k_PanelSize, k_PanelDistance);

            M3.Text("Title", m_Panel, "PC Screen", M3Theme.Type.TitleLarge, new Vector2(0f, 340f),
                new Vector2(600f, 32f));
            m_Status = M3.Text("Status", m_Panel, "", M3Theme.Type.BodyMedium, new Vector2(0f, 304f),
                new Vector2(900f, 24f), M3Theme.OnSurfaceVariant);

            var stage = M3.Surface("Stage", m_Panel, new Vector2(0f, -15f), k_StageSize,
                M3Theme.SurfaceContainerHigh, M3Theme.k_ShapeLarge, false);
            var imageObject = new GameObject("PC Screen", typeof(RectTransform));
            var imageRect = (RectTransform)imageObject.transform;
            imageRect.SetParent(stage.rectTransform, false);
            imageRect.anchoredPosition = Vector2.zero;
            imageRect.sizeDelta = Vector2.zero;
            m_Image = imageObject.AddComponent<RawImage>();
            m_Image.raycastTarget = false;
            m_Image.color = ImageInvisible;

            m_StageMessage = M3.Text("Stage message", stage.rectTransform, "", M3Theme.Type.BodyLarge,
                Vector2.zero, new Vector2(760f, 260f), M3Theme.OnSurfaceVariant);

            m_SetHostButton = M3.Button("Set PC IP", m_Panel, "Set PC IP", M3Button.Variant.Filled,
                new Vector2(-210f, -346f), ShowHostPrompt, "computer", 220f);
            m_ReconnectButton = M3.Button("Reconnect", m_Panel, "Reconnect", M3Button.Variant.Tonal,
                new Vector2(10f, -346f), Reconnect, "refresh", 200f);
            m_SettingsButton = M3.Button("Settings", m_Panel, "Settings", M3Button.Variant.Text,
                new Vector2(240f, -346f), OpenSettings, "settings", 160f);
        }

        void Update()
        {
            if (!m_Ready || m_Client == null)
                return;

            if (m_Client.TryTakeLatestFrame(out var frame))
                Decode(frame);

            var now = Time.unscaledTime;
            if (now >= m_NextStatusUpdate)
            {
                m_NextStatusUpdate = now + k_StatusInterval;
                UpdateUi(false);
            }

            var state = m_Client.State;
            if (state != m_LastState)
            {
                if (state == ScreenStreamState.Error && !string.IsNullOrEmpty(m_Client.Detail))
                    Debug.LogWarning($"[Screen] {m_Client.Detail}");
                m_LastState = state;
            }
        }

        void Decode(byte[] frame)
        {
            if (frame == null || frame.Length == 0)
                return;
            if (m_Texture == null)
            {
                m_Texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    name = "PC Screen",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
            }

            if (!m_Texture.LoadImage(frame, true))
            {
                Debug.LogWarning("[Screen] Couldn't decode a PC screen frame");
                return;
            }

            m_HasFrame = true;
            m_Image.texture = m_Texture;
            m_Image.color = ImageVisible;
            FitImage();
            UpdateUi(true);
        }

        void FitImage()
        {
            if (m_Image == null || m_Texture == null)
                return;
            var aspect = (float)Mathf.Max(1, m_Texture.width) / Mathf.Max(1, m_Texture.height);
            var width = k_ImageArea.x;
            var height = width / aspect;
            if (height > k_ImageArea.y)
            {
                height = k_ImageArea.y;
                width = height * aspect;
            }
            m_Image.rectTransform.sizeDelta = new Vector2(width, height);
            m_Image.rectTransform.anchoredPosition = Vector2.zero;
        }

        void ClearFrame()
        {
            m_HasFrame = false;
            if (m_Image != null)
            {
                m_Image.texture = null;
                m_Image.color = ImageInvisible;
                m_Image.rectTransform.sizeDelta = Vector2.zero;
            }
            m_LastStageText = null;
        }

        void UpdateUi(bool force)
        {
            if (m_Panel == null || m_Client == null)
                return;

            var available = ScreenNative.IsAvailable;
            var noticeActive = !string.IsNullOrEmpty(m_Notice) && Time.unscaledTime < m_NoticeUntil;
            var state = m_Client.State;
            var hasHost = !string.IsNullOrEmpty(m_Host);

            string status;
            string stage = null;
            if (!available)
            {
                status = "PC Screen needs an iPhone";
                stage = "PC Screen needs an iPhone.";
            }
            else if (noticeActive)
            {
                status = m_Notice;
                stage = m_Notice;
            }
            else if (!hasHost)
            {
                status = "No PC address set";
                stage = "Start CardboardXR Screen on your PC, then tap Set PC IP.\nBoth devices need to be on the same Wi-Fi.";
            }
            else
            {
                switch (state)
                {
                    case ScreenStreamState.Connecting:
                        status = $"Connecting to {Address}...";
                        stage = $"Connecting to {Address}...";
                        break;
                    case ScreenStreamState.Connected:
                        if (m_HasFrame && m_Texture != null)
                        {
                            status = $"Live - {m_Texture.width} x {m_Texture.height}, {m_Client.Fps:0} fps";
                            stage = null;
                        }
                        else
                        {
                            status = "Connected. Waiting for the first frame...";
                            stage = "Connected. Waiting for the PC screen...";
                        }
                        break;
                    case ScreenStreamState.Error:
                        status = $"Can't reach {Address}";
                        stage = "Can't reach the PC.\nCheck CardboardXR Screen is running, the IP address is right, and both devices are on the same Wi-Fi.\n" +
                                "If this is the first connection, allow Local Network for CardboardXR in Settings.";
                        break;
                    default:
                        status = "Not connected";
                        stage = "Tap Reconnect to start looking for the PC.";
                        break;
                }
            }

            if (force || status != m_LastStatus)
            {
                m_LastStatus = status;
                m_Status.text = status;
            }

            var showStage = !string.IsNullOrEmpty(stage);
            if (force || showStage != m_StageShown || (showStage && stage != m_LastStageText))
            {
                m_StageShown = showStage;
                m_LastStageText = stage;
                m_StageMessage.gameObject.SetActive(showStage);
                if (showStage)
                    m_StageMessage.text = stage;
            }

            m_SetHostButton.Interactable = available;
            m_ReconnectButton.Interactable = available;
            m_SettingsButton.gameObject.SetActive(available);
        }

        void ShowHostPrompt()
        {
            if (!ScreenNative.IsAvailable)
                return;
            if (m_Bridge == null)
                return;
            Debug.Log("[Screen] Asking for the PC address");
            ScreenNative.AskHost(BridgeName, m_Host);
        }

        void OnHostEntered(string raw)
        {
            if (!m_Ready)
                return;
            var address = (raw ?? "").Trim();
            if (!ScreenRules.TryParseHostPort(address, out var host, out var port))
            {
                m_Notice = "That doesn't look like a PC address. Tap Set PC IP and try again.";
                m_NoticeUntil = Time.unscaledTime + 4f;
                UpdateUi(true);
                return;
            }

            m_Notice = "";
            m_Host = host;
            m_Port = port;
            PlayerPrefs.SetString(ScreenRules.k_HostPrefsKey, ScreenRules.FormatHostPort(m_Host, m_Port));
            PlayerPrefs.Save();
            ClearFrame();
            StartClient();
            Debug.Log($"[Screen] PC address set to {Address}");
        }

        void StartClient()
        {
            if (!ScreenNative.IsAvailable || m_Client == null || string.IsNullOrEmpty(m_Host))
                return;
            m_Client.Start(m_Host, m_Port);
            m_LastState = ScreenStreamState.Idle;
            m_NextStatusUpdate = 0f;
            UpdateUi(true);
        }

        void Reconnect()
        {
            if (!ScreenNative.IsAvailable)
                return;
            if (string.IsNullOrEmpty(m_Host))
            {
                ShowHostPrompt();
                return;
            }
            ClearFrame();
            StartClient();
            Debug.Log($"[Screen] Reconnecting to {Address}");
        }

        void OpenSettings()
        {
            if (ScreenNative.IsAvailable)
                ScreenNative.OpenSettings();
        }
    }
}
