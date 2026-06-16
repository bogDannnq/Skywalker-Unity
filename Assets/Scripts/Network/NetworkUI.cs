using System.Text;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// PHASE 6 — Network Connection + Chat UI.
///
/// Drives the multiplayer UI:
///   * Host / Client / Server buttons (shown before connecting).
///   * A Disconnect button + connection status (shown while connected).
///   * A chat log + input field + Send button that uses <see cref="NetworkChat"/>.
///
/// All references are bound at build time by the scene builder.
/// </summary>
public class NetworkUI : MonoBehaviour
{
    [Header("Connection")]
    [SerializeField] private GameObject connectPanel;   // holds Host/Client/Server buttons
    [SerializeField] private Button hostButton;
    [SerializeField] private Button clientButton;
    [SerializeField] private Button serverButton;
    [SerializeField] private GameObject connectedPanel; // holds Disconnect + status
    [SerializeField] private Button disconnectButton;
    [SerializeField] private TMP_Text statusLabel;

    [Header("Chat")]
    [SerializeField] private GameObject chatPanel;
    [SerializeField] private TMP_Text chatLog;
    [SerializeField] private TMP_InputField chatInput;
    [SerializeField] private Button sendButton;
    [SerializeField] private int maxChatLines = 8;

    private readonly StringBuilder _chatBuffer = new StringBuilder();
    private int _chatLineCount;

    /// <summary>
    /// True while the chat input field is focused (the player is typing). Gameplay
    /// scripts (e.g. <see cref="PlayerCombat"/>) check this so that pressing keys —
    /// including Enter, which also maps to Attack — does not trigger combat while
    /// the player is composing a chat message.
    /// </summary>
    public static bool IsChatTyping { get; private set; }

    private void Update()
    {
        bool focused = chatInput != null && chatInput.isFocused;

        // Enter / Return focuses the chat field when chat is available and not already typing.
        if (!focused && chatPanel != null && chatPanel.activeInHierarchy && chatInput != null)
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            {
                chatInput.ActivateInputField();
                chatInput.Select();
                focused = true;
            }
        }

        IsChatTyping = focused;
    }

    private void Start()
    {
        // Networking must keep ticking even when the window is not focused,
        // otherwise the host/client connection stalls in the background.
        Application.runInBackground = true;

        if (hostButton != null) hostButton.onClick.AddListener(StartHost);
        if (clientButton != null) clientButton.onClick.AddListener(StartClient);
        if (serverButton != null) serverButton.onClick.AddListener(StartServer);
        if (disconnectButton != null) disconnectButton.onClick.AddListener(Disconnect);
        if (sendButton != null) sendButton.onClick.AddListener(SendChat);
        if (chatInput != null) chatInput.onSubmit.AddListener(_ => SendChat());

        NetworkChat.MessageReceived += AppendChat;

        ShowDisconnectedUI();
    }

    private void OnDestroy()
    {
        NetworkChat.MessageReceived -= AppendChat;

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
        }
    }

    // ----------------------------------------------------------- Connection
    private void StartHost()
    {
        if (NetworkManager.Singleton == null) return;
        Hook();
        if (NetworkManager.Singleton.StartHost())
            ShowConnectedUI("Hosting (Host)");
    }

    private void StartClient()
    {
        if (NetworkManager.Singleton == null) return;
        Hook();
        if (NetworkManager.Singleton.StartClient())
            ShowConnectedUI("Connecting (Client)...");
    }

    private void StartServer()
    {
        if (NetworkManager.Singleton == null) return;
        Hook();
        if (NetworkManager.Singleton.StartServer())
            ShowConnectedUI("Running (Dedicated Server)");
    }

    private void Disconnect()
    {
        if (NetworkManager.Singleton != null)
            NetworkManager.Singleton.Shutdown();
        ShowDisconnectedUI();
    }

    private void Hook()
    {
        NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
        NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
    }

    private void OnClientConnected(ulong clientId) => RefreshStatus();
    private void OnClientDisconnected(ulong clientId)
    {
        if (NetworkManager.Singleton != null && !NetworkManager.Singleton.IsListening)
            ShowDisconnectedUI();
        else
            RefreshStatus();
    }

    private void RefreshStatus()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || statusLabel == null) return;

        string role = nm.IsHost ? "Host" : nm.IsServer ? "Server" : nm.IsClient ? "Client" : "Offline";
        int count = nm.IsListening ? nm.ConnectedClientsIds.Count : 0;
        statusLabel.text = $"{role}  |  Clients: {count}";
    }

    // ------------------------------------------------------------------ UI
    private void ShowConnectedUI(string status)
    {
        if (connectPanel != null) connectPanel.SetActive(false);
        if (connectedPanel != null) connectedPanel.SetActive(true);
        if (chatPanel != null) chatPanel.SetActive(true);
        if (statusLabel != null) statusLabel.text = status;
        RefreshStatus();
    }

    private void ShowDisconnectedUI()
    {
        if (connectPanel != null) connectPanel.SetActive(true);
        if (connectedPanel != null) connectedPanel.SetActive(false);
        if (chatPanel != null) chatPanel.SetActive(false);
        if (statusLabel != null) statusLabel.text = "Offline";
    }

    // ---------------------------------------------------------------- Chat
    private void SendChat()
    {
        if (chatInput == null) return;
        string text = chatInput.text;
        if (string.IsNullOrWhiteSpace(text)) return;

        if (NetworkChat.LocalInstance != null)
        {
            NetworkChat.LocalInstance.Send(text);
        }
        else
        {
            // A dedicated server has no owned player; show locally as system text.
            AppendChat($"(not sent — no local player) {text}");
        }

        chatInput.text = string.Empty;
        chatInput.ActivateInputField();
    }

    private void AppendChat(string message)
    {
        _chatBuffer.AppendLine(message);
        _chatLineCount++;

        // Trim to the last N lines.
        if (_chatLineCount > maxChatLines)
        {
            string all = _chatBuffer.ToString();
            string[] lines = all.Split('\n');
            int start = Mathf.Max(0, lines.Length - maxChatLines - 1);
            _chatBuffer.Clear();
            for (int i = start; i < lines.Length; i++)
                if (!string.IsNullOrEmpty(lines[i]))
                    _chatBuffer.AppendLine(lines[i]);
            _chatLineCount = maxChatLines;
        }

        if (chatLog != null)
            chatLog.text = _chatBuffer.ToString();
    }
}
