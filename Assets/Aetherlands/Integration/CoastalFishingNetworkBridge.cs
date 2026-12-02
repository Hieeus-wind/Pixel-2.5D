using Aetherlands.Coast;
using Aetherlands.Fishing;
using Aetherlands.Networking;
using UnityEngine;
using FishingStateEnum = Aetherlands.Fishing.FishingState;

namespace Aetherlands.Integration
{
    /// <summary>
    /// Lightweight runtime bridge connecting FishingController / FishingWorldVisuals / TravelerHeldItemView
    /// with NetworkedTraveler in Photon Fusion 2 Shared Mode.
    /// Enables local fishing input only when Object.HasStateAuthority and drives
    /// remote proxy bobber/line/ripple/rod-animation visuals via TravelerHeldItemView &amp; FishingWorldVisuals.
    /// </summary>
    public sealed class CoastalFishingNetworkBridge : MonoBehaviour, IFishingStateProvider, IFishingStateReceiver
    {
        private const float DefaultWaterSurfaceY = -2.0f;

        [SerializeField] private NetworkedTraveler networkedTraveler;
        [SerializeField] private FishingController fishingController;
        [SerializeField] private FishingWorldVisuals worldVisuals;

        private TravelerHeldItemView _heldItemView;
        private TravelerView _travelerView;
        private bool _authorityResolved;
        private bool _isLocalAuthority;
        private bool _hasRemoteState;
        private byte _remoteFishingState;
        private byte _lastAppliedRemoteState = byte.MaxValue;
        private float _remoteChargeTimer;
        private Vector3 _remoteBobberTarget;

        public byte FishingState => fishingController != null
            ? (byte)fishingController.State
            : (byte)FishingStateEnum.Idle;

        public Vector3 BobberTarget => fishingController != null
            ? fishingController.BobberWorldPosition
            : transform.position;

        private void Awake()
        {
            CacheReferences();

            if (networkedTraveler != null)
            {
                networkedTraveler.SetFishingBridge(this, this);

                if (fishingController != null)
                {
                    fishingController.enableLocalInput = false;
                }
            }
        }

        private void Update()
        {
            if (networkedTraveler == null)
            {
                return;
            }

            if (networkedTraveler.Object == null || !networkedTraveler.Object.IsValid)
            {
                return;
            }

            bool hasAuthority = networkedTraveler.Object.HasStateAuthority;
            if (!_authorityResolved || _isLocalAuthority != hasAuthority)
            {
                _authorityResolved = true;
                _isLocalAuthority = hasAuthority;
                ApplyAuthorityConfiguration(hasAuthority);
            }

            if (!_isLocalAuthority && _hasRemoteState)
            {
                if (_remoteFishingState == (byte)FishingStateEnum.ChargingCast)
                {
                    _remoteChargeTimer += Time.deltaTime * 1.15f;
                }
                else
                {
                    _remoteChargeTimer = 0f;
                }

                if (_remoteFishingState != (byte)FishingStateEnum.Idle || _lastAppliedRemoteState != _remoteFishingState)
                {
                    ApplyRemoteVisualsNow();
                }
            }
        }

        public void ApplyRemoteFishingState(byte fishingState, Vector3 bobberTarget)
        {
            if (fishingState != _remoteFishingState && fishingState == (byte)FishingStateEnum.ChargingCast)
            {
                _remoteChargeTimer = 0f;
            }

            _remoteFishingState = fishingState;
            _remoteBobberTarget = bobberTarget;
            _hasRemoteState = true;

            if (_authorityResolved && _isLocalAuthority)
            {
                return;
            }

            ApplyRemoteVisualsNow();
        }

        private void OnDisable()
        {
            if (!_isLocalAuthority)
            {
                TravelerHeldItemView heldView = ResolveHeldItemView();
                if (heldView != null)
                {
                    heldView.SetFishingAnimation((int)FishingStateEnum.Idle, 0f, false, false, 0f, Vector3.back);
                }

                FishingWorldVisuals visuals = ResolveWorldVisuals();
                if (visuals != null)
                {
                    visuals.HideAll();
                }
            }
        }

        private void OnDestroy()
        {
            if (networkedTraveler != null)
            {
                networkedTraveler.SetFishingBridge(null, null);
            }
        }

        private void CacheReferences()
        {
            if (networkedTraveler == null)
            {
                networkedTraveler = GetComponent<NetworkedTraveler>();
            }

            if (fishingController == null)
            {
                fishingController = GetComponent<FishingController>();
            }

            if (worldVisuals == null)
            {
                worldVisuals = GetComponentInChildren<FishingWorldVisuals>();
            }

            if (_heldItemView == null)
            {
                _heldItemView = GetComponent<TravelerHeldItemView>();
            }

            if (_travelerView == null)
            {
                _travelerView = GetComponent<TravelerView>();
                if (_travelerView == null)
                {
                    _travelerView = GetComponentInChildren<TravelerView>();
                }
            }
        }

        private void ApplyAuthorityConfiguration(bool hasAuthority)
        {
            if (fishingController == null)
            {
                return;
            }

            if (hasAuthority)
            {
                if (fishingController.overlayView == null)
                {
                    FishingOverlayView existingOverlay = GetComponentInChildren<FishingOverlayView>();
                    if (existingOverlay == null)
                    {
                        GameObject overlayGo = new GameObject("FishingOverlayView");
                        overlayGo.transform.SetParent(transform, false);
                        existingOverlay = overlayGo.AddComponent<FishingOverlayView>();
                    }

                    fishingController.overlayView = existingOverlay;
                }

                fishingController.enableLocalInput = true;
            }
            else
            {
                fishingController.enableLocalInput = false;
                if (fishingController.overlayView != null)
                {
                    fishingController.overlayView.HideAll();
                }

                if (_hasRemoteState)
                {
                    ApplyRemoteVisualsNow();
                }
            }
        }

        private void ApplyRemoteVisualsNow()
        {
            _lastAppliedRemoteState = _remoteFishingState;

            FishingStateEnum remoteStateEnum = (FishingStateEnum)_remoteFishingState;
            Vector3 castDir = Vector3.zero;
            if (remoteStateEnum == FishingStateEnum.Casting ||
                remoteStateEnum == FishingStateEnum.WaitingForBite ||
                remoteStateEnum == FishingStateEnum.HookedMinigame)
            {
                castDir = _remoteBobberTarget - transform.position;
                castDir.y = 0f;
            }

            if (castDir.sqrMagnitude < 0.001f)
            {
                castDir = _travelerView != null
                    ? TravelerView.WorldDirectionFromFacing(_travelerView.CurrentFacing)
                    : Vector3.back;
            }

            float remoteCastPower = _remoteFishingState == (byte)FishingStateEnum.ChargingCast
                ? Mathf.PingPong(_remoteChargeTimer, 1f)
                : 0f;
            bool isHooked = _remoteFishingState == (byte)FishingStateEnum.HookedMinigame;
            bool remoteReelHeld = isHooked && Mathf.Sin(Time.time * 2.2f) > -0.25f;
            float remoteTension = isHooked ? (remoteReelHeld ? 0.55f : 0.8f) : 0f;

            TravelerHeldItemView heldView = ResolveHeldItemView();
            if (heldView != null)
            {
                heldView.SetFishingAnimation(
                    _remoteFishingState,
                    remoteCastPower,
                    remoteReelHeld,
                    false,
                    remoteTension,
                    castDir);
                heldView.SyncPoseImmediate(Time.deltaTime);
            }

            FishingWorldVisuals visuals = ResolveWorldVisuals();
            if (visuals == null)
            {
                return;
            }

            Vector3 rodTip;
            if (heldView != null && heldView.TryGetRodTipWorldPosition(out Vector3 exactTip))
            {
                rodTip = exactTip;
            }
            else if (fishingController != null)
            {
                rodTip = fishingController.GetRodTipWorldPosition();
            }
            else
            {
                rodTip = transform.position + Vector3.up * 1.05f;
            }

            float waterSurfaceY = fishingController != null && fishingController.config != null
                ? fishingController.config.waterSurfaceY
                : DefaultWaterSurfaceY;

            visuals.ApplyRemoteState(_remoteFishingState, rodTip, _remoteBobberTarget, waterSurfaceY, remoteTension);
        }

        private TravelerHeldItemView ResolveHeldItemView()
        {
            if (_heldItemView != null)
            {
                return _heldItemView;
            }

            _heldItemView = GetComponent<TravelerHeldItemView>();
            if (_heldItemView == null)
            {
                _heldItemView = GetComponentInChildren<TravelerHeldItemView>();
            }

            return _heldItemView;
        }

        private FishingWorldVisuals ResolveWorldVisuals()
        {
            if (worldVisuals != null)
            {
                return worldVisuals;
            }

            if (fishingController != null && fishingController.worldVisuals != null)
            {
                worldVisuals = fishingController.worldVisuals;
                return worldVisuals;
            }

            worldVisuals = GetComponentInChildren<FishingWorldVisuals>();
            return worldVisuals;
        }
    }
}
