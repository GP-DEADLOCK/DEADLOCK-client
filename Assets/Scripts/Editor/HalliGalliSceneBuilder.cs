using HalliGalli.Core;
using HalliGalli.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace HalliGalli.EditorTools
{
    /// <summary>
    /// Builds (or rebuilds) the whole Halli Galli 2D UI in the active scene and the UI prefabs under Assets/Prefabs.
    /// Safe to re-run: it deletes the objects it created before. Menu: Tools > Halli Galli > Build Scene UI.
    /// </summary>
    public static class HalliGalliSceneBuilder
    {
        const string PrefabDir = "Assets/Prefabs";
        const string CanvasName = "HalliGalliCanvas";
        static readonly Vector2 Ref = new Vector2(1920, 1080);
        static readonly Vector2 TableCenter = new Vector2(-190, -10);
        static readonly Vector2 SeatRadius = new Vector2(560, 300);
        static readonly Vector2 SlotSize = new Vector2(300, 190);

        // Palette
        static readonly Color BgColor = Hex("141A24");
        static readonly Color PanelColor = Hex("1E2633");
        static readonly Color PanelLight = Hex("2A3445");
        static readonly Color FeltColor = Hex("1F5A45");
        static readonly Color Gold = Hex("FFC83D");
        static readonly Color GoldDark = Hex("B9851A");
        static readonly Color TextMain = Hex("EEF2F7");
        static readonly Color TextDim = Hex("9AA6B8");
        static readonly Color Accent = Hex("3D8BFF");

        static Sprite rounded, circle;

        [MenuItem("Tools/Halli Galli/Build Scene UI")]
        public static void Build()
        {
            rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            circle = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            if (!AssetDatabase.IsValidFolder(PrefabDir)) AssetDatabase.CreateFolder("Assets", "Prefabs");

            foreach (var n in new[] { CanvasName, "GameController", "EventSystem" })
            {
                var old = GameObject.Find(n);
                if (old != null) Object.DestroyImmediate(old);
            }

            SetupCamera();
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;

            new GameObject("GameController", typeof(GameController));

            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var canvasGo = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.layer = 5;
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Ref;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasGo.transform;

            // Prefabs first so panels can reference them.
            var slotPrefab = BuildPlayerSlotPrefab();
            var fruitItemPrefab = BuildFruitCounterItemPrefab();
            var rowPrefab = BuildLeaderboardRowPrefab();

            var uiManager = canvasGo.AddComponent<UIManager>();
            var table = BuildGameTablePanel(root, slotPrefab, fruitItemPrefab, uiManager);
            var gameOver = BuildGameOverPanel(root, rowPrefab, uiManager);
            var lobby = BuildLobbyPanel(root);
            uiManager.lobbyPanel = lobby;
            uiManager.gameTablePanel = table;
            uiManager.gameOverPanel = gameOver;

            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = canvasGo;
            Debug.Log("[HalliGalli] Scene UI built and saved.");
        }

        // ------------------------------------------------------------------ camera

        static void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            cam.orthographic = true;
            cam.orthographicSize = 5.4f; // 1080px tall / 100 PPU / 2: world units line up with the 1920x1080 reference
            cam.transform.position = new Vector3(0, 0, -10);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BgColor;
            EditorUtility.SetDirty(cam);
        }

        // ------------------------------------------------------------------ lobby

        static LobbyPanel BuildLobbyPanel(Transform root)
        {
            var panel = NewUI("LobbyPanel", root);
            Stretch(panel);
            AddImage(panel.gameObject, BgColor);

            var card = NewUI("Card", panel);
            Place(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800, 900));
            AddImage(card.gameObject, PanelColor, rounded);
            var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(60, 60, 46, 46);
            vlg.spacing = 14;
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize; // shrinks when a mode group hides

            // LobbyPanel goes on the panel AFTER children exist, so its Awake (on first play) sees wired refs.
            var lobby = panel.gameObject.AddComponent<LobbyPanel>();

            Layout(AddText(card, "Title", "HALLI GALLI", 88, Gold, TextAlignmentOptions.Center, FontStyles.Bold), 100);
            Layout(AddText(card, "Subtitle", "Real-time multiplayer bell game · 2-8 players", 26, TextDim, TextAlignmentOptions.Center), 40);
            Spacer(card, 10);

            Layout(AddText(card, "NameLabel", "PLAYER NAME", 22, TextDim, TextAlignmentOptions.Left, FontStyles.Bold), 30);
            lobby.playerNameInput = MakeInput(card, "PlayerNameInput", "Enter your name", "Player", TMP_InputField.ContentType.Standard);
            Layout(lobby.playerNameInput.gameObject, 64);
            lobby.playerNameInput.characterLimit = 16;

            // ---- the single mode toggle (segmented control)
            Layout(AddText(card, "ModeLabel", "GAME MODE", 22, TextDim, TextAlignmentOptions.Left, FontStyles.Bold), 30);
            var seg = NewUI("ModeToggle", card);
            Layout(seg.gameObject, 64);
            var segH = seg.gameObject.AddComponent<HorizontalLayoutGroup>();
            segH.spacing = 8; segH.childControlWidth = segH.childControlHeight = true; segH.childForceExpandWidth = segH.childForceExpandHeight = true;
            lobby.offlineModeButton = MakeButton(seg, "OfflineModeButton", "OFFLINE SIMULATOR", Gold, Hex("1A1A1A"), 24);
            lobby.serverModeButton = MakeButton(seg, "ServerModeButton", "DEDICATED SERVER", Hex("161C27"), TextDim, 24);

            // ---- offline group
            var offline = NewUI("OfflineGroup", card);
            var ov = offline.gameObject.AddComponent<VerticalLayoutGroup>();
            ov.spacing = 12; ov.childControlWidth = ov.childControlHeight = true; ov.childForceExpandWidth = true; ov.childForceExpandHeight = false;
            Layout(AddText(offline, "CountLabel", "PLAYERS", 22, TextDim, TextAlignmentOptions.Left, FontStyles.Bold), 30);
            var row = NewUI("PlayerCountSelector", offline);
            Layout(row.gameObject, 72);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 12; h.childControlWidth = h.childControlHeight = true; h.childForceExpandHeight = true; h.childForceExpandWidth = false;
            lobby.decreasePlayersButton = MakeButton(row, "DecreaseButton", "-", PanelLight, TextMain, 40);
            LayoutW(lobby.decreasePlayersButton.gameObject, 90);
            var countBg = NewUI("CountDisplay", row);
            AddImage(countBg.gameObject, Hex("161C27"), rounded);
            countBg.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            lobby.playerCountText = AddText(countBg, "Value", "4 Players", 36, TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(lobby.playerCountText.rectTransform, 8);
            lobby.playerCountText.enableAutoSizing = true; lobby.playerCountText.fontSizeMin = 18; lobby.playerCountText.fontSizeMax = 36;
            lobby.increasePlayersButton = MakeButton(row, "IncreaseButton", "+", PanelLight, TextMain, 40);
            LayoutW(lobby.increasePlayersButton.gameObject, 90);
            lobby.botsRingToggleButton = MakeButton(offline, "BotsRingToggle", "AI BOTS RING THE BELL: ON", Hex("161C27"), TextMain, 22);
            Layout(lobby.botsRingToggleButton.gameObject, 52);
            lobby.botsRingToggleLabel = lobby.botsRingToggleButton.GetComponentInChildren<TextMeshProUGUI>();
            lobby.offlineGroup = offline.gameObject;

            // ---- server group
            var server = NewUI("ServerGroup", card);
            var sv = server.gameObject.AddComponent<VerticalLayoutGroup>();
            sv.spacing = 12; sv.childControlWidth = sv.childControlHeight = true; sv.childForceExpandWidth = true; sv.childForceExpandHeight = false;
            Layout(AddText(server, "ServerLabel", "SERVER ADDRESS  ·  IP / PORT", 22, TextDim, TextAlignmentOptions.Left, FontStyles.Bold), 30);
            var srow = NewUI("ServerRow", server);
            Layout(srow.gameObject, 64);
            var sh = srow.gameObject.AddComponent<HorizontalLayoutGroup>();
            sh.spacing = 12; sh.childControlWidth = sh.childControlHeight = true; sh.childForceExpandHeight = true; sh.childForceExpandWidth = false;
            lobby.serverIpInput = MakeInput(srow, "ServerIpInput", "Server IP", "127.0.0.1", TMP_InputField.ContentType.Standard);
            lobby.serverIpInput.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            lobby.serverPortInput = MakeInput(srow, "ServerPortInput", "Port", "7777", TMP_InputField.ContentType.IntegerNumber);
            LayoutW(lobby.serverPortInput.gameObject, 170);
            Layout(AddText(server, "ProtocolHint", "TCP · newline-delimited JSON", 18, Hex("5C6779"), TextAlignmentOptions.Left), 24);
            lobby.serverGroup = server.gameObject;
            server.gameObject.SetActive(false);

            // ---- start / status
            Spacer(card, 4);
            lobby.startButton = MakeButton(card, "StartButton", "START LOCAL GAME", Gold, Hex("1A1A1A"), 34);
            Layout(lobby.startButton.gameObject, 84);
            lobby.startButtonLabel = lobby.startButton.GetComponentInChildren<TextMeshProUGUI>();

            lobby.statusText = AddText(card, "StatusText", "", 22, TextDim, TextAlignmentOptions.Center);
            lobby.statusText.textWrappingMode = TextWrappingModes.Normal;
            Layout(lobby.statusText.gameObject, 56);
            return lobby;
        }

        // ------------------------------------------------------------------ game table

        static GameTablePanel BuildGameTablePanel(Transform root, GameObject slotPrefab, GameObject fruitItemPrefab, UIManager ui)
        {
            var panel = NewUI("GameTablePanel", root);
            Stretch(panel);
            AddImage(panel.gameObject, BgColor);
            var table = panel.gameObject.AddComponent<GameTablePanel>();
            table.uiManager = ui;

            // Felt ellipse
            var feltRim = NewUI("TableRim", panel);
            Place(feltRim, new Vector2(0.5f, 0.5f), TableCenter, new Vector2(1264, 724));
            AddImage(feltRim.gameObject, Hex("5B3A22"), circle).raycastTarget = false;
            var felt = NewUI("TableFelt", panel);
            Place(felt, new Vector2(0.5f, 0.5f), TableCenter, new Vector2(1240, 700));
            AddImage(felt.gameObject, FeltColor, circle).raycastTarget = false;

            // Fruit counter bar
            var bar = NewUI("FruitCounterBar", panel);
            Place(bar, new Vector2(0.5f, 1f), new Vector2(TableCenter.x, -14), new Vector2(1180, 116), new Vector2(0.5f, 1f));
            var barH = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            barH.spacing = 10; barH.childAlignment = TextAnchor.MiddleCenter;
            barH.childControlWidth = barH.childControlHeight = false; barH.childForceExpandWidth = barH.childForceExpandHeight = false;
            var fcb = bar.gameObject.AddComponent<FruitCounterBar>();
            for (int i = 0; i < FruitTypeExtensions.FruitTypeCount; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(fruitItemPrefab, bar);
                go.name = "FruitCounter_" + (FruitType)i;
                fcb.items[i] = go.GetComponent<FruitCounterItem>();
            }
            var perm = NewUI("BellPermissions", bar);
            perm.sizeDelta = new Vector2(170, 100);
            AddImage(perm.gameObject, Hex("2B2414"), rounded);
            fcb.bellPermissionsText = AddText(perm, "Text", "BELL PERMISSIONS\n0", 40, TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(fcb.bellPermissionsText.rectTransform, 6);
            table.fruitCounterBar = fcb;

            // Bell
            var bellRoot = NewUI("Bell", panel);
            Place(bellRoot, new Vector2(0.5f, 0.5f), TableCenter, new Vector2(240, 240));
            var bell = bellRoot.gameObject.AddComponent<BellButton>();
            var ring = NewUI("RingEffect", bellRoot);
            Stretch(ring);
            bell.ringEffect = AddImage(ring.gameObject, new Color(1f, 0.85f, 0.3f, 0f), circle);
            bell.ringEffect.raycastTarget = false;
            var visual = NewUI("BellVisual", bellRoot);
            Stretch(visual);
            AddImage(visual.gameObject, GoldDark, circle);
            var dome = NewUI("Dome", visual);
            Stretch(dome, 14);
            var domeImg = AddImage(dome.gameObject, Gold, circle);
            bell.flashTarget = domeImg;
            var cap = NewUI("Cap", visual);
            Place(cap, new Vector2(0.5f, 0.5f), new Vector2(0, 34), new Vector2(54, 54));
            AddImage(cap.gameObject, Hex("FFE9A6"), circle).raycastTarget = false;
            var bellLabel = AddText(visual, "Label", "BELL", 46, Hex("4A3200"), TextAlignmentOptions.Center, FontStyles.Bold);
            Place(bellLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -28), new Vector2(200, 60));
            bell.bellVisual = visual;
            bell.button = dome.gameObject.AddComponent<Button>();
            bell.button.targetGraphic = domeImg;
            var bc = bell.button.colors; bc.highlightedColor = new Color(1f, 1f, 0.92f); bc.pressedColor = new Color(0.85f, 0.8f, 0.7f); bc.disabledColor = new Color(0.55f, 0.55f, 0.55f); bell.button.colors = bc;
            var hint = AddText(bellRoot, "Hint", "Click or press SPACE", 20, TextDim, TextAlignmentOptions.Center);
            Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, -22), new Vector2(300, 30));
            table.bellButton = bell;

            // Flip button next to the local player's seat (seat 0, bottom center).
            table.flipButton = MakeButton(panel, "FlipButton", "FLIP CARD (ENTER)", Accent, Color.white, 26);
            Place((RectTransform)table.flipButton.transform, new Vector2(0.5f, 0.5f), new Vector2(TableCenter.x + 300, -450), new Vector2(280, 76));
            table.flipButtonLabel = table.flipButton.GetComponentInChildren<TextMeshProUGUI>();

            // 8 player seats on an ellipse, seat 0 = bottom center, counter-clockwise.
            var seats = NewUI("PlayerSlots", panel);
            Stretch(seats);
            for (int i = 0; i < GameRules.MaxPlayers; i++)
            {
                float a = (-90f + i * 45f) * Mathf.Deg2Rad;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(slotPrefab, seats);
                go.name = "PlayerSlot_" + i;
                var rt = (RectTransform)go.transform;
                Place(rt, new Vector2(0.5f, 0.5f), TableCenter + new Vector2(Mathf.Cos(a) * SeatRadius.x, Mathf.Sin(a) * SeatRadius.y), SlotSize);
                table.playerSlots[i] = go.GetComponent<PlayerSlotView>();
            }

            // Event log (right side)
            var log = NewUI("EventLogFeed", panel);
            log.anchorMin = new Vector2(1, 0); log.anchorMax = new Vector2(1, 1); log.pivot = new Vector2(1, 0.5f);
            log.sizeDelta = new Vector2(380, -28); log.anchoredPosition = new Vector2(-14, 0);
            AddImage(log.gameObject, PanelColor, rounded);
            var feed = log.gameObject.AddComponent<EventLogFeed>();
            var header = AddText(log, "Header", "EVENT LOG", 26, Gold, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(340, 40), new Vector2(0.5f, 1f));

            var scroll = NewUI("Scroll", log);
            scroll.anchorMin = Vector2.zero; scroll.anchorMax = Vector2.one;
            scroll.offsetMin = new Vector2(16, 90); scroll.offsetMax = new Vector2(-16, -60);
            AddImage(scroll.gameObject, Hex("161C27"), rounded);
            var sr = scroll.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30;
            var viewport = NewUI("Viewport", scroll);
            Stretch(viewport, 10);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = AddText(viewport, "Content", "", 21, TextMain, TextAlignmentOptions.BottomLeft);
            var crt = content.rectTransform;
            crt.anchorMin = new Vector2(0, 1); crt.anchorMax = new Vector2(1, 1); crt.pivot = new Vector2(0.5f, 1); crt.sizeDelta = Vector2.zero; crt.anchoredPosition = Vector2.zero;
            content.textWrappingMode = TextWrappingModes.Normal;
            content.lineSpacing = 6;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = viewport; sr.content = crt;
            feed.logText = content; feed.scrollRect = sr;
            table.eventLog = feed;

            table.leaveButton = MakeButton(log, "LeaveButton", "LEAVE GAME", PanelLight, TextMain, 22);
            Place((RectTransform)table.leaveButton.transform, new Vector2(0.5f, 0f), new Vector2(0, 18), new Vector2(340, 56), new Vector2(0.5f, 0f));

            // Bell popups live in their own top layer so they draw over the seats.
            var popupLayer = NewUI("BellPopups", panel);
            Place(popupLayer, new Vector2(0.5f, 0.5f), TableCenter, Vector2.zero, new Vector2(0.5f, 0.5f));
            bell.popupTemplate = MakePopupTemplate(popupLayer, new Vector2(0, 100), 44);

            // Debug hint (local simulator in Editor/dev builds only; toggled by GameTablePanel.OnEnable)
            table.debugHintText = AddText(panel, "DebugHint", "DEBUG  keys 1-8: ring as Player 1-8", 18, Hex("FF8F5A"), TextAlignmentOptions.Left);
            Place(table.debugHintText.rectTransform, new Vector2(0, 0), new Vector2(16, 10), new Vector2(520, 28), new Vector2(0, 0));

            // Input System bindings (Space / Enter / debug 1-8), enabled only while the table is visible.
            var input = panel.gameObject.AddComponent<GameInputController>();
            input.bellButton = bell;
            return table;
        }

        // ------------------------------------------------------------------ game over

        static GameOverPanel BuildGameOverPanel(Transform root, GameObject rowPrefab, UIManager ui)
        {
            var panel = NewUI("GameOverPanel", root);
            Stretch(panel);
            AddImage(panel.gameObject, new Color(0.05f, 0.07f, 0.1f, 0.92f));
            var go = panel.gameObject.AddComponent<GameOverPanel>();
            go.uiManager = ui;
            go.rowPrefab = rowPrefab.GetComponent<LeaderboardRow>();

            var card = NewUI("Card", panel);
            Place(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860, 900));
            AddImage(card.gameObject, PanelColor, rounded);

            var title = AddText(card, "Title", "GAME OVER", 80, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(760, 100), new Vector2(0.5f, 1f));
            var sub = AddText(card, "Subtitle", "Final Leaderboard", 28, TextDim, TextAlignmentOptions.Center);
            Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -140), new Vector2(760, 40), new Vector2(0.5f, 1f));

            var rows = NewUI("Leaderboard", card);
            rows.anchorMin = new Vector2(0, 0); rows.anchorMax = new Vector2(1, 1);
            rows.offsetMin = new Vector2(50, 140); rows.offsetMax = new Vector2(-50, -200);
            var vlg = rows.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8; vlg.childControlWidth = true; vlg.childControlHeight = false; vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            go.rowContainer = rows;

            go.backToLobbyButton = MakeButton(card, "BackToLobbyButton", "BACK TO LOBBY", Gold, Hex("1A1A1A"), 30);
            Place((RectTransform)go.backToLobbyButton.transform, new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(420, 76), new Vector2(0.5f, 0f));
            return go;
        }

        // ------------------------------------------------------------------ prefabs

        static GameObject BuildPlayerSlotPrefab()
        {
            var rootRt = NewUI("PlayerSlot", null);
            rootRt.sizeDelta = SlotSize;
            var slot = rootRt.gameObject.AddComponent<PlayerSlotView>();
            slot.canvasGroup = rootRt.gameObject.AddComponent<CanvasGroup>();

            var hl = NewUI("TurnHighlight", rootRt);
            Stretch(hl, -7);
            slot.turnHighlight = AddImage(hl.gameObject, Gold, rounded);
            slot.turnHighlight.raycastTarget = false;

            var bg = NewUI("Background", rootRt);
            Stretch(bg);
            slot.background = AddImage(bg.gameObject, PanelColor, rounded);

            slot.nameText = AddText(rootRt, "NameText", "Player", 26, TextMain, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(slot.nameText.rectTransform, new Vector2(0, 1), new Vector2(14, -8), new Vector2(SlotSize.x - 28, 36), new Vector2(0, 1));
            slot.nameText.overflowMode = TextOverflowModes.Truncate;

            // Deck pile (left). Clickable for the local player.
            var pile = NewUI("DeckPile", rootRt);
            Place(pile, new Vector2(0, 0), new Vector2(14, 14), new Vector2(80, 112), new Vector2(0, 0));
            AddImage(pile.gameObject, new Color(1f, 1f, 1f, 0.07f), rounded); // empty-pile outline, also the click area
            var glow = NewUI("TurnGlow", pile);
            Stretch(glow, -6);
            slot.deckGlow = AddImage(glow.gameObject, Hex("7FC8FF"), rounded);
            slot.deckGlow.raycastTarget = false;
            slot.deckGlow.enabled = false;
            var stack = NewUI("Stack", pile);
            Stretch(stack);
            var shadow = NewUI("Back2", stack);
            Stretch(shadow);
            shadow.anchoredPosition = new Vector2(5, -5);
            AddImage(shadow.gameObject, Hex("1B3766"), rounded).raycastTarget = false;
            var back = NewUI("Back1", stack);
            Stretch(back);
            var backImg = AddImage(back.gameObject, Hex("2F5FA8"), rounded);
            backImg.raycastTarget = false;
            var inner = NewUI("Inlay", back);
            Stretch(inner, 7);
            AddImage(inner.gameObject, Hex("3D73C6"), rounded).raycastTarget = false;
            slot.deckStack = stack.gameObject;
            slot.deckCountText = AddText(pile, "CountText", "0", 32, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(slot.deckCountText.rectTransform);
            slot.deckButton = pile.gameObject.AddComponent<Button>();
            slot.deckButton.targetGraphic = backImg;
            var dc = slot.deckButton.colors; dc.disabledColor = Color.white; dc.highlightedColor = new Color(1.15f, 1.15f, 1.15f); dc.colorMultiplier = 1.2f; slot.deckButton.colors = dc;

            // Face-up card (middle). Slides in from the pile.
            var cardRt = NewUI("FaceUpCard", rootRt);
            Place(cardRt, new Vector2(0, 0), new Vector2(104, 14), new Vector2(96, 126), new Vector2(0, 0));
            var card = cardRt.gameObject.AddComponent<FaceUpCardView>();
            card.cardBackground = AddImage(cardRt.gameObject, Color.white, rounded);
            card.cardBackground.raycastTarget = false;
            var pips = NewUI("Pips", cardRt);
            Place(pips, new Vector2(0.5f, 1f), new Vector2(0, -10), new Vector2(76, 80), new Vector2(0.5f, 1f));
            var grid = pips.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(22, 22); grid.spacing = new Vector2(5, 4);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperCenter;
            var pip = NewUI("PipTemplate", cardRt);
            pip.sizeDelta = new Vector2(22, 22);
            card.pipTemplate = AddImage(pip.gameObject, Color.white, circle);
            card.pipTemplate.raycastTarget = false;
            pip.gameObject.SetActive(false);
            card.pipContainer = pips;
            card.countText = AddText(cardRt, "CountText", "", 22, Hex("333333"), TextAlignmentOptions.Center, FontStyles.Bold);
            Place(card.countText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 4), new Vector2(90, 28), new Vector2(0.5f, 0f));
            card.emptyText = AddText(cardRt, "EmptyText", "No card", 18, TextDim, TextAlignmentOptions.Center);
            Stretch(card.emptyText.rectTransform);
            card.deckOrigin = pile;
            slot.faceUpCard = card;

            // Score (right)
            slot.scoreText = AddText(rootRt, "ScoreText", "0 pts", 34, Gold, TextAlignmentOptions.Center);
            Place(slot.scoreText.rectTransform, new Vector2(0, 0), new Vector2(208, 40), new Vector2(84, 64), new Vector2(0, 0));
            slot.scoreText.enableAutoSizing = true; slot.scoreText.fontSizeMin = 16; slot.scoreText.fontSizeMax = 34;

            var badge = NewUI("DisconnectedBadge", rootRt);
            Place(badge, new Vector2(1, 1), new Vector2(-8, 18), new Vector2(110, 28), new Vector2(1, 1));
            AddImage(badge.gameObject, Hex("C0392B"), rounded);
            var bt = AddText(badge, "Text", "OFFLINE", 18, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(bt.rectTransform);
            badge.gameObject.SetActive(false);
            slot.disconnectedBadge = badge.gameObject;

            // Floating score popup template (cloned per popup)
            slot.popupTemplate = MakePopupTemplate(rootRt, new Vector2(SlotSize.x / 2f, SlotSize.y - 10), 30);

            return SavePrefab(rootRt.gameObject, "PlayerSlot");
        }

        static FloatingText MakePopupTemplate(Transform parent, Vector2 pos, float fontSize)
        {
            var t = AddText(parent, "PopupTemplate", "+30", fontSize, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = Vector2.zero;
            t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            t.rectTransform.sizeDelta = new Vector2(320, 50);
            t.rectTransform.anchoredPosition = pos;
            t.outlineWidth = 0.2f;
            t.outlineColor = new Color32(0, 0, 0, 200);
            var ft = t.gameObject.AddComponent<FloatingText>();
            t.gameObject.SetActive(false);
            return ft;
        }


        static GameObject BuildFruitCounterItemPrefab()
        {
            var rootRt = NewUI("FruitCounterItem", null);
            rootRt.sizeDelta = new Vector2(190, 100);
            var item = rootRt.gameObject.AddComponent<FruitCounterItem>();

            var hl = NewUI("ReadyHighlight", rootRt);
            Stretch(hl, -5);
            item.highlight = AddImage(hl.gameObject, new Color(1, 0.84f, 0.29f, 0), rounded);
            var bg = NewUI("Background", rootRt);
            Stretch(bg);
            AddImage(bg.gameObject, PanelColor, rounded);

            var icon = NewUI("Icon", rootRt);
            Place(icon, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(46, 46), new Vector2(0, 0.5f));
            item.icon = AddImage(icon.gameObject, Color.white, circle);

            item.nameText = AddText(rootRt, "NameText", "FRUIT", 15, TextDim, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(item.nameText.rectTransform, new Vector2(0, 1), new Vector2(70, -8), new Vector2(116, 24), new Vector2(0, 1));
            item.totalText = AddText(rootRt, "TotalText", "0", 44, TextMain, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(item.totalText.rectTransform, new Vector2(0, 0.5f), new Vector2(70, 2), new Vector2(60, 50), new Vector2(0, 0.5f));
            item.setsText = AddText(rootRt, "SetsText", "Sets 0", 18, Gold, TextAlignmentOptions.Left);
            Place(item.setsText.rectTransform, new Vector2(0, 0), new Vector2(70, 8), new Vector2(116, 24), new Vector2(0, 0));

            return SavePrefab(rootRt.gameObject, "FruitCounterItem");
        }

        static GameObject BuildLeaderboardRowPrefab()
        {
            var rootRt = NewUI("LeaderboardRow", null);
            rootRt.sizeDelta = new Vector2(760, 64);
            var row = rootRt.gameObject.AddComponent<LeaderboardRow>();
            row.background = AddImage(rootRt.gameObject, PanelLight, rounded);
            rootRt.gameObject.AddComponent<LayoutElement>().preferredHeight = 64;

            row.rankText = AddText(rootRt, "RankText", "1st", 32, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            Place(row.rankText.rectTransform, new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(90, 56), new Vector2(0, 0.5f));
            row.nameText = AddText(rootRt, "NameText", "Player", 30, TextMain, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(row.nameText.rectTransform, new Vector2(0, 0.5f), new Vector2(110, 0), new Vector2(330, 56), new Vector2(0, 0.5f));
            row.nameText.overflowMode = TextOverflowModes.Truncate;
            row.cardsText = AddText(rootRt, "CardsText", "0 cards left", 22, TextDim, TextAlignmentOptions.Right);
            Place(row.cardsText.rectTransform, new Vector2(1, 0.5f), new Vector2(-180, 0), new Vector2(170, 56), new Vector2(1, 0.5f));
            row.scoreText = AddText(rootRt, "ScoreText", "0 pts", 32, Gold, TextAlignmentOptions.Right, FontStyles.Bold);
            Place(row.scoreText.rectTransform, new Vector2(1, 0.5f), new Vector2(-20, 0), new Vector2(150, 56), new Vector2(1, 0.5f));

            return SavePrefab(rootRt.gameObject, "LeaderboardRow");
        }

        static GameObject SavePrefab(GameObject go, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ------------------------------------------------------------------ helpers

        static RectTransform NewUI(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var rt = (RectTransform)go.transform;
            if (parent != null) rt.SetParent(parent, false);
            return rt;
        }

        static void Stretch(RectTransform rt, float inset = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
        }

        static Image AddImage(GameObject go, Color color, Sprite sprite = null)
        {
            var img = go.AddComponent<Image>();
            img.color = color;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = sprite == rounded ? Image.Type.Sliced : Image.Type.Simple;
                img.pixelsPerUnitMultiplier = sprite == rounded ? 0.5f : 1f; // softer, larger corner radius
            }
            return img;
        }

        static TextMeshProUGUI AddText(Transform parent, string name, string text, float size, Color color,
            TextAlignmentOptions align, FontStyles style = FontStyles.Normal)
        {
            var rt = NewUI(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text; t.fontSize = size; t.color = color; t.alignment = align; t.fontStyle = style;
            t.raycastTarget = false;
            t.richText = true;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        static Button MakeButton(Transform parent, string name, string label, Color bg, Color fg, float fontSize)
        {
            var rt = NewUI(name, parent);
            var img = AddImage(rt.gameObject, bg, rounded);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var c = b.colors;
            c.highlightedColor = new Color(1.12f, 1.12f, 1.12f); c.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            c.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f); c.colorMultiplier = 1.1f;
            b.colors = c;
            var t = AddText(rt, "Label", label, fontSize, fg, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(t.rectTransform);
            return b;
        }

        static TMP_InputField MakeInput(Transform parent, string name, string placeholder, string value, TMP_InputField.ContentType type)
        {
            var go = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources { inputField = rounded });
            go.name = name;
            go.layer = 5;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5;
            go.transform.SetParent(parent, false);
            var field = go.GetComponent<TMP_InputField>();
            var img = go.GetComponent<Image>();
            img.color = Hex("161C27");
            img.pixelsPerUnitMultiplier = 0.5f;
            field.contentType = type;
            field.textComponent.fontSize = 30;
            field.textComponent.color = TextMain;
            field.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
            var ph = (TMP_Text)field.placeholder;
            ph.text = placeholder; ph.fontSize = 30; ph.color = new Color(1, 1, 1, 0.3f);
            ph.alignment = TextAlignmentOptions.MidlineLeft; ph.fontStyle = FontStyles.Italic;
            var area = (RectTransform)field.textViewport;
            area.offsetMin = new Vector2(18, 6); area.offsetMax = new Vector2(-18, -6);
            field.caretColor = Gold; field.customCaretColor = true;
            field.selectionColor = new Color(1f, 0.78f, 0.24f, 0.35f);
            field.text = value;
            return field;
        }

        static void Layout(Component c, float height) => Layout(c.gameObject, height);
        static void Layout(GameObject go, float height)
        {
            var le = GetOrAdd<LayoutElement>(go);
            le.preferredHeight = height; le.minHeight = height;
        }
        static void LayoutW(GameObject go, float width)
        {
            var le = GetOrAdd<LayoutElement>(go);
            le.preferredWidth = width; le.minWidth = width;
        }
        static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>(); // Unity fake-null: never use ?? here
            return c != null ? c : go.AddComponent<T>();
        }
        static void Spacer(Transform parent, float h) => Layout(NewUI("Spacer", parent).gameObject, h);

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            return c;
        }
    }
}
