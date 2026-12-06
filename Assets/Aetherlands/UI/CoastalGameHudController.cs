using Aetherlands.AppFlow;
using Aetherlands.Audio;
using Aetherlands.Character;
using Aetherlands.Coast;
using Aetherlands.Combat;
using Aetherlands.Economy;
using Aetherlands.Fishing;
using Aetherlands.Networking;
using Aetherlands.Quests;
using Aetherlands.Vitals;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Aetherlands.UI
{
    public enum CoastalUiModal
    {
        None = 0,
        Login = 1,
        Inventory = 2,
        Shop = 3,
        SocialTrade = 4,
        AdminConsole = 5,
        QuestBoard = 6
    }

    /// <summary>
    /// Root UGUI HUD controller for Aetherlands Coast.
    /// Owns the 1280x720 ScaleWithScreenSize Canvas, procedural pixel-art sprite bank,
    /// InputSystemUIInputModule EventSystem readiness, and all 5 coastal UI views:
    /// Login/Room Lobby, Minecraft-style Hotbar, Inventory, Market Shop, and Social/Trade.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CoastalGameHudController : MonoBehaviour
    {
        [Header("Wiring (Auto-discovered if left unassigned)")]
        [SerializeField] private PlayerInventory playerInventory;
        [SerializeField] private CoastalSessionRunner sessionRunner;
        [SerializeField] private PlayerVitals playerVitals;
        [SerializeField] private bool showLoginOnStart = true;

        CoastalUiSpriteBank spriteBank;
        Font uiFont;
        Canvas rootCanvas;

        CoastalVitalsPanel vitalsPanel;
        CoastalHotbarView hotbarView;
        CoastalLoginPanel loginPanel;
        CoastalInventoryPanel inventoryPanel;
        CoastalShopPanel shopPanel;
        CoastalSocialTradePanel socialTradePanel;
        CoastalAdminConsolePanel adminConsolePanel;
        CoastalQuestBoardPanel questBoardPanel;
        Transform loginModalRoot;
        Transform inventoryModalRoot;
        Transform shopModalRoot;
        Transform socialTradeModalRoot;
        Transform adminConsoleModalRoot;
        Transform questBoardModalRoot;
        ZonePortalPromptView portalPromptView;
        BossHealthBarView bossHealthBarView;
        readonly System.Collections.Generic.List<string> recentBossLootItems = new System.Collections.Generic.List<string>(4);
        GameObject audioMuteButtonObj;
        UnityEngine.UI.Text audioMuteButtonLabel;
        GameObject languageToggleButtonObj;
        UnityEngine.UI.Text languageToggleButtonLabel;
        GameObject dayNightClockObj;
        UnityEngine.UI.Image dayNightPhaseDot;
        UnityEngine.UI.Image weatherIndicatorDot;
        UnityEngine.UI.Text dayNightClockLabel;
        float dayNightClockTimer;
        int lastClockMinute = -1;
        DayPhase lastClockPhase = (DayPhase)(-1);
        WeatherKind lastClockWeather = (WeatherKind)255;
        GameLanguage lastClockLanguage = (GameLanguage)(-1);
        float aetherStormManaAccum;
        PlayerCombatController lastSyncedCombatController;
        FishingController boundLocalFishing;

        static readonly BountyTrackerModel SharedBountyTracker = new BountyTrackerModel(0);
        static int s_currentDayIndex;
        static float s_lastObservedDayHour = -1f;

        CoastalWorldRecord boundWorldRecord;
        CoastalUiModal activeModal = CoastalUiModal.None;
        bool initialized;
        bool inventoryEventsBound;
        bool runnerEventsBound;
        bool vitalsEventsBound;
        bool profileEventsBound;

        public CoastalUiModal ActiveModal => activeModal;
        public PlayerInventory PlayerInventory => playerInventory;
        public CoastalSessionRunner SessionRunner => sessionRunner;
        public PlayerVitals PlayerVitals => playerVitals;
        public BountyTrackerModel BountyTracker => SharedBountyTracker;
        public static BountyTrackerModel ActiveBountyTracker => SharedBountyTracker;

        /// <summary>
        /// Backward-compatible wiring hook for deterministic scene bakers or integration scripts.
        /// </summary>
        public void Configure(PlayerInventory inventory, CoastalSessionRunner runner, bool openLoginOnStart = true)
        {
            Configure(inventory, runner, playerVitals, openLoginOnStart);
        }

        /// <summary>
        /// Explicit wiring hook including PlayerVitals for deterministic scene bakers or integration scripts.
        /// </summary>
        public void Configure(PlayerInventory inventory, CoastalSessionRunner runner, PlayerVitals vitals, bool openLoginOnStart = true)
        {
            UnsubscribeEvents();
            playerInventory = inventory;
            sessionRunner = runner;
            playerVitals = vitals;
            showLoginOnStart = openLoginOnStart;

            if (initialized)
            {
                SubscribeEvents();
                if (activeModal == CoastalUiModal.Login && sessionRunner != null && sessionRunner.IsInSharedRoom)
                {
                    CloseAllModals();
                    return;
                }
                RefreshAllVisibleViews(false);
            }
        }

        static readonly System.Func<Vector3?> ZoneSpawnOriginResolver = ResolveZoneSpawnOrigin;
        static readonly System.Func<bool> FishingNightProvider = ResolveIsNightForFishing;
        static readonly System.Func<bool> FishingRainProvider = ResolveIsRainyForFishing;
        static CoastalGameHudController s_spawnResolverOwner;

        static bool ResolveIsNightForFishing()
        {
            DayNightCycleController dayNight = DayNightCycleController.Instance;
            return dayNight != null && dayNight.NightFactor >= 0.55f;
        }

        static bool ResolveIsRainyForFishing()
        {
            WeatherController weather = WeatherController.Instance;
            if (weather == null) return false;
            return weather.CurrentWeather == WeatherKind.Rain
                || weather.CurrentWeather == WeatherKind.AetherStorm
                || weather.RainIntensity >= 0.35f;
        }

        void OnEnable()
        {
            s_spawnResolverOwner = this;
            CoastalSessionRunner.CustomSpawnOriginResolver = ZoneSpawnOriginResolver;
            FishingRules.IsNightProvider = FishingNightProvider;
            FishingRules.IsRainyProvider = FishingRainProvider;
            CoastalUiState.OnBlockingChanged += HandleUiBlockingChanged;
            ForestResourceNode.OnNodeHarvestedLocally += HandleForestNodeHarvested;
            CombatEnemyController.OnEnemyDefeated += HandleEnemyDefeated;
            CombatEnemyController.OnLootDropped += HandleEnemyLootDropped;
            CombatEnemyController.OnBossDefeatedGlobal += HandleBossDefeatedGlobal;
            WeatherController.OnWeatherChanged += HandleWeatherChanged;
            GameLocalization.OnLanguageChanged += HandleLanguageChanged;
            EnsureInitialized();
            SubscribeEvents();
            PushEquipmentStatsToCombat();
            SyncMovementInputGate();
            RefreshAllVisibleViews(false);
        }

        void Start()
        {
            EnsureInitialized();
            SyncCustomCharacterSprites();
            SyncPreferredRegionToRunner();
            StartZoneAudio();
            WeatherController.EnsureInstance();
            PushEquipmentStatsToCombat();

            bool enteredFromAppFlow = AppSessionRoot.Instance != null && AppSessionRoot.Instance.ActiveCharacter != null;
            bool alreadyInRoom = sessionRunner != null && sessionRunner.IsInSharedRoom;
            if (showLoginOnStart && activeModal == CoastalUiModal.None && !alreadyInRoom && !enteredFromAppFlow)
            {
                SetActiveModal(CoastalUiModal.Login);
            }
            else
            {
                SyncMovementInputGate();
                RefreshAllVisibleViews(false);
            }
        }

        void OnDisable()
        {
            CoastalUiState.OnBlockingChanged -= HandleUiBlockingChanged;
            ForestResourceNode.OnNodeHarvestedLocally -= HandleForestNodeHarvested;
            CombatEnemyController.OnEnemyDefeated -= HandleEnemyDefeated;
            CombatEnemyController.OnLootDropped -= HandleEnemyLootDropped;
            CombatEnemyController.OnBossDefeatedGlobal -= HandleBossDefeatedGlobal;
            WeatherController.OnWeatherChanged -= HandleWeatherChanged;
            GameLocalization.OnLanguageChanged -= HandleLanguageChanged;
            UnbindLocalFishing();
            UnsubscribeEvents();
            CoastalUiState.Reset();
            Aetherlands.Coast.TravelerKeyboard.EditingChat = false;
            if (s_spawnResolverOwner == this)
            {
                s_spawnResolverOwner = null;
                CoastalSessionRunner.CustomSpawnOriginResolver = null;
                if (FishingRules.IsNightProvider == FishingNightProvider) FishingRules.IsNightProvider = null;
                if (FishingRules.IsRainyProvider == FishingRainProvider) FishingRules.IsRainyProvider = null;
            }
        }

        void OnDestroy()
        {
            CoastalUiState.OnBlockingChanged -= HandleUiBlockingChanged;
            ForestResourceNode.OnNodeHarvestedLocally -= HandleForestNodeHarvested;
            CombatEnemyController.OnEnemyDefeated -= HandleEnemyDefeated;
            CombatEnemyController.OnLootDropped -= HandleEnemyLootDropped;
            CombatEnemyController.OnBossDefeatedGlobal -= HandleBossDefeatedGlobal;
            WeatherController.OnWeatherChanged -= HandleWeatherChanged;
            GameLocalization.OnLanguageChanged -= HandleLanguageChanged;
            UnbindLocalFishing();
            UnsubscribeEvents();
            CoastalUiState.Reset();
            Aetherlands.Coast.TravelerKeyboard.EditingChat = false;
            if (s_spawnResolverOwner == this)
            {
                s_spawnResolverOwner = null;
                CoastalSessionRunner.CustomSpawnOriginResolver = null;
                if (FishingRules.IsNightProvider == FishingNightProvider) FishingRules.IsNightProvider = null;
                if (FishingRules.IsRainyProvider == FishingRainProvider) FishingRules.IsRainyProvider = null;
            }
            WorldInteractableTrigger.OnInteracted -= HandleWorldInteractable;
            questBoardPanel?.Dispose();
            questBoardPanel = null;
            portalPromptView?.Dispose();
            portalPromptView = null;
            bossHealthBarView?.Dispose();
            bossHealthBarView = null;
            spriteBank?.Dispose();
            spriteBank = null;
        }

        void HandleUiBlockingChanged(bool isBlocking)
        {
            Aetherlands.Coast.TravelerKeyboard.EditingChat = isBlocking;
        }

        void SyncMovementInputGate()
        {
            Aetherlands.Coast.TravelerKeyboard.EditingChat = CoastalUiState.IsBlockingGameplayInput;
        }

        public void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;

            if (playerInventory == null)
            {
                playerInventory = GetComponent<PlayerInventory>();
                if (playerInventory == null)
                {
                    playerInventory = FindFirstObjectByType<PlayerInventory>();
                }
            }
            if (sessionRunner == null)
            {
                sessionRunner = GetComponent<CoastalSessionRunner>();
                if (sessionRunner == null)
                {
                    sessionRunner = FindFirstObjectByType<CoastalSessionRunner>();
                }
            }
            if (playerVitals == null)
            {
                playerVitals = GetComponent<PlayerVitals>();
                if (playerVitals == null)
                {
                    playerVitals = FindFirstObjectByType<PlayerVitals>();
                }
            }

            CoastalUiFactory.EnsureEventSystem();

            uiFont = CoastalUiFactory.ResolveFont();
            spriteBank = new CoastalUiSpriteBank();

            var canvasGo = new GameObject("CoastalHudCanvas");
            canvasGo.transform.SetParent(transform, false);
            rootCanvas = canvasGo.AddComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootCanvas.sortingOrder = 50;

            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            vitalsPanel = new CoastalVitalsPanel(canvasGo.transform, spriteBank, uiFont);

            hotbarView = new CoastalHotbarView(
                canvasGo.transform,
                spriteBank,
                uiFont,
                HandleHotbarSlotClicked,
                ToggleInventory,
                ToggleShop,
                ToggleSocialTrade,
                ToggleLogin);

            portalPromptView = new ZonePortalPromptView(canvasGo.transform, spriteBank, uiFont);
            bossHealthBarView = new BossHealthBarView(canvasGo.transform, spriteBank, uiFont);

            // Compact [SFX ON/OFF] mute toggle + [EN]/[VI] language toggle directly beneath the top-right quick bar.
            // Created BEFORE all modal panels so HUD widgets always stay behind modal dialogs in sibling order.
            var muteBtn = CoastalUiFactory.CreateButton(
                "AudioMuteToggleBtn",
                canvasGo.transform,
                spriteBank.SilverButton,
                uiFont,
                "[SFX ON]",
                11,
                CoastalUiPixelArt.InkOutline,
                HandleAudioMuteToggle,
                out var muteRect,
                out audioMuteButtonLabel);
            CoastalUiFactory.SetTopRight(muteRect, -70f, -96f, 108f, 22f);
            audioMuteButtonObj = muteBtn.gameObject;

            var langBtn = CoastalUiFactory.CreateButton(
                "LanguageToggleBtn",
                canvasGo.transform,
                spriteBank.SilverButton,
                uiFont,
                string.Concat("[", GameLocalization.LanguageBadge, "]"),
                11,
                CoastalUiPixelArt.InkOutline,
                HandleLanguageToggle,
                out var langRect,
                out languageToggleButtonLabel);
            CoastalUiFactory.SetTopRight(langRect, -12f, -96f, 54f, 22f);
            languageToggleButtonObj = langBtn.gameObject;

            // Compact Silver-Steel Day/Night + Weather Clock Pill aligned to the right edge right beneath [SFX] & [EN/VI].
            dayNightClockObj = CoastalUiFactory.CreatePanel(
                "DayNightClockPill",
                canvasGo.transform,
                spriteBank.SilverHeader,
                UnityEngine.UI.Image.Type.Sliced,
                false,
                out var clockRect);
            CoastalUiFactory.SetTopRight(clockRect, -12f, -122f, 212f, 22f);

            var phaseDotObj = CoastalUiFactory.CreatePanel(
                "PhaseDot",
                dayNightClockObj.transform,
                spriteBank.SolidWhite,
                UnityEngine.UI.Image.Type.Simple,
                false,
                out var dotRect);
            dotRect.anchorMin = new Vector2(0f, 0.5f);
            dotRect.anchorMax = new Vector2(0f, 0.5f);
            dotRect.pivot = new Vector2(0f, 0.5f);
            dotRect.anchoredPosition = new Vector2(8f, 0f);
            dotRect.sizeDelta = new Vector2(8f, 8f);
            dayNightPhaseDot = phaseDotObj.GetComponent<UnityEngine.UI.Image>();

            var weatherDotObj = CoastalUiFactory.CreatePanel(
                "WeatherDot",
                dayNightClockObj.transform,
                spriteBank.SolidWhite,
                UnityEngine.UI.Image.Type.Simple,
                false,
                out var wDotRect);
            wDotRect.anchorMin = new Vector2(1f, 0.5f);
            wDotRect.anchorMax = new Vector2(1f, 0.5f);
            wDotRect.pivot = new Vector2(1f, 0.5f);
            wDotRect.anchoredPosition = new Vector2(-7f, 0f);
            wDotRect.sizeDelta = new Vector2(7f, 7f);
            weatherIndicatorDot = weatherDotObj.GetComponent<UnityEngine.UI.Image>();

            dayNightClockLabel = CoastalUiFactory.CreateText(
                "ClockLabel",
                dayNightClockObj.transform,
                uiFont,
                "Day 10:30 | Clear",
                11,
                CoastalUiPixelArt.SelectIceWhite,
                TextAnchor.MiddleCenter,
                FontStyle.Bold,
                false,
                true,
                HorizontalWrapMode.Overflow,
                VerticalWrapMode.Overflow);
            dayNightClockLabel.resizeTextForBestFit = true;
            dayNightClockLabel.resizeTextMinSize = 9;
            dayNightClockLabel.resizeTextMaxSize = 11;
            dayNightClockLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            dayNightClockLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            dayNightClockLabel.rectTransform.offsetMin = new Vector2(20f, 1f);
            dayNightClockLabel.rectTransform.offsetMax = new Vector2(-18f, -1f);

            // Modal panels created AFTER all HUD pills so modals always render above top-bar HUD elements.
            int beforeCount = canvasGo.transform.childCount;
            inventoryPanel = new CoastalInventoryPanel(
                canvasGo.transform,
                spriteBank,
                uiFont,
                CloseAllModals,
                HandleInventoryUseSlot,
                OpenShop,
                OpenSocialTrade);
            inventoryModalRoot = CaptureLastAddedChild(canvasGo.transform, beforeCount);

            beforeCount = canvasGo.transform.childCount;
            shopPanel = new CoastalShopPanel(canvasGo.transform, spriteBank, uiFont, CloseAllModals);
            shopModalRoot = CaptureLastAddedChild(canvasGo.transform, beforeCount);

            beforeCount = canvasGo.transform.childCount;
            socialTradePanel = new CoastalSocialTradePanel(canvasGo.transform, spriteBank, uiFont, OpenLogin, CloseAllModals);
            socialTradeModalRoot = CaptureLastAddedChild(canvasGo.transform, beforeCount);

            beforeCount = canvasGo.transform.childCount;
            adminConsolePanel = new CoastalAdminConsolePanel(canvasGo.transform, spriteBank, uiFont, CloseAllModals);
            adminConsoleModalRoot = CaptureLastAddedChild(canvasGo.transform, beforeCount);

            beforeCount = canvasGo.transform.childCount;
            questBoardPanel = new CoastalQuestBoardPanel(canvasGo.transform, spriteBank, uiFont, CloseAllModals, HandleClaimBounty);
            questBoardPanel.BindTracker(SharedBountyTracker, playerInventory);
            questBoardModalRoot = CaptureLastAddedChild(canvasGo.transform, beforeCount);

            beforeCount = canvasGo.transform.childCount;
            loginPanel = new CoastalLoginPanel(
                canvasGo.transform,
                spriteBank,
                uiFont,
                CloseAllModals,
                CloseAllModals,
                HandleReturnToLobby,
                HandleChangeCharacter);
            loginPanel.SetAppFlowButtonsVisible(AppSessionRoot.Instance != null);
            loginModalRoot = CaptureLastAddedChild(canvasGo.transform, beforeCount);

            WorldInteractableTrigger.OnInteracted += HandleWorldInteractable;
            SyncCustomCharacterSprites();
            RefreshAudioMuteLabel();
            RefreshLanguageToggleLabel();
            RefreshDayNightClock(true);
        }

        static Vector3? ResolveZoneSpawnOrigin()
        {
            var session = AppSessionRoot.Instance;
            string portalId = session != null ? session.PendingPortalId : null;
            var spawnPoint = ZoneSpawnPoint.FindBest(portalId);
            return spawnPoint != null ? spawnPoint.transform.position : (Vector3?)null;
        }

        void HandleReturnToLobby()
        {
            var transitions = AppSessionRoot.Instance != null ? AppSessionRoot.Instance.Transitions : null;
            if (transitions == null) return;
            CloseAllModals();
            transitions.ReturnToLobbyFromGameplay();
        }

        void HandleChangeCharacter()
        {
            var transitions = AppSessionRoot.Instance != null ? AppSessionRoot.Instance.Transitions : null;
            if (transitions == null) return;
            CloseAllModals();
            transitions.ReturnToCharacterSelectFromGameplay();
        }

        void HandleWorldInteractable(WorldInteractableKind kind, string message)
        {
            if (kind == WorldInteractableKind.OpenShop)
            {
                OpenShop();
            }
            else if (kind == WorldInteractableKind.Noticeboard)
            {
                OpenQuestBoard();
            }
        }

        void SyncCustomCharacterSprites()
        {
            var session = AppSessionRoot.Instance;
            if (session == null || session.ActiveCharacter == null) return;

            var set = CharacterSpriteCache.GetOrBuild(session.ActiveCharacter.Appearance);
            if (set == null) return;

            vitalsPanel?.SetPortraitSprite(set.Portrait64);
            inventoryPanel?.SetFullBodySprite(set.FullBodyPreview);
        }

        void Update()
        {
            if (!initialized) return;

            SyncWorldRecordBinding();
            SyncLocalFishingBinding();
            if (PlayerCombatController.LocalInstance != lastSyncedCombatController)
            {
                PushEquipmentStatsToCombat();
            }
            float dt = Time.unscaledDeltaTime;
            SyncDayNightAndClock(dt);
            SyncWeatherAndStormMana(dt);
            hotbarView.TickFade(dt);
            vitalsPanel.TickFade(dt);

            bool isTyping = (loginPanel != null && loginPanel.IsAnyInputFocused)
                || (socialTradePanel != null && socialTradePanel.IsAnyInputFocused)
                || (adminConsolePanel != null && adminConsolePanel.IsAnyInputFocused);
            CoastalUiState.SetTypingInInputField(isTyping);

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.f10Key.wasPressedThisFrame && AppSessionRoot.Instance != null && AppSessionRoot.Instance.IsCurrentUserAdmin)
                {
                    ToggleAdminConsole();
                    return;
                }

                if (kb.escapeKey.wasPressedThisFrame && activeModal != CoastalUiModal.None)
                {
                    CloseAllModals();
                    return;
                }

                if (isTyping)
                {
                    if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                    {
                        if (adminConsolePanel != null && adminConsolePanel.IsAnyInputFocused)
                        {
                            adminConsolePanel.SubmitCommandIfFocused();
                        }
                        else if (socialTradePanel != null && socialTradePanel.IsAnyInputFocused)
                        {
                            socialTradePanel.SubmitChatIfFocused();
                        }
                        else if (loginPanel != null && loginPanel.IsAnyInputFocused)
                        {
                            loginPanel.SubmitJoinIfFocused();
                        }
                    }
                    return;
                }

                if (kb.iKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)
                {
                    ToggleInventory();
                    return;
                }

                if (kb.bKey.wasPressedThisFrame)
                {
                    ToggleShop();
                    return;
                }

                if (kb.tKey.wasPressedThisFrame)
                {
                    ToggleSocialTrade();
                    return;
                }

                if (kb.mKey.wasPressedThisFrame)
                {
                    ToggleLogin();
                    return;
                }

                if (kb.jKey.wasPressedThisFrame)
                {
                    ToggleQuestBoard();
                    return;
                }

                if (!CoastalUiState.IsBlockingGameplayInput && kb.fKey.wasPressedThisFrame)
                {
                    TryUseSelectedHotbarPotion();
                }

                if (activeModal == CoastalUiModal.None && playerInventory != null)
                {
                    HandleHotbarNumberKeys(kb);
                }
            }

            if (activeModal == CoastalUiModal.None && playerInventory != null)
            {
                Mouse mouse = Mouse.current;
                if (mouse != null)
                {
                    float scrollY = mouse.scroll.ReadValue().y;
                    if (scrollY > 0.01f)
                    {
                        playerInventory.EnsureInitialized();
                        playerInventory.Model.StepHotbar(-1);
                    }
                    else if (scrollY < -0.01f)
                    {
                        playerInventory.EnsureInitialized();
                        playerInventory.Model.StepHotbar(1);
                    }
                }
            }
        }

        void HandleHotbarNumberKeys(Keyboard kb)
        {
            int targetSlot = -1;
            if (kb.digit1Key.wasPressedThisFrame) targetSlot = 0;
            else if (kb.digit2Key.wasPressedThisFrame) targetSlot = 1;
            else if (kb.digit3Key.wasPressedThisFrame) targetSlot = 2;
            else if (kb.digit4Key.wasPressedThisFrame) targetSlot = 3;
            else if (kb.digit5Key.wasPressedThisFrame) targetSlot = 4;
            else if (kb.digit6Key.wasPressedThisFrame) targetSlot = 5;
            else if (kb.digit7Key.wasPressedThisFrame) targetSlot = 6;
            else if (kb.digit8Key.wasPressedThisFrame) targetSlot = 7;
            else if (kb.digit9Key.wasPressedThisFrame) targetSlot = 8;

            if (targetSlot >= 0)
            {
                playerInventory.EnsureInitialized();
                playerInventory.Model.SelectHotbar(targetSlot);
            }
        }

        public void OpenLogin() => SetActiveModal(CoastalUiModal.Login);
        public void OpenInventory() => SetActiveModal(CoastalUiModal.Inventory);
        public void OpenShop() => SetActiveModal(CoastalUiModal.Shop);
        public void OpenSocialTrade() => SetActiveModal(CoastalUiModal.SocialTrade);
        public void OpenAdminConsole() => SetActiveModal(CoastalUiModal.AdminConsole);
        public void OpenQuestBoard() => SetActiveModal(CoastalUiModal.QuestBoard);
        public void CloseAllModals() => SetActiveModal(CoastalUiModal.None);

        public void ToggleLogin() => SetActiveModal(activeModal == CoastalUiModal.Login ? CoastalUiModal.None : CoastalUiModal.Login);
        public void ToggleInventory() => SetActiveModal(activeModal == CoastalUiModal.Inventory ? CoastalUiModal.None : CoastalUiModal.Inventory);
        public void ToggleShop() => SetActiveModal(activeModal == CoastalUiModal.Shop ? CoastalUiModal.None : CoastalUiModal.Shop);
        public void ToggleSocialTrade() => SetActiveModal(activeModal == CoastalUiModal.SocialTrade ? CoastalUiModal.None : CoastalUiModal.SocialTrade);
        public void ToggleQuestBoard() => SetActiveModal(activeModal == CoastalUiModal.QuestBoard ? CoastalUiModal.None : CoastalUiModal.QuestBoard);
        public void ToggleAdminConsole()
        {
            if (AppSessionRoot.Instance == null || !AppSessionRoot.Instance.IsCurrentUserAdmin) return;
            SetActiveModal(activeModal == CoastalUiModal.AdminConsole ? CoastalUiModal.None : CoastalUiModal.AdminConsole);
        }

        public void SetActiveModal(CoastalUiModal modal)
        {
            EnsureInitialized();
            if (modal == CoastalUiModal.AdminConsole && (AppSessionRoot.Instance == null || !AppSessionRoot.Instance.IsCurrentUserAdmin))
            {
                modal = CoastalUiModal.None;
            }
            activeModal = modal;

            loginPanel.SetAppFlowButtonsVisible(AppSessionRoot.Instance != null);
            loginPanel.SetOpen(modal == CoastalUiModal.Login, sessionRunner);
            inventoryPanel.SetOpen(modal == CoastalUiModal.Inventory, playerInventory, playerVitals);
            shopPanel.SetOpen(modal == CoastalUiModal.Shop, playerInventory);
            socialTradePanel.SetOpen(modal == CoastalUiModal.SocialTrade, playerInventory, sessionRunner);
            adminConsolePanel?.SetOpen(modal == CoastalUiModal.AdminConsole, playerInventory, playerVitals, sessionRunner);
            questBoardPanel?.SetOpen(modal == CoastalUiModal.QuestBoard, SharedBountyTracker, playerInventory);
            BringModalToFront(modal);

            // Keep hotbar and vitals card visible during gameplay (hidden behind full-screen Login lobby).
            bool showGameplayHud = modal != CoastalUiModal.Login;
            hotbarView.SetVisible(showGameplayHud);
            vitalsPanel.SetVisible(showGameplayHud);
            bossHealthBarView?.SetVisible(showGameplayHud);
            if (audioMuteButtonObj != null && audioMuteButtonObj.activeSelf != showGameplayHud)
            {
                audioMuteButtonObj.SetActive(showGameplayHud);
            }
            if (languageToggleButtonObj != null && languageToggleButtonObj.activeSelf != showGameplayHud)
            {
                languageToggleButtonObj.SetActive(showGameplayHud);
            }
            if (dayNightClockObj != null && dayNightClockObj.activeSelf != showGameplayHud)
            {
                dayNightClockObj.SetActive(showGameplayHud);
            }
            CoastalUiState.SetModalOpen(modal != CoastalUiModal.None);
            if (modal == CoastalUiModal.None)
            {
                CoastalUiState.SetTypingInInputField(false);
            }
        }

        static Transform CaptureLastAddedChild(Transform parent, int previousChildCount)
        {
            if (parent == null || parent.childCount <= previousChildCount) return null;
            return parent.GetChild(parent.childCount - 1);
        }

        void BringModalToFront(CoastalUiModal modal)
        {
            Transform target = null;
            switch (modal)
            {
                case CoastalUiModal.Login: target = loginModalRoot; break;
                case CoastalUiModal.Inventory: target = inventoryModalRoot; break;
                case CoastalUiModal.Shop: target = shopModalRoot; break;
                case CoastalUiModal.SocialTrade: target = socialTradeModalRoot; break;
                case CoastalUiModal.AdminConsole: target = adminConsoleModalRoot; break;
                case CoastalUiModal.QuestBoard: target = questBoardModalRoot; break;
            }

            if (target != null)
            {
                target.SetAsLastSibling();
            }
        }

        void HandleHotbarSlotClicked(int slotIndex)
        {
            if (playerInventory == null) return;
            playerInventory.EnsureInitialized();
            playerInventory.Model.SelectHotbar(slotIndex);
        }

        void HandleInventoryUseSlot(int slotIndex)
        {
            TryUsePotionAtSlot(slotIndex);
        }

        bool TryUseSelectedHotbarPotion()
        {
            if (playerInventory == null) return false;
            playerInventory.EnsureInitialized();
            return TryUsePotionAtSlot(playerInventory.Model.SelectedHotbarIndex);
        }

        public bool TryUsePotionAtSlot(int slotIndex)
        {
            if (playerInventory == null || playerVitals == null) return false;

            playerInventory.EnsureInitialized();
            InventorySlot slot = playerInventory.Model.GetSlot(slotIndex);
            if (slot.IsEmpty)
            {
                return false;
            }

            if (string.Equals(slot.ItemId, ItemIds.ManaElixir, System.StringComparison.Ordinal))
            {
                playerVitals.EnsureInitialized();
                if (!playerVitals.ConsumeManaElixirEffect(out int elixirMana))
                {
                    vitalsPanel?.ShowFeedback(GameLocalization.T("Mana already full!", "Mana đã đầy!"), false);
                    return false;
                }

                playerInventory.Model.TryRemoveAtSlot(slotIndex, 1);
                string elixirName = GameLocalization.GetItemName(ItemIds.ManaElixir, "Mana Elixir");
                vitalsPanel?.ShowFeedback(string.Concat(elixirName, ": +", elixirMana.ToString(), " MP"), true);
                CoastalAudioManager.Instance?.PlaySfx(SfxKind.PotionDrink);
                return true;
            }

            if (string.Equals(slot.ItemId, ItemIds.HerbalTonic, System.StringComparison.Ordinal))
            {
                playerVitals.EnsureInitialized();
                int tonicHp = playerVitals.Model.Heal(35);
                int tonicMana = playerVitals.Model.RestoreMana(25);
                if (tonicHp <= 0 && tonicMana <= 0)
                {
                    vitalsPanel?.ShowFeedback(GameLocalization.T("HP & MP already full!", "HP & MP đã đầy!"), false);
                    return false;
                }

                playerInventory.Model.TryRemoveAtSlot(slotIndex, 1);
                string tonicName = GameLocalization.GetItemName(ItemIds.HerbalTonic, "Herbal Tonic");
                vitalsPanel?.ShowFeedback(string.Concat(tonicName, ": +", tonicHp.ToString(), " HP  +", tonicMana.ToString(), " MP"), true);
                CoastalAudioManager.Instance?.PlaySfx(SfxKind.PotionDrink);
                return true;
            }

            if (!string.Equals(slot.ItemId, ItemIds.CoastalPotion, System.StringComparison.Ordinal))
            {
                return false;
            }

            playerVitals.EnsureInitialized();
            if (!playerVitals.ConsumePotionEffect(out int healedHp, out int restoredMana))
            {
                vitalsPanel?.ShowFeedback(GameLocalization.T("HP & MP already full!", "HP & MP đã đầy!"), false);
                return false;
            }

            playerInventory.Model.TryRemoveAtSlot(slotIndex, 1);
            CoastalAudioManager.Instance?.PlaySfx(SfxKind.PotionDrink);

            string potionLabel = GameLocalization.T("Potion", "Thuốc hồi");
            if (healedHp > 0 && restoredMana > 0)
            {
                vitalsPanel?.ShowFeedback(string.Concat(potionLabel, ": +", healedHp.ToString(), " HP  +", restoredMana.ToString(), " MP"), true);
            }
            else if (healedHp > 0)
            {
                vitalsPanel?.ShowFeedback(string.Concat(potionLabel, ": +", healedHp.ToString(), " HP"), true);
            }
            else if (restoredMana > 0)
            {
                vitalsPanel?.ShowFeedback(string.Concat(potionLabel, ": +", restoredMana.ToString(), " MP"), true);
            }

            return true;
        }

        void SubscribeEvents()
        {
            if (playerInventory != null && !inventoryEventsBound)
            {
                playerInventory.EnsureInitialized();
                playerInventory.Model.OnChanged += HandleInventoryChanged;
                playerInventory.Model.OnHotbarChanged += HandleHotbarChanged;
                playerInventory.OnEquipmentChanged += HandleEquipmentChanged;
                inventoryEventsBound = true;
            }

            if (sessionRunner != null && !runnerEventsBound)
            {
                sessionRunner.OnStateChanged += HandleSessionStateChanged;
                sessionRunner.OnMasterClientChanged += HandleMasterChanged;
                sessionRunner.OnPlayerJoinedRoom += HandlePeerChanged;
                sessionRunner.OnPlayerLeftRoom += HandlePeerChanged;
                runnerEventsBound = true;
            }

            if (playerVitals != null && !vitalsEventsBound)
            {
                playerVitals.EnsureInitialized();
                playerVitals.Model.OnVitalsChanged += HandleVitalsChanged;
                playerVitals.Model.OnLevelUp += HandleLevelUp;
                vitalsEventsBound = true;
            }

            if (!profileEventsBound)
            {
                CoastalPlayerProfile.OnLocalDisplayNameChanged += HandleDisplayNameChanged;
                profileEventsBound = true;
            }

            SyncWorldRecordBinding();
        }

        void UnsubscribeEvents()
        {
            if (playerInventory != null && inventoryEventsBound)
            {
                playerInventory.Model.OnChanged -= HandleInventoryChanged;
                playerInventory.Model.OnHotbarChanged -= HandleHotbarChanged;
                playerInventory.OnEquipmentChanged -= HandleEquipmentChanged;
                inventoryEventsBound = false;
            }

            if (sessionRunner != null && runnerEventsBound)
            {
                sessionRunner.OnStateChanged -= HandleSessionStateChanged;
                sessionRunner.OnMasterClientChanged -= HandleMasterChanged;
                sessionRunner.OnPlayerJoinedRoom -= HandlePeerChanged;
                sessionRunner.OnPlayerLeftRoom -= HandlePeerChanged;
                runnerEventsBound = false;
            }

            if (playerVitals != null && vitalsEventsBound)
            {
                playerVitals.Model.OnVitalsChanged -= HandleVitalsChanged;
                playerVitals.Model.OnLevelUp -= HandleLevelUp;
                vitalsEventsBound = false;
            }

            if (profileEventsBound)
            {
                CoastalPlayerProfile.OnLocalDisplayNameChanged -= HandleDisplayNameChanged;
                profileEventsBound = false;
            }

            if (boundWorldRecord != null)
            {
                boundWorldRecord.OnExchangeUpdated -= HandleExchangeUpdated;
                boundWorldRecord.OnTradeCommitted -= HandleTradeCommitted;
                boundWorldRecord = null;
            }
        }

        void SyncWorldRecordBinding()
        {
            CoastalWorldRecord active = CoastalWorldRecord.Active;
            if (boundWorldRecord == active) return;

            if (boundWorldRecord != null)
            {
                boundWorldRecord.OnExchangeUpdated -= HandleExchangeUpdated;
                boundWorldRecord.OnTradeCommitted -= HandleTradeCommitted;
            }

            boundWorldRecord = active;
            if (boundWorldRecord != null)
            {
                boundWorldRecord.OnExchangeUpdated += HandleExchangeUpdated;
                boundWorldRecord.OnTradeCommitted += HandleTradeCommitted;
                if (socialTradePanel != null && socialTradePanel.IsOpen)
                {
                    socialTradePanel.Refresh(playerInventory, sessionRunner);
                }
            }
        }

        void HandleInventoryChanged()
        {
            RefreshAllVisibleViews(false);
        }

        void HandleEquipmentChanged()
        {
            PushEquipmentStatsToCombat();
            RefreshAllVisibleViews(false);
        }

        void PushEquipmentStatsToCombat()
        {
            if (playerInventory == null) return;
            PlayerCombatController combat = PlayerCombatController.LocalInstance;
            if (combat == null) return;

            GearStats stats = playerInventory.GetTotalEquipmentStats();
            combat.GearAtkBonus = stats.AtkBonus;
            combat.GearDefBonus = stats.DefBonus;
            lastSyncedCombatController = combat;
        }

        void HandleForestNodeHarvested(ForestResourceNode node, string worldKey, int remainingCharges)
        {
            if (playerInventory == null) return;
            playerInventory.EnsureInitialized();

            string keyLower = ((worldKey ?? string.Empty) + " " + (node != null ? node.nodeLabel : string.Empty)).ToLowerInvariant();
            string itemId;
            if (keyLower.Contains("crystal"))
            {
                itemId = ItemIds.BlueCrystal;
            }
            else if (keyLower.Contains("herb"))
            {
                itemId = ItemIds.ForestHerb;
            }
            else
            {
                itemId = ItemIds.AncientOakWood;
            }

            int maxStack = 99;
            string displayName = itemId;
            if (playerInventory.Catalog != null && playerInventory.Catalog.TryGetSpec(itemId, out ItemSpec spec))
            {
                maxStack = spec.MaxStack;
                displayName = spec.DisplayName;
            }

            displayName = GameLocalization.GetItemName(itemId, displayName);

            if (playerInventory.Model.TryAddItem(itemId, 1, maxStack))
            {
                vitalsPanel?.ShowFeedback(string.Concat("+1 ", displayName), true);
            }
            else
            {
                vitalsPanel?.ShowFeedback(GameLocalization.T("Bag full!", "Túi đã đầy!"), false);
            }

            CoastalAudioManager.Instance?.PlaySfx(SfxKind.Harvest);
            RecordBountyProgress(BountyKind.HarvestResource, 1);
        }

        void HandleEnemyDefeated(CombatEnemyController enemy)
        {
            if (enemy == null || enemy.IsBoss) return;
            RecordBountyProgress(BountyKind.DefeatEnemy, 1);
        }

        void HandleEnemyLootDropped(CombatEnemyController enemy, string itemId, int quantity)
        {
            if (string.IsNullOrWhiteSpace(itemId) || quantity <= 0) return;

            string displayName = itemId;
            if (playerInventory != null)
            {
                playerInventory.EnsureInitialized();
                if (playerInventory.Catalog != null && playerInventory.Catalog.TryGetSpec(itemId, out ItemSpec spec))
                {
                    displayName = spec.DisplayName;
                }
            }

            displayName = GameLocalization.GetItemName(itemId, displayName);

            if (enemy != null && enemy.IsBoss)
            {
                recentBossLootItems.Add(string.Concat(quantity.ToString(), "x ", displayName));
            }

            // CombatEnemyController.GrantDeathRewards already added the item to PlayerInventory
            // (gated by BossLootGrantGate in Shared Mode); show HUD loot feedback here without double-adding.
            vitalsPanel?.ShowFeedback(GameLocalization.TF("Loot: +{0} {1}", "Nhặt: +{0} {1}", quantity, displayName), true);
        }

        void HandleBossDefeatedGlobal(CombatEnemyController boss)
        {
            string bossName = boss != null ? boss.Stats.DisplayName : "Reef Warden";
            string lootSummary = recentBossLootItems.Count > 0
                ? string.Join(", ", recentBossLootItems)
                : GameLocalization.TF(
                    "2x {0}, 3x {1}",
                    "2x {0}, 3x {1}",
                    GameLocalization.GetItemName(ItemIds.TidalPearl, "Tidal Pearl"),
                    GameLocalization.GetItemName(ItemIds.BlueCrystal, "Blue Crystal"));
            recentBossLootItems.Clear();

            bossHealthBarView?.ShowBossDefeatedBanner(bossName, lootSummary);
            CoastalAudioManager.Instance?.PlaySfx(SfxKind.LevelUp);
            RecordBountyProgress(BountyKind.DefeatBoss, 1);
        }

        void SyncLocalFishingBinding()
        {
            FishingController desired = null;
            if (sessionRunner != null && sessionRunner.IsInSharedRoom && sessionRunner.LocalTraveler != null)
            {
                desired = sessionRunner.LocalTraveler.GetComponent<FishingController>();
                if (desired == null)
                {
                    desired = sessionRunner.LocalTraveler.GetComponentInChildren<FishingController>();
                }
            }
            else if (boundLocalFishing != null && boundLocalFishing.isActiveAndEnabled && boundLocalFishing.enableLocalInput)
            {
                desired = boundLocalFishing;
            }
            else
            {
                FishingController candidate = FindFirstObjectByType<FishingController>();
                if (candidate != null && candidate.enableLocalInput)
                {
                    desired = candidate;
                }
            }

            if (boundLocalFishing == desired) return;

            UnbindLocalFishing();
            boundLocalFishing = desired;
            if (boundLocalFishing != null)
            {
                boundLocalFishing.OnFishCaught += HandleLocalFishCaught;
            }
        }

        void UnbindLocalFishing()
        {
            if (boundLocalFishing != null)
            {
                boundLocalFishing.OnFishCaught -= HandleLocalFishCaught;
                boundLocalFishing = null;
            }
        }

        void HandleLocalFishCaught(CaughtFishResult _)
        {
            RecordBountyProgress(BountyKind.CatchFish, 1);
        }

        void RecordBountyProgress(BountyKind kind, int amount)
        {
            int updated = SharedBountyTracker.RecordProgress(kind, amount);
            if (updated <= 0) return;

            if (SharedBountyTracker.HasAnyClaimable())
            {
                vitalsPanel?.ShowFeedback(
                    GameLocalization.T("Bounty ready! Press [J] to claim.", "Nhiệm vụ hoàn thành! Nhấn [J] để nhận thưởng."),
                    true);
            }
        }

        void HandleClaimBounty(string bountyId)
        {
            if (!SharedBountyTracker.TryClaimReward(bountyId, out BountyDefinition reward) || reward == null)
            {
                return;
            }

            if (playerInventory != null)
            {
                playerInventory.EnsureInitialized();
                if (reward.GoldReward > 0)
                {
                    playerInventory.Model.AddGold(reward.GoldReward);
                }

                if (reward.BonusItemCount > 0 && !string.IsNullOrEmpty(reward.BonusItemId))
                {
                    int maxStack = 99;
                    if (playerInventory.Catalog != null && playerInventory.Catalog.TryGetSpec(reward.BonusItemId, out ItemSpec spec))
                    {
                        maxStack = spec.MaxStack;
                    }
                    playerInventory.Model.TryAddItem(reward.BonusItemId, reward.BonusItemCount, maxStack);
                }
            }

            if (playerVitals != null && reward.XpReward > 0)
            {
                playerVitals.EnsureInitialized();
                playerVitals.Model.AddExperience(reward.XpReward);
            }

            CoastalAudioManager.Instance?.PlaySfx(SfxKind.BountyComplete);

            string title = GameLocalization.T(reward.TitleEn, reward.TitleVi);
            string toast = GameLocalization.TF(
                "Claimed {0}: +{1}g, +{2} XP!",
                "Đã nhận {0}: +{1}g, +{2} XP!",
                title,
                reward.GoldReward,
                reward.XpReward);
            questBoardPanel?.ShowToast(toast, true);
            vitalsPanel?.ShowFeedback(toast, true);
            RefreshAllVisibleViews(false);
        }

        void SyncPreferredRegionToRunner()
        {
            if (sessionRunner == null || AppSessionRoot.Instance == null) return;
            if (!string.IsNullOrEmpty(AppSessionRoot.Instance.ActiveRegion))
            {
                sessionRunner.PreferredRegion = AppSessionRoot.Instance.ActiveRegion;
            }
        }

        void StartZoneAudio()
        {
            CoastalAudioManager audio = CoastalAudioManager.EnsureInstance();
            if (audio == null) return;

            string sceneName = SceneManager.GetActiveScene().name;
            BgmTrack track = BgmTrack.CoastalCrossing;
            if (string.Equals(sceneName, AppSceneNames.CoastalVillage, System.StringComparison.OrdinalIgnoreCase))
            {
                track = BgmTrack.CoastalVillage;
            }
            else if (string.Equals(sceneName, AppSceneNames.WhisperingForest, System.StringComparison.OrdinalIgnoreCase))
            {
                track = BgmTrack.WhisperingForest;
            }
            else if (string.Equals(sceneName, AppSceneNames.SunkenReefArena, System.StringComparison.OrdinalIgnoreCase))
            {
                track = BgmTrack.BossArena;
            }

            audio.PlayBgm(track);
            RefreshAudioMuteLabel();
        }

        void HandleAudioMuteToggle()
        {
            CoastalAudioManager audio = CoastalAudioManager.EnsureInstance();
            if (audio == null) return;
            audio.ToggleMute();
            if (!audio.IsMuted)
            {
                audio.PlaySfx(SfxKind.UiClick);
            }
            RefreshAudioMuteLabel();
        }

        void RefreshAudioMuteLabel()
        {
            if (audioMuteButtonLabel == null) return;
            bool muted = CoastalAudioManager.Instance != null && CoastalAudioManager.Instance.IsMuted;
            audioMuteButtonLabel.text = muted
                ? GameLocalization.T("[SFX OFF]", "[TẮT SFX]")
                : GameLocalization.T("[SFX ON]", "[BẬT SFX]");
        }

        void HandleLanguageToggle()
        {
            GameLocalization.ToggleLanguage();
            CoastalAudioManager.Instance?.PlaySfx(SfxKind.UiClick);
        }

        void RefreshLanguageToggleLabel()
        {
            if (languageToggleButtonLabel == null) return;
            languageToggleButtonLabel.text = string.Concat("[", GameLocalization.LanguageBadge, "]");
        }

        void SyncDayNightAndClock(float dt)
        {
            DayNightCycleController dayNight = DayNightCycleController.Instance;
            if (dayNight != null)
            {
                CoastalWorldRecord worldRecord = CoastalWorldRecord.Active;
                bool isRemotePeer = worldRecord != null
                    && worldRecord.Object != null
                    && worldRecord.Object.IsValid
                    && !worldRecord.Object.HasStateAuthority;

                if (isRemotePeer)
                {
                    dayNight.externalTimeDriven = true;
                    float targetHours = worldRecord.NetworkTimeOfDay;
                    float currentHours = dayNight.TimeOfDayHours;
                    float diff = targetHours - currentHours;
                    if (diff > 12f) diff -= 24f;
                    else if (diff < -12f) diff += 24f;

                    if (Mathf.Abs(diff) > 1.0f)
                    {
                        dayNight.SetTimeOfDay(targetHours);
                    }
                    else if (Mathf.Abs(diff) > 0.001f)
                    {
                        dayNight.SetTimeOfDay(currentHours + diff * Mathf.Clamp01(dt * 8f));
                    }
                }
                else
                {
                    dayNight.externalTimeDriven = false;
                }

                // Detect midnight rollover (24 -> 0) to rotate daily Noticeboard bounties.
                float nowHours = dayNight.TimeOfDayHours;
                if (s_lastObservedDayHour > 20f && nowHours < 4f)
                {
                    s_currentDayIndex++;
                    SharedBountyTracker.EnsureDay(s_currentDayIndex);
                }
                s_lastObservedDayHour = nowHours;
            }

            dayNightClockTimer -= dt;
            if (dayNightClockTimer <= 0f)
            {
                dayNightClockTimer = 0.5f;
                RefreshDayNightClock(false);
            }
        }

        void SyncWeatherAndStormMana(float dt)
        {
            WeatherController weather = WeatherController.Instance;
            if (weather != null)
            {
                CoastalWorldRecord worldRecord = CoastalWorldRecord.Active;
                bool hasValidWorldRecord = worldRecord != null
                    && worldRecord.Object != null
                    && worldRecord.Object.IsValid;

                if (hasValidWorldRecord)
                {
                    if (worldRecord.Object.HasStateAuthority)
                    {
                        weather.externalWeatherDriven = false;
                        byte currentByte = (byte)weather.CurrentWeather;
                        if (worldRecord.NetworkWeatherKind != currentByte)
                        {
                            worldRecord.SetAuthoritativeWeather(currentByte);
                        }
                    }
                    else
                    {
                        weather.externalWeatherDriven = true;
                        WeatherKind targetWeather = (WeatherKind)worldRecord.NetworkWeatherKind;
                        if (weather.CurrentWeather != targetWeather)
                        {
                            weather.SetWeather(targetWeather);
                        }
                    }
                }
                else
                {
                    weather.externalWeatherDriven = false;
                }

                // Gentle +2 MP/sec bonus mana regen during Aether Storm.
                if (weather.IsAetherStorm && playerVitals != null)
                {
                    playerVitals.EnsureInitialized();
                    if (!playerVitals.IsDowned && playerVitals.Model.CurrentMana < playerVitals.Model.MaxMana)
                    {
                        aetherStormManaAccum += 2f * dt;
                        if (aetherStormManaAccum >= 1f)
                        {
                            int grant = Mathf.FloorToInt(aetherStormManaAccum);
                            aetherStormManaAccum -= grant;
                            playerVitals.Model.RestoreMana(grant);
                        }
                    }
                    else
                    {
                        aetherStormManaAccum = 0f;
                    }
                }
                else
                {
                    aetherStormManaAccum = 0f;
                }
            }
        }

        void HandleWeatherChanged(WeatherKind _)
        {
            RefreshDayNightClock(true);
        }

        void RefreshDayNightClock(bool force)
        {
            if (dayNightClockLabel == null) return;

            DayNightCycleController dayNight = DayNightCycleController.Instance;
            float hours = dayNight != null ? dayNight.TimeOfDayHours : 10.5f;
            DayPhase phase = dayNight != null ? dayNight.CurrentPhase : DayNightCycleController.ClassifyPhase(hours);
            WeatherController weatherCtrl = WeatherController.Instance;
            WeatherKind weatherKind = weatherCtrl != null ? weatherCtrl.CurrentWeather : WeatherKind.Clear;
            GameLanguage lang = GameLocalization.CurrentLanguage;

            float wrapped = hours % 24f;
            if (wrapped < 0f) wrapped += 24f;
            int totalMinutes = Mathf.FloorToInt(wrapped * 60f) % 1440;

            if (!force
                && totalMinutes == lastClockMinute
                && phase == lastClockPhase
                && weatherKind == lastClockWeather
                && lang == lastClockLanguage)
            {
                return;
            }

            lastClockMinute = totalMinutes;
            lastClockPhase = phase;
            lastClockWeather = weatherKind;
            lastClockLanguage = lang;

            string phaseLabel;
            Color dotColor;
            switch (phase)
            {
                case DayPhase.Dawn:
                    phaseLabel = GameLocalization.T("Dawn", "Bình Minh");
                    dotColor = new Color32(255, 198, 122, 255);
                    break;
                case DayPhase.Sunset:
                    phaseLabel = GameLocalization.T("Sunset", "Hoàng Hôn");
                    dotColor = new Color32(255, 134, 86, 255);
                    break;
                case DayPhase.Night:
                    phaseLabel = GameLocalization.T("Night", "Đêm");
                    dotColor = new Color32(142, 186, 255, 255);
                    break;
                default:
                    phaseLabel = GameLocalization.T("Day", "Ngày");
                    dotColor = CoastalUiPixelArt.Gold;
                    break;
            }

            if (dayNightPhaseDot != null)
            {
                dayNightPhaseDot.color = dotColor;
            }

            if (weatherIndicatorDot != null)
            {
                switch (weatherKind)
                {
                    case WeatherKind.Rain:
                        weatherIndicatorDot.color = new Color32(102, 178, 255, 255);
                        break;
                    case WeatherKind.CoastalFog:
                        weatherIndicatorDot.color = new Color32(198, 212, 224, 255);
                        break;
                    case WeatherKind.AetherStorm:
                        weatherIndicatorDot.color = new Color32(94, 242, 255, 255);
                        break;
                    default:
                        weatherIndicatorDot.color = CoastalUiPixelArt.LanternGlow;
                        break;
                }
            }

            string weatherName = GameLocalization.GetWeatherName(weatherKind);
            dayNightClockLabel.text = string.Concat(phaseLabel, " ", DayNightCycleController.FormatClock(wrapped), " | ", weatherName);
        }

        void HandleLanguageChanged(GameLanguage _)
        {
            if (!initialized) return;
            RefreshLanguageToggleLabel();
            RefreshAudioMuteLabel();
            RefreshDayNightClock(true);
            hotbarView?.RefreshLocalization(playerInventory);
            vitalsPanel?.RefreshLocalization(playerVitals);
            inventoryPanel?.RefreshLocalization(playerInventory, playerVitals);
            shopPanel?.RefreshLocalization(playerInventory);
            socialTradePanel?.RefreshLocalization(playerInventory, sessionRunner);
            loginPanel?.RefreshLocalization(sessionRunner);
            bossHealthBarView?.RefreshLocalization();
            questBoardPanel?.RefreshLocalization();
            RefreshAllVisibleViews(false);
        }

        void HandleHotbarChanged(int _)
        {
            hotbarView?.Refresh(playerInventory, true);
            vitalsPanel?.RefreshPotionHint(playerInventory);
        }

        void HandleVitalsChanged()
        {
            vitalsPanel?.RefreshVitals(playerVitals);
            if (inventoryPanel != null && inventoryPanel.IsOpen)
            {
                inventoryPanel.Refresh(playerInventory, playerVitals);
            }
        }

        void HandleLevelUp(int newLevel)
        {
            if (vitalsPanel == null || playerVitals == null) return;
            vitalsPanel.RefreshVitals(playerVitals);
            vitalsPanel.ShowLevelUp(newLevel, playerVitals.Model.Settings);
            if (inventoryPanel != null && inventoryPanel.IsOpen)
            {
                inventoryPanel.Refresh(playerInventory, playerVitals);
            }
        }

        void HandleDisplayNameChanged(string newDisplayName)
        {
            vitalsPanel?.RefreshDisplayName(newDisplayName);
        }

        void HandleSessionStateChanged(CoastalSessionState state)
        {
            // Auto-close Login lobby once connected to a Shared Room so the player enters the world smoothly.
            if (state == CoastalSessionState.Connected && activeModal == CoastalUiModal.Login)
            {
                CloseAllModals();
                return;
            }

            loginPanel?.Refresh(sessionRunner);
            socialTradePanel?.Refresh(playerInventory, sessionRunner);
        }

        void HandleMasterChanged(PlayerRef _)
        {
            loginPanel?.Refresh(sessionRunner);
            socialTradePanel?.Refresh(playerInventory, sessionRunner);
        }

        void HandlePeerChanged(PlayerRef _)
        {
            loginPanel?.Refresh(sessionRunner);
            socialTradePanel?.Refresh(playerInventory, sessionRunner);
        }

        void HandleExchangeUpdated()
        {
            socialTradePanel?.Refresh(playerInventory, sessionRunner);
        }

        void HandleTradeCommitted(PlayerRef seller, PlayerRef buyer, string sellerItemId, int sellerQty, string buyerItemId, int buyerQty)
        {
            if (playerInventory == null || sessionRunner == null || !sessionRunner.IsInSharedRoom) return;
            PlayerRef local = sessionRunner.LocalPlayer;
            if (local == seller)
            {
                playerInventory.ApplyCommittedTrade(true, sellerItemId, sellerQty, buyerItemId, buyerQty);
            }
            else if (local == buyer)
            {
                playerInventory.ApplyCommittedTrade(false, sellerItemId, sellerQty, buyerItemId, buyerQty);
            }
        }

        void RefreshAllVisibleViews(bool triggerHotbarLabel)
        {
            if (!initialized) return;
            vitalsPanel.RefreshDisplayName(CoastalPlayerProfile.LocalDisplayName);
            vitalsPanel.RefreshVitals(playerVitals);
            vitalsPanel.RefreshPotionHint(playerInventory);
            hotbarView.Refresh(playerInventory, triggerHotbarLabel);
            loginPanel.Refresh(sessionRunner);
            inventoryPanel.Refresh(playerInventory, playerVitals);
            shopPanel.Refresh(playerInventory);
            socialTradePanel.Refresh(playerInventory, sessionRunner);
            adminConsolePanel?.Refresh(playerInventory, playerVitals, sessionRunner);
            questBoardPanel?.BindTracker(SharedBountyTracker, playerInventory);
        }
    }
}
