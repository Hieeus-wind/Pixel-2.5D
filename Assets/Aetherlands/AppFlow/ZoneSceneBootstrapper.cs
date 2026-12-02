using Aetherlands.Coast;
using Aetherlands.Economy;
using Aetherlands.Vitals;
using UnityEngine;

namespace Aetherlands.AppFlow
{
    /// <summary>
    /// Placed in each gameplay scene (10_CoastalCrossing, 11_CoastalVillage) to bind
    /// AppSessionRoot on direct Editor Play Mode or normal scene arrival, and auto-save on quit.
    /// </summary>
    public sealed class ZoneSceneBootstrapper : MonoBehaviour
    {
        public string zoneId = "coastal_crossing";

        void Start()
        {
            var session = AppSessionRoot.EnsureInitialized();
            if (session.Transitions != null && session.Transitions.IsTransitioning)
            {
                // SceneTransitionManager handles ApplyArrivalSetup directly
                return;
            }

            session.ActiveZoneId = zoneId;
            SceneTransitionManager.ApplyArrivalSetup(session, zoneId, session.PendingPortalId);
        }

        void OnApplicationQuit()
        {
            SceneTransitionManager.SaveLiveGameplayState(zoneId, null);
        }
    }
}
