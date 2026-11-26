using HalliGalli.Core;
using HalliGalli.Network;
using HalliGalli.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HalliGalli.UI
{
    /// <summary>
    /// Lobby with a single Offline Simulator / Dedicated Server toggle. Both modes start a session through the
    /// same IGameNetworkClient interface, so nothing past this panel knows which one is running.
    /// Name, mode, player count, IP and port are remembered between runs (PlayerPrefs).
    /// </summary>
    public class LobbyPanel : MonoBehaviour
    {
        public enum ConnectionMode { OfflineSimulator = 0, DedicatedServer = 1 }

        [Header("Common")]
        public TMP_InputField playerNameInput;
        public Button offlineModeButton;
        public Button serverModeButton;
        public Button startButton;
        public TMP_Text startButtonLabel;
        public TMP_Text statusText;

        [Header("Offline simulator")]
        public GameObject offlineGroup;
        public Button decreasePlayersButton;
        public Button increasePlayersButton;
        public TMP_Text playerCountText;
        [Tooltip("Off = manual race mode (ring for Players 1-8 with keys 1-8).")]
        public Button botsRingToggleButton;
        public TMP_Text botsRingToggleLabel;

        [Header("Dedicated server (TCP)")]
        public GameObject serverGroup;
        public TMP_InputField serverIpInput;
        public TMP_InputField serverPortInput;

        public ConnectionMode mode = ConnectionMode.OfflineSimulator;
        [Range(GameRules.MinPlayers, GameRules.MaxPlayers)] public int playerCount = 4;
        public bool botsRingBell = true;

        static readonly Color SegmentOn = new Color32(0xFF, 0xC8, 0x3D, 0xFF);
        static readonly Color SegmentOff = new Color32(0x16, 0x1C, 0x27, 0xFF);
        const string PrefsPrefix = "HalliGalli.Lobby.";

        bool lastHadSession;

        void Awake()
        {
            LoadPrefs();
            offlineModeButton.onClick.AddListener(() => SetMode(ConnectionMode.OfflineSimulator));
            serverModeButton.onClick.AddListener(() => SetMode(ConnectionMode.DedicatedServer));
            decreasePlayersButton.onClick.AddListener(() => SetPlayerCount(playerCount - 1));
            increasePlayersButton.onClick.AddListener(() => SetPlayerCount(playerCount + 1));
            botsRingToggleButton.onClick.AddListener(() => SetBotsRing(!botsRingBell));
            startButton.onClick.AddListener(OnStartClicked);

            SetPlayerCount(playerCount);
            SetBotsRing(botsRingBell);
            SetMode(mode);

            var gc = GameController.Instance;
            if (gc != null)
            {
                gc.StatusChanged += ShowStatus;
                gc.SnapshotApplied += OnSnapshot;
            }
        }

        void OnDestroy()
        {
            var gc = GameController.Instance;
            if (gc == null) return;
            gc.StatusChanged -= ShowStatus;
            gc.SnapshotApplied -= OnSnapshot;
        }

        void Update()
        {
            // The start button doubles as "Cancel" while a server connection is pending or waiting in the server lobby.
            bool hasSession = GameController.Instance != null && GameController.Instance.HasSession;
            if (hasSession != lastHadSession) RefreshControls();
        }

        // ------------------------------------------------------------------ public

        public void ShowStatus(string status)
        {
            if (statusText != null) statusText.text = status;
        }

        // ------------------------------------------------------------------ mode toggle

        void SetMode(ConnectionMode m)
        {
            mode = m;
            offlineGroup.SetActive(m == ConnectionMode.OfflineSimulator);
            serverGroup.SetActive(m == ConnectionMode.DedicatedServer);
            PaintSegment(offlineModeButton, m == ConnectionMode.OfflineSimulator);
            PaintSegment(serverModeButton, m == ConnectionMode.DedicatedServer);
            ShowStatus(m == ConnectionMode.OfflineSimulator ? "Offline: play against AI bots, no network needed" : "Enter the C++ server address, then Connect");
            RefreshControls();
            SavePrefs();
        }

        static void PaintSegment(Button b, bool on)
        {
            b.targetGraphic.color = on ? SegmentOn : SegmentOff;
            var label = b.GetComponentInChildren<TMP_Text>();
            if (label != null) label.color = on ? new Color32(0x1A, 0x1A, 0x1A, 0xFF) : new Color32(0x9A, 0xA6, 0xB8, 0xFF);
        }

        void RefreshControls()
        {
            bool hasSession = GameController.Instance != null && GameController.Instance.HasSession;
            lastHadSession = hasSession;
            offlineModeButton.interactable = serverModeButton.interactable = !hasSession;
            serverIpInput.interactable = serverPortInput.interactable = !hasSession;
            playerNameInput.interactable = !hasSession;
            startButtonLabel.text = mode == ConnectionMode.OfflineSimulator ? "START LOCAL GAME"
                                  : hasSession ? "CANCEL" : "CONNECT & JOIN";
        }

        // ------------------------------------------------------------------ offline options

        void SetPlayerCount(int value)
        {
            playerCount = Mathf.Clamp(value, GameRules.MinPlayers, GameRules.MaxPlayers);
            int fruits = FruitTypeExtensions.ActiveFruitCount(playerCount);
            int cards = RuleConfig.CardsPerPlayer(playerCount);
            playerCountText.text = $"{playerCount} Players  <size=60%><color=#9AA6B8>({fruits} fruits, {cards} cards each)</color></size>";
            decreasePlayersButton.interactable = playerCount > GameRules.MinPlayers;
            increasePlayersButton.interactable = playerCount < GameRules.MaxPlayers;
            SavePrefs();
        }

        void SetBotsRing(bool value)
        {
            botsRingBell = value;
            botsRingToggleLabel.text = value
                ? "AI BOTS RING THE BELL: <color=#7CFF9B>ON</color>"
                : "AI BOTS RING THE BELL: <color=#FF8F5A>OFF</color>  <size=70%>(manual race: keys 1-8)</size>";
            SavePrefs();
        }

        // ------------------------------------------------------------------ start / connect

        string PlayerName => string.IsNullOrWhiteSpace(playerNameInput.text) ? "Player" : playerNameInput.text.Trim();

        void OnStartClicked()
        {
            var gc = GameController.Instance;
            SavePrefs();

            if (mode == ConnectionMode.OfflineSimulator)
            {
                gc.StartSession(new LocalGameSimulator(playerCount, botsRingBell), PlayerName);
                return;
            }

            if (gc.HasSession) // Cancel
            {
                gc.EndSession();
                ShowStatus("Connection cancelled");
                RefreshControls();
                return;
            }

            string host = string.IsNullOrWhiteSpace(serverIpInput.text) ? "127.0.0.1" : serverIpInput.text.Trim();
            if (!int.TryParse(serverPortInput.text, out int port) || port <= 0 || port > 65535)
            {
                ShowStatus("<color=#FF6B6B>Invalid port (1-65535)</color>");
                return;
            }
            gc.StartSession(new TcpGameClient(host, port), PlayerName);
            RefreshControls();
        }

        void OnSnapshot(GameStateSnapshot s)
        {
            if (s.gamePhase == GamePhase.Lobby)
                ShowStatus($"<color=#7CFF9B>Connected.</color> Waiting for the game to start ({s.PlayerCount} at the table)");
        }

        // ------------------------------------------------------------------ prefs

        void LoadPrefs()
        {
            if (!PlayerPrefs.HasKey(PrefsPrefix + "mode")) return;
            mode = (ConnectionMode)PlayerPrefs.GetInt(PrefsPrefix + "mode", (int)mode);
            playerCount = PlayerPrefs.GetInt(PrefsPrefix + "count", playerCount);
            botsRingBell = PlayerPrefs.GetInt(PrefsPrefix + "botsRing", botsRingBell ? 1 : 0) == 1;
            playerNameInput.text = PlayerPrefs.GetString(PrefsPrefix + "name", playerNameInput.text);
            serverIpInput.text = PlayerPrefs.GetString(PrefsPrefix + "ip", serverIpInput.text);
            serverPortInput.text = PlayerPrefs.GetString(PrefsPrefix + "port", serverPortInput.text);
        }

        void SavePrefs()
        {
            if (playerNameInput == null) return;
            PlayerPrefs.SetInt(PrefsPrefix + "mode", (int)mode);
            PlayerPrefs.SetInt(PrefsPrefix + "count", playerCount);
            PlayerPrefs.SetInt(PrefsPrefix + "botsRing", botsRingBell ? 1 : 0);
            PlayerPrefs.SetString(PrefsPrefix + "name", playerNameInput.text);
            PlayerPrefs.SetString(PrefsPrefix + "ip", serverIpInput.text);
            PlayerPrefs.SetString(PrefsPrefix + "port", serverPortInput.text);
        }
    }
}
