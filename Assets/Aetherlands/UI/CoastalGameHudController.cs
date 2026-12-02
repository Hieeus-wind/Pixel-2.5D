using Aetherlands.AppFlow;
using Aetherlands.Character;
using Aetherlands.Economy;
using Aetherlands.Networking;
using Aetherlands.Vitals;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Aetherlands.UI
{
    public enum CoastalUiModal
    {
        None = 0,
        Login = 1,
        Inventory = 2,
        Shop = 3,
        SocialTrade = 4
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
        ZonePortalPromptView portalPromptView;
        BossHealthBarView bossHealthBarView;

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

        void OnEnable()
        {
            MultiplayerHud.RegisterModernHud(this);
            CoastalSessionRunner.CustomSpawnOriginResolver = ZoneSpawnOriginResolver;
            CoastalUiState.OnBlockingChanged += HandleUiBlockingChanged;
            EnsureInitialized();
            SubscribeEvents();
            SyncMovementInputGate();
            RefreshAllVisibleViews(false);
        }

        void Start()
        {
            EnsureInitialized();
            SyncCustomCharacterSprites();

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
            UnsubscribeEvents();
            CoastalUiState.Reset();
            Aetherlands.Coast.TravelerKeyboard.EditingChat = false;
            if (CoastalSessionRunner.CustomSpawnOriginResolver == ZoneSpawnOriginResolver)
            {
                CoastalSessionRunner.CustomSpawnOriginResolver = null;
            }
            MultiplayerHud.UnregisterModernHud(this);
        }

        void OnDestroy()
        {
            CoastalUiState.OnBlockingChanged -= HandleUiBlockingChanged;
            UnsubscribeEvents();
            CoastalUiState.Reset();
            Aetherlands.Coast.TravelerKeyboard.EditingChat = false;
            if (CoastalSessionRunner.CustomSpawnOriginResolver == ZoneSpawnOriginResolver)
            {
                CoastalSessionRunner.CustomSpawnOriginResolver = null;
            }
            MultiplayerHud.UnregisterModernHud(this);
            WorldInteractableTrigger.OnInteracted -= HandleWorldInteractable;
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

            inventoryPanel = new CoastalInventoryPanel(
                canvasGo.transform,
                spriteBank,
                uiFont,
                CloseAllModals,
                HandleInventoryUseSlot,
                OpenShop,
                OpenSocialTrade);
            shopPanel = new CoastalShopPanel(canvasGo.transform, spriteBank, uiFont, CloseAllModals);
            socialTradePanel = new CoastalSocialTradePanel(canvasGo.transform, spriteBank, uiFont, OpenLogin, CloseAllModals);
            loginPanel = new CoastalLoginPanel(
                canvasGo.transform,
                spriteBank,
                uiFont,
                CloseAllModals,
                CloseAllModals,
                HandleReturnToLobby,
                HandleChangeCharacter);
            loginPanel.SetAppFlowButtonsVisible(AppSessionRoot.Instance != null);
            portalPromptView = new ZonePortalPromptView(canvasGo.transform, spriteBank, uiFont);
            bossHealthBarView = new BossHealthBarView(canvasGo.transform, spriteBank, uiFont);
            WorldInteractableTrigger.OnInteracted += HandleWorldInteractable;
            SyncCustomCharacterSprites();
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
            float dt = Time.unscaledDeltaTime;
            hotbarView.TickFade(dt);
            vitalsPanel.TickFade(dt);

            bool isTyping = (loginPanel != null && loginPanel.IsAnyInputFocused)
                || (socialTradePanel != null && socialTradePanel.IsAnyInputFocused);
            CoastalUiState.SetTypingInInputField(isTyping);

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame && activeModal != CoastalUiModal.None)
                {
                    CloseAllModals();
                    return;
                }

                if (isTyping)
                {
                    if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                    {
                        if (socialTradePanel != null && socialTradePanel.IsAnyInputFocused)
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
        public void CloseAllModals() => SetActiveModal(CoastalUiModal.None);

        public void ToggleLogin() => SetActiveModal(activeModal == CoastalUiModal.Login ? CoastalUiModal.None : CoastalUiModal.Login);
        public void ToggleInventory() => SetActiveModal(activeModal == CoastalUiModal.Inventory ? CoastalUiModal.None : CoastalUiModal.Inventory);
        public void ToggleShop() => SetActiveModal(activeModal == CoastalUiModal.Shop ? CoastalUiModal.None : CoastalUiModal.Shop);
        public void ToggleSocialTrade() => SetActiveModal(activeModal == CoastalUiModal.SocialTrade ? CoastalUiModal.None : CoastalUiModal.SocialTrade);

        public void SetActiveModal(CoastalUiModal modal)
        {
            EnsureInitialized();
            activeModal = modal;

            loginPanel.SetAppFlowButtonsVisible(AppSessionRoot.Instance != null);
            loginPanel.SetOpen(modal == CoastalUiModal.Login, sessionRunner);
            inventoryPanel.SetOpen(modal == CoastalUiModal.Inventory, playerInventory, playerVitals);
            shopPanel.SetOpen(modal == CoastalUiModal.Shop, playerInventory);
            socialTradePanel.SetOpen(modal == CoastalUiModal.SocialTrade, playerInventory, sessionRunner);

            // Keep hotbar and vitals card visible during gameplay (hidden behind full-screen Login lobby).
            bool showGameplayHud = modal != CoastalUiModal.Login;
            hotbarView.SetVisible(showGameplayHud);
            vitalsPanel.SetVisible(showGameplayHud);
            bossHealthBarView?.SetVisible(showGameplayHud);
            CoastalUiState.SetModalOpen(modal != CoastalUiModal.None);
            if (modal == CoastalUiModal.None)
            {
                CoastalUiState.SetTypingInInputField(false);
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
                    vitalsPanel?.ShowFeedback("Mana already full!", false);
                    return false;
                }

                playerInventory.Model.TryRemoveAtSlot(slotIndex, 1);
                vitalsPanel?.ShowFeedback(string.Concat("Mana Elixir: +", elixirMana.ToString(), " MP"), true);
                return true;
            }

            if (!string.Equals(slot.ItemId, ItemIds.CoastalPotion, System.StringComparison.Ordinal))
            {
                return false;
            }

            playerVitals.EnsureInitialized();
            if (!playerVitals.ConsumePotionEffect(out int healedHp, out int restoredMana))
            {
                vitalsPanel?.ShowFeedback("HP & MP already full!", false);
                return false;
            }

            playerInventory.Model.TryRemoveAtSlot(slotIndex, 1);

            if (healedHp > 0 && restoredMana > 0)
            {
                vitalsPanel?.ShowFeedback(string.Concat("Potion: +", healedHp.ToString(), " HP  +", restoredMana.ToString(), " MP"), true);
            }
            else if (healedHp > 0)
            {
                vitalsPanel?.ShowFeedback(string.Concat("Potion: +", healedHp.ToString(), " HP"), true);
            }
            else if (restoredMana > 0)
            {
                vitalsPanel?.ShowFeedback(string.Concat("Potion: +", restoredMana.ToString(), " MP"), true);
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
        }
    }
}
