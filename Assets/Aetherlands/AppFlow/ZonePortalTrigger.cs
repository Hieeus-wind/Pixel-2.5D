using System;
using System.Collections.Generic;
using Aetherlands.Coast;
using Aetherlands.Networking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Aetherlands.AppFlow
{
    /// <summary>
    /// Interactive zone portal trigger placed at map exits (e.g., CoastalCrossing North Gate <-> CoastalVillage South Gate).
    /// Surfaces proximity prompts via OnActivePromptChanged and triggers SceneTransitionManager on [E].
    /// </summary>
    public sealed class ZonePortalTrigger : MonoBehaviour
    {
        static readonly List<ZonePortalTrigger> ActivePortals = new List<ZonePortalTrigger>();
        static ZonePortalTrigger CurrentPromptOwner;
        static string CurrentPromptText = string.Empty;

        public static string ActivePromptText => CurrentPromptText;
        public static event Action<string> OnActivePromptChanged;

        [Header("Portal Target")]
        public string targetZoneId = "coastal_village";
        public string targetPortalId = "from_crossing";
        public string promptText = "[E] Go to Coastal Village";
        public float interactionRadius = 2.4f;

        [Header("Optional Lock")]
        public bool isLocked;
        public string lockedToastMessage = "Whispering Forest opens in a future milestone (M3).";

        float _lockedFeedbackTimer;
        CoastalSessionRunner _cachedRunner;
        TravelerMotor _cachedMotor;

        void OnEnable()
        {
            if (!ActivePortals.Contains(this))
            {
                ActivePortals.Add(this);
            }
        }

        void OnDisable()
        {
            ActivePortals.Remove(this);
            if (CurrentPromptOwner == this)
            {
                SetPrompt(null, string.Empty);
            }
        }

        void Update()
        {
            if (_lockedFeedbackTimer > 0f)
            {
                _lockedFeedbackTimer -= Time.deltaTime;
            }

            Transform player = FindLocalPlayerTransform();
            if (player == null)
            {
                if (CurrentPromptOwner == this) SetPrompt(null, string.Empty);
                return;
            }

            Vector3 delta = player.position - transform.position;
            delta.y = 0f;
            bool inRange = delta.sqrMagnitude <= interactionRadius * interactionRadius;

            if (inRange)
            {
                string display = (_lockedFeedbackTimer > 0f && isLocked) ? lockedToastMessage : promptText;
                if (CurrentPromptOwner != this || !string.Equals(CurrentPromptText, display, StringComparison.Ordinal))
                {
                    SetPrompt(this, display);
                }

                var kb = Keyboard.current;
                if (kb != null && !TravelerKeyboard.EditingChat && kb.eKey.wasPressedThisFrame)
                {
                    ActivatePortal();
                }
            }
            else if (CurrentPromptOwner == this)
            {
                SetPrompt(null, string.Empty);
            }
        }

        public void ActivatePortal()
        {
            if (isLocked)
            {
                _lockedFeedbackTimer = 2.5f;
                SetPrompt(this, lockedToastMessage);
                return;
            }

            var session = AppSessionRoot.EnsureInitialized();
            if (session.Transitions != null && !session.Transitions.IsTransitioning)
            {
                session.Transitions.TravelToZone(targetZoneId, targetPortalId);
            }
        }

        Transform FindLocalPlayerTransform()
        {
            if (_cachedRunner == null)
            {
                _cachedRunner = FindFirstObjectByType<CoastalSessionRunner>();
            }

            if (_cachedRunner != null && _cachedRunner.IsInSharedRoom && _cachedRunner.LocalTraveler != null)
            {
                return _cachedRunner.LocalTraveler.transform;
            }

            if (_cachedMotor != null && _cachedMotor.isActiveAndEnabled && _cachedMotor.gameObject.activeInHierarchy)
            {
                return _cachedMotor.transform;
            }

            _cachedMotor = null;
            var motors = FindObjectsByType<TravelerMotor>(FindObjectsSortMode.None);
            for (int i = 0; i < motors.Length; i++)
            {
                if (motors[i] != null && motors[i].isActiveAndEnabled && motors[i].gameObject.activeInHierarchy)
                {
                    _cachedMotor = motors[i];
                    return _cachedMotor.transform;
                }
            }
            return null;
        }

        static void SetPrompt(ZonePortalTrigger owner, string text)
        {
            CurrentPromptOwner = owner;
            CurrentPromptText = text ?? string.Empty;
            OnActivePromptChanged?.Invoke(CurrentPromptText);
        }
    }
}
