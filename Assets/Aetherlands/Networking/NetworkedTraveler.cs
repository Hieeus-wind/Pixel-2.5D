using System;
using Aetherlands.Character;
using Aetherlands.Coast;
using Fusion;
using UnityEngine;

namespace Aetherlands.Networking
{
    public enum AdminWorldCommandKind : byte
    {
        None = 0,
        BroadcastSystem = 1,
        KickPlayer = 2,
        MutePlayer = 3,
        UnmutePlayer = 4,
        ResetForestNodes = 5,
        RespawnEnemies = 6,
        ClearEncounterGrants = 7,
        SetWeather = 8
    }

    public struct SocialCommand : INetworkStruct
    {
        public int Kind;
        public PlayerRef Target;
        public NetworkBool Flag;
        public int OfferId;
        public NetworkString<_32> OfferedItemId;
        public int OfferedQty;
        public NetworkString<_32> RequestedItemId;
        public int RequestedQty;
        public NetworkString<_64> Body;
    }

    /// <summary>
    /// Shared Mode networked traveler avatar.
    /// Only State Authority writes Networked properties in FixedUpdateNetwork().
    /// Local player retains local TravelerMotor/TravelerKeyboard and CoastalCamera;
    /// remote proxies disable local input/camera and drive TravelerView from replicated state.
    /// </summary>
    public sealed class NetworkedTraveler : NetworkBehaviour
    {
        private const float TeleportSnapDistanceSqr = 16f;
        private const float MovementEpsilonSqr = 0.00001f;
        private const float DefaultNameplateHeight = 1.45f;

        [SerializeField] private CoastalSessionConfig sessionConfig;
        [SerializeField] private TravelerMotor motor;
        [SerializeField] private TravelerView view;
        [SerializeField] private CharacterController characterController;

        [Networked] public Vector3 NetworkPosition { get; set; }
        [Networked] public byte NetworkFacing { get; set; }
        [Networked] public NetworkBool NetworkIsMoving { get; set; }
        [Networked] public byte NetworkFishingState { get; set; }
        [Networked] public Vector3 NetworkBobberTarget { get; set; }
        [Networked] public NetworkString<_32> DisplayName { get; set; }
        [Networked] public int NetworkLevel { get; set; }
        [Networked] public NetworkString<_32> NetworkHeldItemId { get; set; }
        [Networked] public CharacterAppearanceNet NetworkAppearance { get; set; }

        public static event Action<NetworkedTraveler, string> OnAnyHeldItemChanged;
        public static event Action<NetworkedTraveler, bool> OnPeerDownedChanged;
        public static CharacterAppearanceData LocalPreferredAppearance = CharacterAppearanceData.CreateDefaultTraveler();

        [Networked] public SocialCommand Request { get; private set; }
        [Networked] public int RequestSequence { get; private set; }

        // Sequenced Forest Node harvest requests (replaces Fusion RPC; written ONLY by HasStateAuthority)
        [Networked] public int ForestHarvestSeq { get; private set; }
        [Networked] public int ForestHarvestSlot { get; private set; }
        [Networked] public int ForestHarvestMaxCharges { get; private set; }

        // Co-op Combat, Downed & Ally Revive state/requests (written ONLY by HasStateAuthority)
        [Networked] public NetworkBool IsDowned { get; set; }
        [Networked] public int CombatRequestSeq { get; private set; }
        [Networked] public byte CombatEnemySlot { get; private set; }
        [Networked] public short CombatDamage { get; private set; }
        [Networked] public int CombatAttackId { get; private set; }
        [Networked] public int ReviveRequestSeq { get; private set; }
        [Networked] public int ReviveTargetPlayerId { get; private set; }

        // Sequenced Admin world commands (written ONLY by HasStateAuthority)
        [Networked] public int AdminCmdSeq { get; private set; }
        [Networked] public byte AdminCmdKind { get; private set; }
        [Networked] public int AdminTargetPlayerId { get; private set; }
        [Networked] public NetworkString<_64> AdminArgText { get; private set; }

        public void Submit(SocialCommand command)
        {
            if (Object == null || !Object.IsValid || !HasStateAuthority) return;
            Request = command;
            RequestSequence++;
        }

        public bool RequestForestNodeHarvest(int slotIndex, int maxCharges)
        {
            if (Object == null || !Object.IsValid || !HasStateAuthority)
            {
                return false;
            }

            ForestHarvestSlot = slotIndex;
            ForestHarvestMaxCharges = Mathf.Clamp(maxCharges, 1, 250);
            ForestHarvestSeq++;
            return true;
        }

        public void SetDowned(bool downed)
        {
            if (Object == null || !Object.IsValid || !HasStateAuthority)
            {
                return;
            }

            IsDowned = downed;
        }

        public bool SubmitCombatHit(byte enemySlot, short damage, int attackId)
        {
            if (Object == null || !Object.IsValid || !HasStateAuthority || damage <= 0)
            {
                return false;
            }

            CombatEnemySlot = enemySlot;
            CombatDamage = damage;
            CombatAttackId = attackId;
            CombatRequestSeq++;
            return true;
        }

        public bool SubmitAllyRevive(int targetPlayerId)
        {
            if (Object == null || !Object.IsValid || !HasStateAuthority || targetPlayerId <= 0)
            {
                return false;
            }

            ReviveTargetPlayerId = targetPlayerId;
            ReviveRequestSeq++;
            return true;
        }

        public void SubmitAdminCommand(AdminWorldCommandKind kind, int targetPlayerId = 0, string argText = null)
        {
            if (Object == null || !Object.IsValid || !HasStateAuthority || kind == AdminWorldCommandKind.None)
            {
                return;
            }

            string cleanArg = string.IsNullOrEmpty(argText)
                ? string.Empty
                : (argText.Length > 60 ? argText.Substring(0, 60) : argText);

            AdminCmdKind = (byte)kind;
            AdminTargetPlayerId = targetPlayerId;
            AdminArgText = cleanArg;
            AdminCmdSeq++;
        }

        private IFishingStateProvider _fishingProvider;
        private IFishingStateReceiver _fishingReceiver;
        private CoastalCamera _boundCamera;
        private Transform _previousCameraTarget;
        private Camera _cachedMainCamera;

        private Transform _nameplateRoot;
        private TextMesh _nameplateText;
        private TextMesh _nameplateShadow;
        private NetworkString<_32> _lastRenderedName;
        private int _lastRenderedLevel = -1;
        private bool _lastRenderedIsMaster;
        private bool _nameplateInitialized;
        private bool _subscribedToProfile;
        private int _localLevel = 1;
        private string _localHeldItemId = string.Empty;
        private NetworkString<_32> _lastRenderedHeldItemId;
        private string _lastRenderedHeldItemIdString = string.Empty;
        private bool _heldItemInitialized;
        private ulong _lastRenderedAppearanceHash;
        private bool _appearanceInitialized;
        private bool _lastRenderedIsDowned;
        private bool _downedVisualInitialized;
        private TravelerHeldItemView _heldItemView;

        private Vector3 _lastAuthorityPosition;
        private byte _lastAuthorityFacing;
        private byte _lastAppliedFishingState = byte.MaxValue;
        private Vector3 _lastAppliedBobberTarget;
        private bool _interactionEnabled = true;

        public bool IsLocalTraveler => Object != null && Object.IsValid && Object.HasStateAuthority;
        public string CurrentHeldItemId => _lastRenderedHeldItemIdString;

        public void SetAppearance(CharacterAppearanceData appearance)
        {
            var sanitized = appearance.Sanitized();
            LocalPreferredAppearance = sanitized;
            if (Object != null && Object.IsValid && Object.HasStateAuthority)
            {
                NetworkAppearance = CharacterAppearanceNet.FromData(sanitized);
                RefreshAppearance(force: true);
            }
        }

        private void RefreshAppearance(bool force)
        {
            if (view == null || Object == null || !Object.IsValid)
            {
                return;
            }

            CharacterAppearanceNet net = NetworkAppearance;
            if (net.IsInitialized == 0)
            {
                return;
            }

            ulong hash = net.ComputeStableHash();
            if (!force && _appearanceInitialized && hash == _lastRenderedAppearanceHash)
            {
                return;
            }

            _lastRenderedAppearanceHash = hash;
            _appearanceInitialized = true;
            view.ApplyAppearance(net.ToData());
        }

        public void SetDisplayName(string rawName)
        {
            if (Object == null || !Object.IsValid || !Object.HasStateAuthority)
            {
                return;
            }

            string sanitized = CoastalPlayerProfile.SanitizeDisplayName(rawName, CoastalPlayerProfile.LocalDisplayName);
            DisplayName = sanitized;
        }

        public void ForceSnapLocalPosition(Vector3 worldPos)
        {
            CacheComponents();
            if (characterController != null)
            {
                bool wasEnabled = characterController.enabled;
                characterController.enabled = false;
                transform.position = worldPos;
                characterController.enabled = wasEnabled;
            }
            else
            {
                transform.position = worldPos;
            }

            _lastAuthorityPosition = worldPos;
            if (Object != null && Object.IsValid && Object.HasStateAuthority)
            {
                NetworkPosition = worldPos;
            }
        }

        public void SetLocalLevel(int level)
        {
            int clamped = Mathf.Max(1, level);
            _localLevel = clamped;

            if (Object == null || !Object.IsValid || !Object.HasStateAuthority)
            {
                return;
            }

            NetworkLevel = clamped;
        }

        public void SetLocalHeldItem(string itemId)
        {
            string normalized = string.IsNullOrEmpty(itemId) ? string.Empty : itemId;
            _localHeldItemId = normalized;

            if (Object == null || !Object.IsValid || !Object.HasStateAuthority)
            {
                return;
            }

            NetworkHeldItemId = normalized;
        }

        public void SetFishingBridge(IFishingStateProvider provider, IFishingStateReceiver receiver = null)
        {
            _fishingProvider = provider;
            _fishingReceiver = receiver;
        }

        public void BindCamera(CoastalCamera camera)
        {
            if (camera == null || !IsLocalTraveler)
            {
                return;
            }

            if (_boundCamera != camera)
            {
                _previousCameraTarget = camera.target;
            }

            _boundCamera = camera;
            _boundCamera.target = transform;
        }

        public void SetInteractionEnabled(bool enabled)
        {
            _interactionEnabled = enabled;
            if (motor != null && IsLocalTraveler)
            {
                motor.enabled = _interactionEnabled;
            }
        }

        public override void Spawned()
        {
            CacheComponents();

            if (Object.HasStateAuthority)
            {
                ConfigureAsLocalAuthority();
            }
            else
            {
                ConfigureAsRemoteProxy();
            }

            EnsureNameplate();
            RefreshNameplate(force: true);
            RefreshHeldItem(force: true);
            _downedVisualInitialized = false;
            _lastRenderedIsDowned = false;
            RefreshDownedState(force: true);
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            UnsubscribeProfileEvents();
            _heldItemInitialized = false;
            _lastRenderedHeldItemId = default;
            _lastRenderedHeldItemIdString = string.Empty;
            _downedVisualInitialized = false;
            _lastRenderedIsDowned = false;
            if (view != null)
            {
                view.SetDownedState(false);
            }
            ApplyHeldItemDownedVisibility(false);

            if (_boundCamera != null && _boundCamera.target == transform && _previousCameraTarget != null)
            {
                _boundCamera.target = _previousCameraTarget;
            }

            _boundCamera = null;
            _previousCameraTarget = null;
            _cachedMainCamera = null;
        }

        private void OnDestroy()
        {
            UnsubscribeProfileEvents();
        }

        public override void FixedUpdateNetwork()
        {
            if (!Object.HasStateAuthority)
            {
                return;
            }

            Vector3 currentPosition = transform.position;
            Vector3 delta = currentPosition - _lastAuthorityPosition;
            Vector2 planarDelta = new Vector2(delta.x, delta.z);
            bool moving = planarDelta.sqrMagnitude > MovementEpsilonSqr;

            if (moving)
            {
                _lastAuthorityFacing = EncodeFacing(planarDelta);
            }

            NetworkPosition = currentPosition;
            NetworkFacing = _lastAuthorityFacing;
            NetworkIsMoving = moving;

            if (_fishingProvider != null)
            {
                NetworkFishingState = _fishingProvider.FishingState;
                NetworkBobberTarget = _fishingProvider.BobberTarget;
            }

            _lastAuthorityPosition = currentPosition;
        }

        public override void Render()
        {
            if (Object == null || !Object.IsValid)
            {
                return;
            }

            RefreshNameplate(force: false);
            RefreshHeldItem(force: false);
            RefreshAppearance(force: false);
            RefreshDownedState(force: false);
            UpdateNameplateBillboard();

            if (Object.HasStateAuthority)
            {
                return;
            }

            Vector3 targetPos = NetworkPosition;
            Vector3 currentPos = transform.position;
            Vector3 offset = targetPos - currentPos;

            Vector3 nextPos;
            if (offset.sqrMagnitude > TeleportSnapDistanceSqr)
            {
                nextPos = targetPos;
            }
            else
            {
                float rate = sessionConfig != null ? sessionConfig.remoteInterpolationRate : 18f;
                float t = 1f - Mathf.Exp(-rate * Time.deltaTime);
                nextPos = Vector3.Lerp(currentPos, targetPos, t);
            }

            Vector3 frameDelta = nextPos - currentPos;
            transform.position = nextPos;

            if (view != null)
            {
                Vector2 facingIntent = DecodeFacingIntent(NetworkFacing);
                float visualDistance = NetworkIsMoving
                    ? Mathf.Max(new Vector2(frameDelta.x, frameDelta.z).magnitude, Time.deltaTime * 2.5f)
                    : 0f;
                view.Animate(facingIntent, visualDistance);
            }

            if (_fishingReceiver != null)
            {
                byte state = NetworkFishingState;
                Vector3 target = NetworkBobberTarget;
                if (state != _lastAppliedFishingState || (target - _lastAppliedBobberTarget).sqrMagnitude > 0.0001f)
                {
                    _lastAppliedFishingState = state;
                    _lastAppliedBobberTarget = target;
                    _fishingReceiver.ApplyRemoteFishingState(state, target);
                }
            }
        }

        public static byte EncodeFacing(Vector2 planarIntent)
        {
            if (Mathf.Abs(planarIntent.x) > Mathf.Abs(planarIntent.y))
            {
                return planarIntent.x > 0f ? (byte)2 : (byte)3;
            }

            return planarIntent.y > 0f ? (byte)1 : (byte)0;
        }

        public static Vector2 DecodeFacingIntent(byte facing)
        {
            switch (facing)
            {
                case 1: return Vector2.up;
                case 2: return Vector2.right;
                case 3: return Vector2.left;
                default: return Vector2.down;
            }
        }

        private void CacheComponents()
        {
            if (motor == null) motor = GetComponent<TravelerMotor>();
            if (view == null) view = GetComponent<TravelerView>();
            if (characterController == null) characterController = GetComponent<CharacterController>();
            if (_heldItemView == null) _heldItemView = GetComponent<TravelerHeldItemView>();
            if (_fishingProvider == null) _fishingProvider = GetComponentInChildren<IFishingStateProvider>();
            if (_fishingReceiver == null) _fishingReceiver = GetComponentInChildren<IFishingStateReceiver>();
        }

        private void ConfigureAsLocalAuthority()
        {
            if (characterController != null)
            {
                characterController.enabled = true;
            }

            if (motor != null)
            {
                motor.enabled = _interactionEnabled;
            }

            _lastAuthorityPosition = transform.position;
            _lastAuthorityFacing = 0;

            NetworkPosition = _lastAuthorityPosition;
            NetworkFacing = 0;
            NetworkIsMoving = false;
            DisplayName = CoastalPlayerProfile.LocalDisplayName;
            NetworkLevel = Mathf.Max(1, _localLevel);
            NetworkHeldItemId = _localHeldItemId;
            IsDowned = false;
            NetworkAppearance = CharacterAppearanceNet.FromData(LocalPreferredAppearance);
            RefreshAppearance(force: true);

            if (!_subscribedToProfile)
            {
                CoastalPlayerProfile.OnLocalDisplayNameChanged += HandleLocalDisplayNameChanged;
                _subscribedToProfile = true;
            }

            if (_fishingProvider != null)
            {
                NetworkFishingState = _fishingProvider.FishingState;
                NetworkBobberTarget = _fishingProvider.BobberTarget;
            }
        }

        private void ConfigureAsRemoteProxy()
        {
            if (motor != null)
            {
                motor.enabled = false;
            }

            if (characterController != null)
            {
                characterController.enabled = false;
            }

            transform.position = NetworkPosition;
            if (view != null)
            {
                view.Animate(DecodeFacingIntent(NetworkFacing), 0f);
            }
        }

        private void HandleLocalDisplayNameChanged(string sanitizedName)
        {
            if (Object != null && Object.IsValid && Object.HasStateAuthority)
            {
                DisplayName = sanitizedName;
            }
        }

        private void UnsubscribeProfileEvents()
        {
            if (_subscribedToProfile)
            {
                CoastalPlayerProfile.OnLocalDisplayNameChanged -= HandleLocalDisplayNameChanged;
                _subscribedToProfile = false;
            }
        }

        private void EnsureNameplate()
        {
            if (_nameplateRoot != null)
            {
                return;
            }

            float height = ComputeNameplateHeight();
            GameObject rootGo = new GameObject("Nameplate");
            rootGo.transform.SetParent(transform, false);
            rootGo.transform.localPosition = new Vector3(0f, height, 0f);
            _nameplateRoot = rootGo.transform;

            GameObject shadowGo = new GameObject("Shadow");
            shadowGo.transform.SetParent(_nameplateRoot, false);
            shadowGo.transform.localPosition = new Vector3(0.02f, -0.02f, 0.01f);
            _nameplateShadow = ConfigureNameplateTextMesh(shadowGo, new Color(0.06f, 0.08f, 0.12f, 0.9f), 99);

            GameObject labelGo = new GameObject("Label");
            labelGo.transform.SetParent(_nameplateRoot, false);
            labelGo.transform.localPosition = Vector3.zero;
            _nameplateText = ConfigureNameplateTextMesh(labelGo, new Color(0.98f, 0.95f, 0.86f, 1f), 100);
        }

        private static TextMesh ConfigureNameplateTextMesh(GameObject go, Color color, int sortingOrder)
        {
            TextMesh mesh = go.AddComponent<TextMesh>();
            mesh.anchor = TextAnchor.LowerCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.characterSize = 0.055f;
            mesh.fontSize = 36;
            mesh.fontStyle = FontStyle.Bold;
            mesh.richText = false;
            mesh.color = color;

            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sortingOrder = sortingOrder;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            return mesh;
        }

        private float ComputeNameplateHeight()
        {
            if (view != null && view.portrait != null && view.portrait.sprite != null)
            {
                float spriteTop = view.portrait.transform.localPosition.y + view.portrait.sprite.bounds.max.y * view.portrait.transform.localScale.y;
                if (spriteTop > 0.4f)
                {
                    return spriteTop + 0.16f;
                }
            }

            return DefaultNameplateHeight;
        }

        private void RefreshNameplate(bool force)
        {
            if (_nameplateText == null || Object == null || !Object.IsValid)
            {
                return;
            }

            NetworkString<_32> currentName = DisplayName;
            int currentLevel = Mathf.Max(1, NetworkLevel);
            bool isMaster = Runner != null && Runner.IsRunning && Object.StateAuthority == Runner.GetMasterClient();

            if (!force && _nameplateInitialized && currentName.Equals(_lastRenderedName) && currentLevel == _lastRenderedLevel && isMaster == _lastRenderedIsMaster)
            {
                return;
            }

            _lastRenderedName = currentName;
            _lastRenderedLevel = currentLevel;
            _lastRenderedIsMaster = isMaster;
            _nameplateInitialized = true;

            string nameText = currentName.ToString();
            if (string.IsNullOrWhiteSpace(nameText))
            {
                nameText = Object.StateAuthority.IsNone ? CoastalPlayerProfile.DefaultNamePrefix : $"P{Object.StateAuthority.PlayerId}";
            }

            string formatted = isMaster ? $"Lv.{currentLevel} {nameText} [Host]" : $"Lv.{currentLevel} {nameText}";
            _nameplateText.text = formatted;
            _nameplateText.color = isMaster
                ? new Color(1f, 0.88f, 0.48f, 1f)
                : new Color(0.98f, 0.95f, 0.86f, 1f);

            if (_nameplateShadow != null)
            {
                _nameplateShadow.text = formatted;
            }
        }

        private void RefreshHeldItem(bool force)
        {
            if (Object == null || !Object.IsValid)
            {
                return;
            }

            NetworkString<_32> current = NetworkHeldItemId;
            if (!force && _heldItemInitialized && current.Equals(_lastRenderedHeldItemId))
            {
                return;
            }

            _lastRenderedHeldItemId = current;
            _heldItemInitialized = true;
            _lastRenderedHeldItemIdString = current.ToString();
            OnAnyHeldItemChanged?.Invoke(this, _lastRenderedHeldItemIdString);
            if (_downedVisualInitialized && _lastRenderedIsDowned)
            {
                ApplyHeldItemDownedVisibility(true);
            }
        }

        private void RefreshDownedState(bool force)
        {
            if (Object == null || !Object.IsValid)
            {
                return;
            }

            bool currentDowned = IsDowned;
            if (!force && _downedVisualInitialized && currentDowned == _lastRenderedIsDowned)
            {
                return;
            }

            bool wasDowned = _downedVisualInitialized && _lastRenderedIsDowned;
            _lastRenderedIsDowned = currentDowned;
            _downedVisualInitialized = true;

            if (view != null)
            {
                view.SetDownedState(currentDowned);
                if (!force && wasDowned && !currentDowned)
                {
                    view.PlayReviveAnimation();
                }
            }

            ApplyHeldItemDownedVisibility(currentDowned);

            if (!force)
            {
                OnPeerDownedChanged?.Invoke(this, currentDowned);
            }
        }

        private void ApplyHeldItemDownedVisibility(bool isDowned)
        {
            if (_heldItemView == null)
            {
                _heldItemView = GetComponent<TravelerHeldItemView>();
            }

            if (_heldItemView != null)
            {
                _heldItemView.enabled = !isDowned;
                Transform heldChild = _heldItemView.transform.Find("HeldItem");
                if (heldChild != null)
                {
                    heldChild.gameObject.SetActive(!isDowned);
                }
            }
        }

        private void UpdateNameplateBillboard()
        {
            if (_nameplateRoot == null)
            {
                return;
            }

            if (_cachedMainCamera == null)
            {
                _cachedMainCamera = Camera.main;
            }

            if (_cachedMainCamera != null)
            {
                _nameplateRoot.rotation = _cachedMainCamera.transform.rotation;
            }
        }
    }
}
