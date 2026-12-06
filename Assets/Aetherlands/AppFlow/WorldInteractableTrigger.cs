using System;
using Aetherlands.Coast;
using Aetherlands.Networking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Aetherlands.AppFlow
{
    public enum WorldInteractableKind
    {
        OpenShop = 0,
        Noticeboard = 1
    }

    /// <summary>
    /// Proximity interactable for landmarks in 11_CoastalVillage (Market Stall Shop, Village Noticeboard).
    /// </summary>
    public sealed class WorldInteractableTrigger : MonoBehaviour
    {
        public static event Action<string> OnInteractPromptChanged;
        public static event Action<WorldInteractableKind, string> OnInteracted;

        static WorldInteractableTrigger CurrentOwner;
        static string CurrentPrompt = string.Empty;
        public static string ActivePrompt => CurrentPrompt;

        public WorldInteractableKind kind = WorldInteractableKind.OpenShop;
        public string promptText = "[E] Open Market Shop";
        public string noticeMessage = "Welcome to Coastal Village! Trade at the plaza well, shop at the west stall, or fish from the east pier.";
        public float interactionRadius = 2.4f;

        float _noticeTimer;
        CoastalSessionRunner _cachedRunner;
        TravelerMotor _cachedMotor;

        void OnDisable()
        {
            if (CurrentOwner == this)
            {
                SetPrompt(null, string.Empty);
            }
        }

        void Update()
        {
            if (_noticeTimer > 0f)
            {
                _noticeTimer -= Time.deltaTime;
            }

            Transform player = FindLocalPlayerTransform();
            if (player == null)
            {
                if (CurrentOwner == this) SetPrompt(null, string.Empty);
                return;
            }

            Vector3 delta = player.position - transform.position;
            delta.y = 0f;
            bool inRange = delta.sqrMagnitude <= interactionRadius * interactionRadius;

            if (inRange)
            {
                string text = (_noticeTimer > 0f && kind == WorldInteractableKind.Noticeboard) ? noticeMessage : promptText;
                if (CurrentOwner != this || !string.Equals(CurrentPrompt, text, StringComparison.Ordinal))
                {
                    SetPrompt(this, text);
                }

                var kb = Keyboard.current;
                if (kb != null && !TravelerKeyboard.EditingChat && kb.eKey.wasPressedThisFrame)
                {
                    if (kind == WorldInteractableKind.Noticeboard)
                    {
                        _noticeTimer = 4.0f;
                        SetPrompt(this, noticeMessage);
                    }
                    OnInteracted?.Invoke(kind, noticeMessage);
                }
            }
            else if (CurrentOwner == this)
            {
                SetPrompt(null, string.Empty);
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

        static void SetPrompt(WorldInteractableTrigger owner, string text)
        {
            CurrentOwner = owner;
            CurrentPrompt = text ?? string.Empty;
            OnInteractPromptChanged?.Invoke(CurrentPrompt);
        }
    }
}
