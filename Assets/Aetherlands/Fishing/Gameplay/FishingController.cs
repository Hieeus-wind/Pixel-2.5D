using System;
using System.Collections.Generic;
using Aetherlands.Coast;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Aetherlands.Fishing
{
    /// <summary>
    /// Local gameplay controller for Stardew Valley-style coastal fishing.
    /// Attaches to the traveler (or a sibling with references wired), blocks TravelerMotor
    /// while actively fishing, drives world visuals and pixel-art UI overlay, and exposes
    /// clean read-only state and events for multiplayer synchronization.
    /// </summary>
    public sealed class FishingController : MonoBehaviour
    {
        [Header("Configuration")]
        public FishingConfig config;
        public int randomSeed = 0;

        [Header("Scene References (Optional — auto-resolved if null)")]
        public TravelerMotor travelerMotor;
        public FishingWorldVisuals worldVisuals;
        public FishingOverlayView overlayView;

        [Header("Behavior")]
        public bool enableLocalInput = true;
        public bool blockTravelerMotorWhileFishing = true;
        public bool requireEquippedRod;

        const float LowManaPromptDuration = 1.8f;

        FishingConfig runtimeFallbackConfig;
        FishingFlowMachine machine;
        List<FishSpec> cachedSpecs;
        TravelerHeldItemView heldItemView;
        TravelerView travelerView;

        Vector3 facingDirection = Vector3.back;
        Vector3 previousPosition;
        Vector3 castOriginWorld;
        Vector3 castTargetWorld;
        Vector3 currentBobberWorld;
        bool canCastNow;
        float lowManaPromptTimer;

        bool wasHoldingAction;
        bool isHoldingActionThisFrame;
        bool mousePressBlockedByUi;
        bool mousePressBlockedByNonWater;
        bool motorWasEnabledBeforeFishing;
        bool motorLockedByFishing;

        static readonly List<RaycastResult> UiRaycastBuffer = new List<RaycastResult>(8);
        static PointerEventData cachedPointerEventData;
        static EventSystem cachedPointerEventSystem;

        public bool IsFishingRodEquipped { get; set; } = true;
        public Func<bool> TryConsumeCastMana { get; set; }
        public bool IsEffectiveRodReady => !requireEquippedRod || IsFishingRodEquipped;
        public bool IsLowManaPromptActive => lowManaPromptTimer > 0f;

        /// <summary>
        /// Forwarding static hooks to FishingRules.IsNightProvider / IsRainyProvider so external
        /// controllers (such as CoastalGameHudController) can bind night/weather ecology without
        /// adding cyclic assembly references to Aetherlands.Fishing.
        /// </summary>
        public static Func<bool> IsNightProvider
        {
            get => FishingRules.IsNightProvider;
            set => FishingRules.IsNightProvider = value;
        }

        public static Func<bool> IsRainyProvider
        {
            get => FishingRules.IsRainyProvider;
            set => FishingRules.IsRainyProvider = value;
        }

        public FishingState State => machine != null ? machine.State : FishingState.Idle;
        public bool IsFishing => machine != null && machine.IsFishing;
        public float CastPower => machine != null ? machine.CastPower : 0f;
        public Vector3 BobberWorldPosition => currentBobberWorld;
        public string LastCaughtFishId => machine != null && machine.HasLastCatch ? machine.LastCatch.Species.Id : string.Empty;
        public int CatchCount => machine != null ? machine.CatchCount : 0;
        public bool LastCatchWasPerfect => machine != null && machine.HasLastCatch && machine.LastCatch.IsPerfect;
        public bool IsBiteCueActive => machine != null && machine.IsBiteCueActive;
        public bool CanCastNow => canCastNow;
        public Vector3 FacingDirection => facingDirection;
        public FishingMinigameSession ActiveMinigame => machine != null ? machine.ActiveMinigame : null;

        public event Action<FishingState, FishingState> OnStateChanged;
        public event Action<CaughtFishResult> OnFishCaught;
        public event Action<FishSpec> OnFishEscaped;

        FishingConfig ActiveConfig
        {
            get
            {
                if (config != null) return config;
                if (runtimeFallbackConfig == null)
                {
                    runtimeFallbackConfig = FishingConfig.CreateRuntimeDefault();
                }

                return runtimeFallbackConfig;
            }
        }

        void Awake()
        {
            if (travelerMotor == null)
            {
                travelerMotor = GetComponent<TravelerMotor>();
            }

            travelerView = travelerMotor != null && travelerMotor.view != null
                ? travelerMotor.view
                : GetComponent<TravelerView>();
            if (travelerView == null)
            {
                travelerView = GetComponentInChildren<TravelerView>();
            }

            EnsureHeldItemView();

            if (worldVisuals == null)
            {
                worldVisuals = GetComponentInChildren<FishingWorldVisuals>();
                if (worldVisuals == null)
                {
                    var visualsGo = new GameObject("FishingWorldVisuals");
                    visualsGo.transform.SetParent(transform, false);
                    worldVisuals = visualsGo.AddComponent<FishingWorldVisuals>();
                }
            }

            if (overlayView == null && enableLocalInput)
            {
                overlayView = GetComponentInChildren<FishingOverlayView>();
                if (overlayView == null)
                {
                    var overlayGo = new GameObject("FishingOverlayView");
                    overlayGo.transform.SetParent(transform, false);
                    overlayView = overlayGo.AddComponent<FishingOverlayView>();
                }
            }

            previousPosition = transform.position;
            InitializeMachine();
        }

        void InitializeMachine()
        {
            FishingConfig cfg = ActiveConfig;
            cachedSpecs = cfg.BuildSpecList();
            int seed = randomSeed != 0 ? randomSeed : Environment.TickCount ^ GetInstanceID();
            machine = new FishingFlowMachine(cfg.ToRules(), cachedSpecs, new SeededFishingRandom(seed));
            machine.OnStateChanged += HandleStateChanged;
            machine.OnFishCaught += HandleFishCaught;
            machine.OnFishEscaped += HandleFishEscaped;
        }

        void Update()
        {
            if (machine == null) return;

            UpdateFacingDirection();

            // Remote proxy travelers do not run local water detection, input, or local presentation;
            // their world visuals are driven via FishingWorldVisuals.ApplyRemoteState(...).
            if (!enableLocalInput)
            {
                return;
            }

            if (lowManaPromptTimer > 0f)
            {
                lowManaPromptTimer = Mathf.Max(0f, lowManaPromptTimer - Time.deltaTime);
            }

            FishingConfig cfg = ActiveConfig;
            if (machine.State == FishingState.Idle)
            {
                canCastNow = CoastalWaterSpotDetector.TryFindWaterSpot(
                    transform.position,
                    facingDirection,
                    0.5f,
                    cfg,
                    out _);
            }

            ReadLocalInput(out bool isHolding, out bool pressedThisFrame, out bool releasedThisFrame, out bool cancelPressed);
            isHoldingActionThisFrame = isHolding;

            if (cancelPressed && machine.IsFishing)
            {
                machine.Cancel();
            }
            else
            {
                switch (machine.State)
                {
                    case FishingState.Idle:
                        if (pressedThisFrame && canCastNow)
                        {
                            TryBeginCastCharge(true);
                        }
                        break;

                    case FishingState.ChargingCast:
                        if (!IsEffectiveRodReady)
                        {
                            machine.Cancel();
                            break;
                        }

                        if (releasedThisFrame)
                        {
                            if (CoastalWaterSpotDetector.TryFindWaterSpot(
                                    transform.position,
                                    facingDirection,
                                    machine.CastPower,
                                    cfg,
                                    out castTargetWorld))
                            {
                                castOriginWorld = GetRodTipWorldPosition();
                                currentBobberWorld = castOriginWorld;
                                machine.ReleaseCast();
                            }
                            else
                            {
                                machine.Cancel();
                            }
                        }
                        break;

                    case FishingState.WaitingForBite:
                        if (pressedThisFrame)
                        {
                            machine.PressHook();
                        }
                        break;
                }
            }

            machine.Step(isHolding, Time.deltaTime);
            UpdateBobberPosition(cfg);
            UpdatePresentation(cfg);
        }

        /// <summary>
        /// Attempts to start charging a cast, enforcing the equipped-rod gate and optional
        /// cast mana cost hook. Returns true if the controller transitioned into ChargingCast.
        /// </summary>
        public bool TryBeginCastCharge(bool hasWaterSpot)
        {
            if (machine == null)
            {
                InitializeMachine();
            }

            if (machine.State != FishingState.Idle || !hasWaterSpot)
            {
                return false;
            }

            if (!IsEffectiveRodReady)
            {
                return false;
            }

            if (TryConsumeCastMana != null && !TryConsumeCastMana())
            {
                lowManaPromptTimer = LowManaPromptDuration;
                return false;
            }

            lowManaPromptTimer = 0f;
            return machine.BeginCharge(true);
        }

        /// <summary>
        /// Cancels an in-progress cast charge if the Fishing Rod is no longer effectively equipped.
        /// </summary>
        public bool CancelChargeIfRodUnequipped()
        {
            if (machine != null && machine.State == FishingState.ChargingCast && !IsEffectiveRodReady)
            {
                machine.Cancel();
                return true;
            }

            return false;
        }

        void ReadLocalInput(out bool isHolding, out bool pressedThisFrame, out bool releasedThisFrame, out bool cancelPressed)
        {
            isHolding = false;
            cancelPressed = false;
            if (Aetherlands.Coast.TravelerKeyboard.EditingChat)
            {
                pressedThisFrame = releasedThisFrame = wasHoldingAction = false;
                mousePressBlockedByUi = false;
                mousePressBlockedByNonWater = false;
                return;
            }

            bool keyboardHolding = false;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.spaceKey.isPressed || keyboard.eKey.isPressed)
                {
                    keyboardHolding = true;
                    isHolding = true;
                }

                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    cancelPressed = true;
                }
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                bool leftPressed = mouse.leftButton.isPressed;
                bool leftJustPressed = mouse.leftButton.wasPressedThisFrame || (leftPressed && !wasHoldingAction && !mousePressBlockedByUi && !mousePressBlockedByNonWater);

                if (!leftPressed)
                {
                    mousePressBlockedByUi = false;
                    mousePressBlockedByNonWater = false;
                }
                else if (leftJustPressed)
                {
                    if (IsPointerOverUi(mouse))
                    {
                        mousePressBlockedByUi = true;
                    }
                    else if (machine != null && machine.State == FishingState.Idle && !keyboardHolding)
                    {
                        // When starting a cast via mouse click, require clicking toward a valid water spot
                        // so clicking dry land, buildings, or random screen areas never starts charging.
                        if (TryResolveMouseWaterDirection(mouse, out Vector3 waterDir))
                        {
                            facingDirection = waterDir;
                            canCastNow = true;
                        }
                        else
                        {
                            mousePressBlockedByNonWater = true;
                        }
                    }
                }

                if (leftPressed && !mousePressBlockedByUi && !mousePressBlockedByNonWater)
                {
                    isHolding = true;
                }

                if (mouse.rightButton.wasPressedThisFrame && !IsPointerOverUi(mouse))
                {
                    cancelPressed = true;
                }
            }

            pressedThisFrame = isHolding && !wasHoldingAction;
            releasedThisFrame = !isHolding && wasHoldingAction;
            wasHoldingAction = isHolding;
        }

        static bool IsPointerOverUi(Mouse mouse)
        {
            EventSystem es = EventSystem.current;
            if (es == null)
            {
                return false;
            }

            if (es.IsPointerOverGameObject())
            {
                return true;
            }

            if (mouse == null)
            {
                return false;
            }

            if (cachedPointerEventData == null || cachedPointerEventSystem != es)
            {
                cachedPointerEventData = new PointerEventData(es);
                cachedPointerEventSystem = es;
            }

            cachedPointerEventData.position = mouse.position.ReadValue();
            UiRaycastBuffer.Clear();
            es.RaycastAll(cachedPointerEventData, UiRaycastBuffer);
            bool hitUi = UiRaycastBuffer.Count > 0;
            UiRaycastBuffer.Clear();
            return hitUi;
        }

        bool TryResolveMouseWaterDirection(Mouse mouse, out Vector3 waterDirection)
        {
            waterDirection = facingDirection;
            if (mouse == null)
            {
                return false;
            }

            Camera cam = Camera.main;
            if (cam == null)
            {
                return false;
            }

            FishingConfig cfg = ActiveConfig;
            Vector2 screenPos = mouse.position.ReadValue();
            Ray ray = cam.ScreenPointToRay(screenPos);
            Plane groundPlane = new Plane(Vector3.up, new Vector3(0f, transform.position.y, 0f));
            if (!groundPlane.Raycast(ray, out float enter) || enter <= 0f)
            {
                return false;
            }

            Vector3 hitPoint = ray.GetPoint(enter);
            Vector3 delta = hitPoint - transform.position;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist < 0.35f)
            {
                return false;
            }

            Vector3 dir = delta / dist;
            // Require the clicked spot (or a cast along that exact clicked direction) to actually hit water,
            // and require the clicked point itself to be over water or near the water line along that ray.
            if (!CoastalWaterSpotDetector.TryFindWaterSpot(transform.position, dir, 0.5f, cfg, out Vector3 detectedWater))
            {
                return false;
            }

            // Ensure the player actually clicked out over the water (not on dry ground behind/beside the shore).
            float waterDist = Vector3.Distance(
                new Vector3(transform.position.x, 0f, transform.position.z),
                new Vector3(detectedWater.x, 0f, detectedWater.z));
            if (dist + 0.65f < waterDist)
            {
                return false;
            }

            waterDirection = dir;
            return true;
        }

        void UpdateFacingDirection()
        {
            if (machine != null && machine.IsFishing)
            {
                previousPosition = transform.position;
                return;
            }

            if (enableLocalInput && !Aetherlands.Coast.TravelerKeyboard.EditingChat)
            {
                var keys = Keyboard.current;
                if (keys != null)
                {
                    float ix = 0f;
                    float iz = 0f;
                    if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) ix -= 1f;
                    if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) ix += 1f;
                    if (keys.sKey.isPressed || keys.downArrowKey.isPressed) iz -= 1f;
                    if (keys.wKey.isPressed || keys.upArrowKey.isPressed) iz += 1f;

                    if (ix * ix + iz * iz > 0.01f)
                    {
                        facingDirection = Mathf.Abs(ix) > Mathf.Abs(iz)
                            ? (ix > 0f ? Vector3.right : Vector3.left)
                            : (iz > 0f ? Vector3.forward : Vector3.back);
                        previousPosition = transform.position;
                        return;
                    }
                }
            }

            Vector3 delta = transform.position - previousPosition;
            delta.y = 0f;
            if (delta.sqrMagnitude > 0.0001f)
            {
                facingDirection = Mathf.Abs(delta.x) > Mathf.Abs(delta.z)
                    ? (delta.x > 0f ? Vector3.right : Vector3.left)
                    : (delta.z > 0f ? Vector3.forward : Vector3.back);
            }
            else if (travelerView != null)
            {
                facingDirection = TravelerView.WorldDirectionFromFacing(travelerView.CurrentFacing);
            }

            previousPosition = transform.position;
        }

        void UpdateBobberPosition(FishingConfig cfg)
        {
            switch (machine.State)
            {
                case FishingState.Casting:
                {
                    float t = machine.CastProgress;
                    Vector3 flat = Vector3.Lerp(castOriginWorld, castTargetWorld, t);
                    float arc = 4f * t * (1f - t) * cfg.castArcHeight;
                    currentBobberWorld = new Vector3(flat.x, flat.y + arc, flat.z);
                    break;
                }

                case FishingState.WaitingForBite:
                case FishingState.HookedMinigame:
                    currentBobberWorld = castTargetWorld;
                    break;

                default:
                    currentBobberWorld = GetRodTipWorldPosition();
                    break;
            }
        }

        void UpdatePresentation(FishingConfig cfg)
        {
            float fishPullTension = ComputeFishPullTension();

            if (EnsureHeldItemView())
            {
                Vector3 animDirection = facingDirection;
                if (machine.State == FishingState.Casting ||
                    machine.State == FishingState.WaitingForBite ||
                    machine.State == FishingState.HookedMinigame)
                {
                    Vector3 toBobber = castTargetWorld - transform.position;
                    toBobber.y = 0f;
                    if (toBobber.sqrMagnitude > 0.001f)
                    {
                        animDirection = toBobber;
                    }
                }

                heldItemView.SetFishingAnimation(
                    (int)machine.State,
                    machine.CastPower,
                    isHoldingActionThisFrame,
                    machine.IsBiteCueActive,
                    fishPullTension,
                    animDirection);
                heldItemView.SyncPoseImmediate(Time.deltaTime);
            }

            if (worldVisuals != null)
            {
                worldVisuals.UpdateVisuals(
                    machine.State,
                    GetRodTipWorldPosition(),
                    currentBobberWorld,
                    transform.position + Vector3.up * 1.65f,
                    cfg.waterSurfaceY,
                    machine.IsBiteCueActive,
                    Time.time,
                    fishPullTension);
            }

            if (overlayView != null && enableLocalInput)
            {
                if (machine.State == FishingState.Idle && lowManaPromptTimer > 0f)
                {
                    overlayView.UpdatePrompt(true, FishingOverlayView.LowManaPrompt, isWarning: true);
                }
                else if (machine.State == FishingState.Idle && canCastNow)
                {
                    if (IsEffectiveRodReady)
                    {
                        overlayView.UpdatePrompt(true, FishingOverlayView.DefaultCastPrompt, FishingPixelArt.Cream);
                    }
                    else
                    {
                        overlayView.UpdatePrompt(true, FishingOverlayView.EquipRodPrompt, FishingPixelArt.LanternGlow);
                    }
                }
                else
                {
                    overlayView.UpdatePrompt(false);
                }

                overlayView.UpdateCastGauge(machine.State == FishingState.ChargingCast, machine.CastPower);

                if (machine.State == FishingState.HookedMinigame && machine.ActiveMinigame != null)
                {
                    FishSpeciesDefinition def = cfg.FindSpeciesById(machine.ActiveMinigame.Fish.Id);
                    overlayView.UpdateMinigame(machine.ActiveMinigame, def);
                }
                else
                {
                    overlayView.UpdateMinigame(null, null);
                }
            }
        }

        public Vector3 GetRodTipWorldPosition()
        {
            if (EnsureHeldItemView() && heldItemView.TryGetRodTipWorldPosition(out Vector3 rodTip))
            {
                return rodTip;
            }

            return transform.position + new Vector3(facingDirection.x * 0.45f, 1.05f, facingDirection.z * 0.45f);
        }

        bool EnsureHeldItemView()
        {
            if (heldItemView != null)
            {
                return true;
            }

            heldItemView = GetComponent<TravelerHeldItemView>();
            if (heldItemView == null)
            {
                heldItemView = GetComponentInParent<TravelerHeldItemView>();
            }
            if (heldItemView == null)
            {
                heldItemView = GetComponentInChildren<TravelerHeldItemView>();
            }

            return heldItemView != null;
        }

        float ComputeFishPullTension()
        {
            if (machine == null || machine.State != FishingState.HookedMinigame)
            {
                return 0f;
            }

            FishingMinigameSession minigame = machine.ActiveMinigame;
            if (minigame == null)
            {
                return 0.5f;
            }

            float velocityFactor = Mathf.Clamp01(Mathf.Abs(minigame.FishVelocity) * 1.35f);
            float offBarBonus = minigame.IsOverlapping ? 0f : 0.45f;
            float slackBonus = isHoldingActionThisFrame ? 0f : 0.22f;
            return Mathf.Clamp01(0.18f + velocityFactor * 0.55f + offBarBonus + slackBonus);
        }

        void HandleStateChanged(FishingState previous, FishingState next)
        {
            UpdateMotorLock(next != FishingState.Idle);

            if (next == FishingState.ChargingCast && travelerView != null)
            {
                travelerView.SetFacing(TravelerView.FacingFromWorldDirection(facingDirection));
            }

            if (overlayView != null && enableLocalInput && next == FishingState.Idle)
            {
                overlayView.HideToast();
            }

            OnStateChanged?.Invoke(previous, next);
        }

        void HandleFishCaught(CaughtFishResult result)
        {
            if (overlayView != null && enableLocalInput)
            {
                FishSpeciesDefinition def = ActiveConfig.FindSpeciesById(result.Species.Id);
                overlayView.ShowCaughtToast(result, def, machine.CatchCount);
            }

            OnFishCaught?.Invoke(result);
        }

        void HandleFishEscaped(FishSpec species)
        {
            if (overlayView != null && enableLocalInput)
            {
                overlayView.ShowEscapedToast(species, machine.CatchCount);
            }

            OnFishEscaped?.Invoke(species);
        }

        void UpdateMotorLock(bool shouldLock)
        {
            if (!blockTravelerMotorWhileFishing || travelerMotor == null) return;

            if (shouldLock && !motorLockedByFishing)
            {
                motorWasEnabledBeforeFishing = travelerMotor.enabled;
                if (motorWasEnabledBeforeFishing)
                {
                    travelerMotor.enabled = false;
                }

                motorLockedByFishing = true;
            }
            else if (!shouldLock && motorLockedByFishing)
            {
                if (motorWasEnabledBeforeFishing)
                {
                    travelerMotor.enabled = true;
                }

                motorLockedByFishing = false;
            }
        }

        void OnDisable()
        {
            lowManaPromptTimer = 0f;
            isHoldingActionThisFrame = false;
            UpdateMotorLock(false);
            if (heldItemView != null)
            {
                heldItemView.SetFishingAnimation((int)FishingState.Idle, 0f, false, false, 0f, facingDirection);
            }
            if (worldVisuals != null) worldVisuals.HideAll();
            if (overlayView != null) overlayView.HideAll();
        }

        void OnDestroy()
        {
            UpdateMotorLock(false);

            if (machine != null)
            {
                machine.OnStateChanged -= HandleStateChanged;
                machine.OnFishCaught -= HandleFishCaught;
                machine.OnFishEscaped -= HandleFishEscaped;
            }

            if (runtimeFallbackConfig != null)
            {
                if (runtimeFallbackConfig.species != null)
                {
                    for (int i = 0; i < runtimeFallbackConfig.species.Count; i++)
                    {
                        if (runtimeFallbackConfig.species[i] != null)
                        {
                            if (Application.isPlaying)
                            {
                                Destroy(runtimeFallbackConfig.species[i]);
                            }
                            else
                            {
                                DestroyImmediate(runtimeFallbackConfig.species[i]);
                            }
                        }
                    }
                }

                if (Application.isPlaying)
                {
                    Destroy(runtimeFallbackConfig);
                }
                else
                {
                    DestroyImmediate(runtimeFallbackConfig);
                }

                runtimeFallbackConfig = null;
            }
        }
    }
}
