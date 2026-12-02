using Aetherlands.AppFlow;
using UnityEngine;

namespace Aetherlands.UI
{
    /// <summary>
    /// Entry controller for 00_Bootstrap: initializes AppSessionRoot and LoadingScreenOverlay,
    /// restores a remembered account if present, and routes to 01_Auth or 02_Character.
    /// </summary>
    public sealed class BootstrapSceneController : MonoBehaviour
    {
        void Start()
        {
            var session = AppSessionRoot.EnsureInitialized();
            LoadingScreenOverlay.EnsureCreated(session);

            if (session.AuthService != null && session.AuthService.TryRestoreRememberedAccount(out _))
            {
                session.Transitions.LoadSceneSimple(AppSceneNames.Character, "Loading your travelers...");
            }
            else
            {
                session.Transitions.LoadSceneSimple(AppSceneNames.Auth, "Preparing Aetherlands...");
            }
        }
    }
}
