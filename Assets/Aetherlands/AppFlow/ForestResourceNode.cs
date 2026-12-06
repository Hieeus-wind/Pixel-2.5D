using System;
using Aetherlands.Coast;
using Aetherlands.Networking;
using Aetherlands.Vitals;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Aetherlands.AppFlow
{
    /// <summary>
    /// Harvestable world resource node (Oak Timber, Forest Herb, Blue Crystal) in 12_WhisperingForest.
    /// Persists remaining charges via WorldNodeStateRegistry across scene unload/reload and syncs
    /// with CoastalWorldRecord.ForestNodeCharges when connected to a Photon Fusion 2 Shared Mode room.
    /// </summary>
    public sealed class ForestResourceNode : MonoBehaviour
    {
        public static event Action<string> OnResourcePromptChanged;

        /// <summary>
        /// Fired when the local player completes an authoritative harvest on a forest node
        /// (immediately in solo/Master, or when Master confirms the charge drop on non-Master peers).
        /// Parameters: (node, worldKey, remainingCharges).
        /// </summary>
        public static event Action<ForestResourceNode, string, int> OnNodeHarvestedLocally;

        private static ForestResourceNode CurrentPromptOwner;
        private static string CurrentPrompt = string.Empty;
        private static readonly byte[] SharedSnapshotBuffer = new byte[WorldNodeStateRegistry.MaxNetworkSlots];

        public static string ActivePrompt => CurrentPrompt;

        [Header("World Node Identity")]
        public string worldKey = "whispering_forest:oak_0";
        public int slotIndex;
        public string nodeLabel = "Ancient Oak";
        public int maxCharges = 2;
        public float interactionRadius = 2.2f;

        [Header("Visual States")]
        public GameObject intactVisual;
        public GameObject depletedVisual;

        private CoastalSessionRunner _cachedRunner;
        private TravelerMotor _cachedSoloMotor;
        private PlayerVitals _cachedVitals;
        private CoastalWorldRecord _boundWorldRecord;
        private int _lastPromptCharges = -1;
        private string _cachedPromptText = string.Empty;
        private bool _pendingNetworkHarvestConfirm;
        private int _pendingNetworkHarvestBeforeCharges;

        public int RemainingCharges => WorldNodeStateRegistry.GetRemainingCharges(worldKey, maxCharges);
        public bool IsDepleted => RemainingCharges <= 0;

        private void OnEnable()
        {
            WorldNodeStateRegistry.OnNodeChargesChanged += HandleRegistryChargesChanged;
        }

        private void Start()
        {
            _cachedRunner = FindFirstObjectByType<CoastalSessionRunner>();
            _cachedVitals = FindFirstObjectByType<PlayerVitals>();

            WorldNodeStateRegistry.RegisterNode(worldKey, slotIndex, maxCharges);
            BindWorldRecordIfNeeded();
            SyncFromActiveWorldRecord();
            RefreshVisuals();
        }

        private void OnDisable()
        {
            WorldNodeStateRegistry.OnNodeChargesChanged -= HandleRegistryChargesChanged;
            UnbindWorldRecord();

            if (CurrentPromptOwner == this)
            {
                SetPrompt(null, string.Empty);
            }
        }

        private void Update()
        {
            BindWorldRecordIfNeeded();

            Transform player = FindLocalPlayerTransform();
            if (player == null)
            {
                if (CurrentPromptOwner == this)
                {
                    SetPrompt(null, string.Empty);
                }
                return;
            }

            Vector3 delta = player.position - transform.position;
            delta.y = 0f;
            bool inRange = delta.sqrMagnitude <= interactionRadius * interactionRadius;

            if (inRange)
            {
                int remaining = RemainingCharges;
                if (remaining != _lastPromptCharges || string.IsNullOrEmpty(_cachedPromptText))
                {
                    _lastPromptCharges = remaining;
                    _cachedPromptText = remaining > 0
                        ? $"[E] Harvest {nodeLabel} ({remaining}/{maxCharges})"
                        : $"{nodeLabel} (Depleted)";
                }

                if (CurrentPromptOwner != this || !string.Equals(CurrentPrompt, _cachedPromptText, StringComparison.Ordinal))
                {
                    SetPrompt(this, _cachedPromptText);
                }

                Keyboard kb = Keyboard.current;
                if (kb != null && !TravelerKeyboard.EditingChat && kb.eKey.wasPressedThisFrame && remaining > 0)
                {
                    TryHarvest();
                }
            }
            else if (CurrentPromptOwner == this)
            {
                SetPrompt(null, string.Empty);
            }
        }

        /// <summary>
        /// Attempts to harvest one charge from this node. In solo or as Master Client,
        /// updates authoritative charges and grants XP + OnNodeHarvestedLocally immediately.
        /// On non-Master peers, submits a sequenced request via CoastalWorldRecord and grants
        /// XP + OnNodeHarvestedLocally once Master confirms the charge drop.
        /// </summary>
        public bool TryHarvest()
        {
            if (IsDepleted)
            {
                RefreshVisuals();
                return false;
            }

            CoastalWorldRecord record = CoastalWorldRecord.Active;
            bool inSharedRoom = record != null && record.Object != null && record.Object.IsValid;
            if (inSharedRoom)
            {
                if (!record.Object.HasStateAuthority)
                {
                    int beforeCharges = RemainingCharges;
                    if (!record.TryHarvestForestNode(slotIndex, maxCharges, out _))
                    {
                        RefreshVisuals();
                        return false;
                    }

                    _pendingNetworkHarvestConfirm = true;
                    _pendingNetworkHarvestBeforeCharges = beforeCharges;
                    return true;
                }

                if (!record.TryHarvestForestNode(slotIndex, maxCharges, out int netRemaining))
                {
                    RefreshVisuals();
                    return false;
                }

                WorldNodeStateRegistry.SetRemainingCharges(worldKey, netRemaining);
                GrantLocalHarvestRewards(netRemaining);
                return true;
            }

            if (!WorldNodeStateRegistry.TryHarvest(worldKey, maxCharges, out int remaining))
            {
                RefreshVisuals();
                return false;
            }

            GrantLocalHarvestRewards(remaining);
            return true;
        }

        private void GrantLocalHarvestRewards(int remaining)
        {
            if (_cachedVitals == null)
            {
                _cachedVitals = FindFirstObjectByType<PlayerVitals>();
            }
            if (_cachedVitals != null)
            {
                _cachedVitals.EnsureInitialized();
                _cachedVitals.Model.AddExperience(10);
            }

            _lastPromptCharges = -1;
            RefreshVisuals();

            if (CurrentPromptOwner == this)
            {
                _lastPromptCharges = remaining;
                _cachedPromptText = remaining > 0
                    ? $"[E] Harvest {nodeLabel} ({remaining}/{maxCharges})"
                    : $"{nodeLabel} (Depleted)";
                SetPrompt(this, _cachedPromptText);
            }

            OnNodeHarvestedLocally?.Invoke(this, worldKey, remaining);
        }

        public void RefreshVisuals()
        {
            bool depleted = IsDepleted;
            if (intactVisual != null && intactVisual.activeSelf == depleted)
            {
                intactVisual.SetActive(!depleted);
            }

            if (depletedVisual != null && depletedVisual.activeSelf != depleted)
            {
                depletedVisual.SetActive(depleted);
            }
        }

        private void BindWorldRecordIfNeeded()
        {
            CoastalWorldRecord active = CoastalWorldRecord.Active;
            if (active == _boundWorldRecord)
            {
                return;
            }

            UnbindWorldRecord();
            _boundWorldRecord = active;
            if (_boundWorldRecord != null)
            {
                _boundWorldRecord.OnForestNodesChanged += HandleWorldRecordForestNodesChanged;
                SyncFromActiveWorldRecord();
            }
        }

        private void UnbindWorldRecord()
        {
            if (_boundWorldRecord != null)
            {
                _boundWorldRecord.OnForestNodesChanged -= HandleWorldRecordForestNodesChanged;
                _boundWorldRecord = null;
            }
        }

        private void HandleWorldRecordForestNodesChanged(CoastalWorldRecord record)
        {
            if (record == null)
            {
                return;
            }

            record.CopyForestNodeSnapshot(SharedSnapshotBuffer);
            WorldNodeStateRegistry.ApplyNetworkSnapshot(SharedSnapshotBuffer);
            RefreshVisuals();

            if (_pendingNetworkHarvestConfirm)
            {
                int currentRemaining = RemainingCharges;
                if (currentRemaining < _pendingNetworkHarvestBeforeCharges)
                {
                    _pendingNetworkHarvestConfirm = false;
                    GrantLocalHarvestRewards(currentRemaining);
                }
                else if (currentRemaining <= 0)
                {
                    _pendingNetworkHarvestConfirm = false;
                }
            }
        }

        private void SyncFromActiveWorldRecord()
        {
            CoastalWorldRecord record = CoastalWorldRecord.Active;
            if (record != null && record.TryGetForestNodeCharges(slotIndex, out int netCharges))
            {
                WorldNodeStateRegistry.SetRemainingCharges(worldKey, netCharges);
            }
        }

        private void HandleRegistryChargesChanged(string changedKey, int _)
        {
            if (!string.Equals(changedKey, worldKey, StringComparison.Ordinal))
            {
                return;
            }

            _lastPromptCharges = -1;
            RefreshVisuals();
        }

        private Transform FindLocalPlayerTransform()
        {
            if (_cachedRunner == null)
            {
                _cachedRunner = FindFirstObjectByType<CoastalSessionRunner>();
            }

            if (_cachedRunner != null && _cachedRunner.IsInSharedRoom && _cachedRunner.LocalTraveler != null)
            {
                return _cachedRunner.LocalTraveler.transform;
            }

            if (_cachedSoloMotor != null && _cachedSoloMotor.isActiveAndEnabled && _cachedSoloMotor.gameObject.activeInHierarchy)
            {
                return _cachedSoloMotor.transform;
            }

            _cachedSoloMotor = FindFirstObjectByType<TravelerMotor>();
            if (_cachedSoloMotor != null && _cachedSoloMotor.isActiveAndEnabled && _cachedSoloMotor.gameObject.activeInHierarchy)
            {
                return _cachedSoloMotor.transform;
            }

            return null;
        }

        private static void SetPrompt(ForestResourceNode owner, string text)
        {
            CurrentPromptOwner = owner;
            CurrentPrompt = text ?? string.Empty;
            OnResourcePromptChanged?.Invoke(CurrentPrompt);
        }
    }
}
