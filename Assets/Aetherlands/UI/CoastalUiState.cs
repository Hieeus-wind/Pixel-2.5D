using System;
using UnityEngine;

namespace Aetherlands.UI
{
    /// <summary>
    /// Shared static gameplay input lock for coastal UI panels and text inputs.
    /// Allows movement and fishing controllers (or integration bridges) to cleanly
    /// ignore gameplay keys while a modal or input field is active.
    /// </summary>
    public static class CoastalUiState
    {
        public static bool IsModalOpen { get; private set; }
        public static bool IsTypingInInputField { get; private set; }
        public static bool IsBlockingGameplayInput => IsModalOpen || IsTypingInInputField;

        public static event Action<bool> OnBlockingChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnSubsystemRegistration()
        {
            IsModalOpen = false;
            IsTypingInInputField = false;
            OnBlockingChanged = null;
        }

        public static void SetModalOpen(bool open)
        {
            bool wasBlocking = IsBlockingGameplayInput;
            if (IsModalOpen == open) return;
            IsModalOpen = open;
            NotifyIfChanged(wasBlocking);
        }

        public static void SetTypingInInputField(bool typing)
        {
            bool wasBlocking = IsBlockingGameplayInput;
            if (IsTypingInInputField == typing) return;
            IsTypingInInputField = typing;
            NotifyIfChanged(wasBlocking);
        }

        public static void Reset()
        {
            bool wasBlocking = IsBlockingGameplayInput;
            IsModalOpen = false;
            IsTypingInInputField = false;
            NotifyIfChanged(wasBlocking);
        }

        static void NotifyIfChanged(bool wasBlocking)
        {
            bool isBlocking = IsBlockingGameplayInput;
            if (wasBlocking != isBlocking)
            {
                OnBlockingChanged?.Invoke(isBlocking);
            }
        }
    }
}
