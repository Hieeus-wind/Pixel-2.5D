using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Aetherlands.Networking
{
    public readonly struct CoastalVersionValidationResult
    {
        public readonly bool IsCompatible;
        public readonly bool GeneratorMatches;
        public readonly bool ContentMatches;
        public readonly string Summary;

        public CoastalVersionValidationResult(
            bool isCompatible,
            bool generatorMatches,
            bool contentMatches,
            string summary)
        {
            IsCompatible = isCompatible;
            GeneratorMatches = generatorMatches;
            ContentMatches = contentMatches;
            Summary = summary;
        }
    }

    public static class CoastalVersionGate
    {
        public static CoastalVersionValidationResult Validate(
            string localGeneratorVersion,
            string localContentVersion,
            string remoteGeneratorVersion,
            string remoteContentVersion)
        {
            string localGen = Normalize(localGeneratorVersion);
            string localContent = Normalize(localContentVersion);
            string remoteGen = Normalize(remoteGeneratorVersion);
            string remoteContent = Normalize(remoteContentVersion);

            if (string.IsNullOrEmpty(localGen) || string.IsNullOrEmpty(remoteGen))
            {
                return new CoastalVersionValidationResult(
                    false,
                    false,
                    string.Equals(localContent, remoteContent, StringComparison.Ordinal) && !string.IsNullOrEmpty(localContent),
                    "Generator version is missing.");
            }

            if (string.IsNullOrEmpty(localContent) || string.IsNullOrEmpty(remoteContent))
            {
                return new CoastalVersionValidationResult(
                    false,
                    string.Equals(localGen, remoteGen, StringComparison.Ordinal),
                    false,
                    "Content version is missing.");
            }

            bool generatorMatches = string.Equals(localGen, remoteGen, StringComparison.Ordinal);
            bool contentMatches = string.Equals(localContent, remoteContent, StringComparison.Ordinal);
            bool isCompatible = generatorMatches && contentMatches;

            if (isCompatible)
            {
                return new CoastalVersionValidationResult(
                    true,
                    true,
                    true,
                    $"Matched (gen {localGen}, content {localContent})");
            }

            if (!generatorMatches && !contentMatches)
            {
                return new CoastalVersionValidationResult(
                    false,
                    false,
                    false,
                    $"Generator ({localGen} != {remoteGen}) and content ({localContent} != {remoteContent}) mismatch.");
            }

            if (!generatorMatches)
            {
                return new CoastalVersionValidationResult(
                    false,
                    false,
                    true,
                    $"Generator version mismatch (local {localGen}, room {remoteGen}).");
            }

            return new CoastalVersionValidationResult(
                false,
                true,
                false,
                $"Content version mismatch (local {localContent}, room {remoteContent}).");
        }

        private static string Normalize(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }
    }

    public static class CoastalSpawnPolicy
    {
        private const float MaxDeckHalfWidth = 1.1f;

        public static bool ShouldSpawnForJoinedPlayer(
            int joinedPlayerId,
            int localPlayerId,
            bool hasExistingPlayerObject)
        {
            if (joinedPlayerId != localPlayerId)
            {
                return false;
            }

            return !hasExistingPlayerObject;
        }

        public static Vector3 ComputeSpawnPosition(Vector3 origin, int peerSlot, float spacing)
        {
            int safeSlot = Mathf.Max(0, peerSlot);
            float safeSpacing = Mathf.Max(0.25f, spacing);

            if (safeSlot == 0)
            {
                return origin;
            }

            int row = (safeSlot + 1) / 2;
            float side = (safeSlot % 2 == 1) ? -1f : 1f;
            float lateral = Mathf.Clamp(side * (safeSpacing * 0.65f), -MaxDeckHalfWidth, MaxDeckHalfWidth);
            float longitudinal = -row * safeSpacing;

            return new Vector3(
                origin.x + lateral,
                origin.y,
                origin.z + longitudinal);
        }
    }

    public sealed class MasterClientReconciliationState
    {
        private readonly HashSet<string> _activeWorldKeys = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _processedActionKeys = new HashSet<string>(StringComparer.Ordinal);

        public int ActiveSessionRevision { get; private set; }
        public int LastReconciledMasterId { get; private set; } = -1;
        public bool IsReconciled { get; private set; }
        public IReadOnlyCollection<string> ActiveWorldKeys => _activeWorldKeys;

        public void SyncFromAuthoritativeRevision(int authoritativeRevision)
        {
            if (authoritativeRevision > ActiveSessionRevision)
            {
                ActiveSessionRevision = authoritativeRevision;
            }
        }

        public bool TryReconcile(
            bool hasStateAuthority,
            int currentMasterPlayerId,
            IEnumerable<string> liveWorldKeys)
        {
            if (!hasStateAuthority)
            {
                return false;
            }

            RebuildWorldKeyIndex(liveWorldKeys);

            if (IsReconciled && LastReconciledMasterId == currentMasterPlayerId)
            {
                return false;
            }

            ActiveSessionRevision++;
            LastReconciledMasterId = currentMasterPlayerId;
            IsReconciled = true;
            return true;
        }

        public void MarkAuthorityLost()
        {
            IsReconciled = false;
        }

        public bool TryRegisterAction(string actionKey)
        {
            if (string.IsNullOrWhiteSpace(actionKey))
            {
                return false;
            }

            return _processedActionKeys.Add(actionKey.Trim());
        }

        public bool HasProcessedAction(string actionKey)
        {
            if (string.IsNullOrWhiteSpace(actionKey))
            {
                return false;
            }

            return _processedActionKeys.Contains(actionKey.Trim());
        }

        private void RebuildWorldKeyIndex(IEnumerable<string> liveWorldKeys)
        {
            _activeWorldKeys.Clear();
            if (liveWorldKeys == null)
            {
                return;
            }

            foreach (string key in liveWorldKeys)
            {
                if (!string.IsNullOrWhiteSpace(key))
                {
                    _activeWorldKeys.Add(key.Trim());
                }
            }
        }
    }

    public enum TradeResolutionOutcome
    {
        Invalid = 0,
        Accepted = 1,
        Declined = 2,
        Cancelled = 3
    }

    /// <summary>
    /// Pure-C# bilateral trade validation and Master Client handover reconciliation rules.
    /// </summary>
    public static class CoastalTradePolicy
    {
        public const int MaxTradeQuantity = 99;

        public static bool IsValidOfferSpec(
            int senderId,
            int recipientId,
            string offeredItemId,
            int offeredQty,
            string requestedItemId,
            int requestedQty)
        {
            if (senderId == 0 || recipientId == 0 || senderId == recipientId)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(offeredItemId) || string.IsNullOrWhiteSpace(requestedItemId))
            {
                return false;
            }

            if (offeredQty < 1 || offeredQty > MaxTradeQuantity)
            {
                return false;
            }

            if (requestedQty < 1 || requestedQty > MaxTradeQuantity)
            {
                return false;
            }

            return true;
        }

        public static TradeResolutionOutcome EvaluateResolution(
            int sellerId,
            int recipientId,
            int actorId,
            bool accept)
        {
            if (sellerId == 0 || recipientId == 0 || actorId == 0)
            {
                return TradeResolutionOutcome.Invalid;
            }

            if (actorId == sellerId)
            {
                return accept ? TradeResolutionOutcome.Invalid : TradeResolutionOutcome.Cancelled;
            }

            if (actorId == recipientId)
            {
                return accept ? TradeResolutionOutcome.Accepted : TradeResolutionOutcome.Declined;
            }

            return TradeResolutionOutcome.Invalid;
        }

        public struct ReconciledOfferRecord
        {
            public int OwnerId;
            public int RecipientId;
            public int OfferId;
            public string OfferedItemId;
            public int OfferedQty;
            public string RequestedItemId;
            public int RequestedQty;
        }

        /// <summary>
        /// Reconciles active trade offers after a Master Client handover or peer disconnect.
        /// Preserves valid offers between online peers, removes disconnected owners,
        /// clears orphaned offers whose recipient disconnected, and keeps NextOfferId monotonic.
        /// </summary>
        public static int ReconcileOffersForOnlinePeers(
            IList<ReconciledOfferRecord> records,
            ISet<int> onlinePeerIds,
            int currentNextOfferId)
        {
            int nextOfferId = Math.Max(0, currentNextOfferId);
            if (records == null || onlinePeerIds == null)
            {
                return nextOfferId;
            }

            for (int i = 0; i < records.Count; i++)
            {
                ReconciledOfferRecord record = records[i];
                if (record.OwnerId == 0)
                {
                    continue;
                }

                if (!onlinePeerIds.Contains(record.OwnerId))
                {
                    records[i] = default;
                    continue;
                }

                if (record.RecipientId != 0 && !onlinePeerIds.Contains(record.RecipientId))
                {
                    record.RecipientId = 0;
                    record.OfferId = 0;
                    record.OfferedItemId = string.Empty;
                    record.OfferedQty = 0;
                    record.RequestedItemId = string.Empty;
                    record.RequestedQty = 0;
                    records[i] = record;
                    continue;
                }

                if (record.OfferId > nextOfferId)
                {
                    nextOfferId = record.OfferId;
                }
            }

            return nextOfferId;
        }
    }

    /// <summary>
    /// Pure-C# room name normalization and session join/retry transition guards.
    /// </summary>
    public static class CoastalRoomNamePolicy
    {
        public const int MaxRoomNameLength = 48;

        public static string NormalizeRoomName(string rawRoomName, string fallbackRoomName = CoastalSessionConfig.DefaultRoom)
        {
            string cleaned = Clean(rawRoomName);
            if (cleaned.Length > 0)
            {
                return cleaned;
            }

            string cleanedFallback = Clean(fallbackRoomName);
            return cleanedFallback.Length > 0 ? cleanedFallback : CoastalSessionConfig.DefaultRoom;
        }

        private static string Clean(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return string.Empty;
            }

            string trimmed = input.Trim();
            StringBuilder sb = new StringBuilder(Math.Min(trimmed.Length, MaxRoomNameLength));
            for (int i = 0; i < trimmed.Length && sb.Length < MaxRoomNameLength; i++)
            {
                char c = trimmed[i];
                if (char.IsControl(c))
                {
                    continue;
                }

                sb.Append(c);
            }

            return sb.ToString().Trim();
        }
    }

    public static class CoastalSessionTransitionPolicy
    {
        public static bool CanStartJoin(CoastalSessionState currentState)
        {
            return currentState == CoastalSessionState.LocalSolo
                || currentState == CoastalSessionState.Error;
        }

        public static bool ShouldReportConnectFailure(bool isAttemptCurrent, bool isShuttingDown)
        {
            return isAttemptCurrent && !isShuttingDown;
        }
    }

    public static class CoastalMutePolicy
    {
        public static uint BitForPlayer(int playerId)
        {
            return playerId > 0 ? 1u << ((playerId - 1) & 31) : 0u;
        }

        /// <summary>
        /// Keeps only the mute bits of players still in the room. PlayerIds are reused by Photon,
        /// so a stale bit would silently mute the next player who gets the same id.
        /// </summary>
        public static uint PruneOfflinePlayers(uint mutedMask, IEnumerable<int> onlinePlayerIds)
        {
            uint onlineMask = 0u;
            if (onlinePlayerIds != null)
            {
                foreach (int playerId in onlinePlayerIds)
                {
                    onlineMask |= BitForPlayer(playerId);
                }
            }

            return mutedMask & onlineMask;
        }
    }

    public static class CoastalSocialRequestPolicy
    {
        /// <summary>
        /// True when a traveler's social RequestSequence is ahead of what the Master already processed.
        /// A peer can bump the sequence more than once between two Master ticks (e.g. cancel + new offer),
        /// so "ahead" is required, not "exactly +1": an exact match would ignore that peer forever.
        /// Uses wrap-safe subtraction so the check survives int overflow.
        /// </summary>
        public static bool HasPendingRequest(int requestSequence, int processedSequence)
        {
            return unchecked(requestSequence - processedSequence) > 0;
        }
    }
}
