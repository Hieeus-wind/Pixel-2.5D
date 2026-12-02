using System.Linq;
using System;
using System.Collections;
using Fusion;
using UnityEngine;

namespace Aetherlands.Networking
{
    // Opt-in two-process smoke test. Both clients exercise the same room API as the HUD.
    public sealed class CoastalDemoCheck : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfRequested()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-coastalCheck");
            if (index < 0 || index + 2 >= args.Length) return;
            var session = FindFirstObjectByType<CoastalSessionRunner>();
            if (session != null)
                session.gameObject.AddComponent<CoastalDemoCheck>().StartCoroutine(Check(session,args[index+1],args[index+2]=="seller"));
        }

        private static IEnumerator Check(CoastalSessionRunner session, string room, bool seller)
        {
            Application.runInBackground = true;
            var join = session.StartSharedSessionAsync(room);
            float deadline = Time.realtimeSinceStartup + 75;
            bool sent = false, offered = false, accepted = false;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (join.IsFaulted || (join.IsCompleted && !join.Result)) break;
                var world = CoastalWorldRecord.Active;
                if (session.PeerCount == 2 && world != null && world.IsInteractionAllowed)
                {
                    foreach (var peer in session.Runner.ActivePlayers)
                    {
                        if (peer == session.LocalPlayer) continue;
                        int mine = world.BagIndex(session.LocalPlayer), theirs = world.BagIndex(peer);
                        if (mine < 0 || theirs < 0) continue;
                        if (!sent && world.Ready)
                        {
                            world.Chat(seller ? "seller ready" : "buyer ready");
                            
                            sent = true;
                        }
                        if (seller && sent && !offered && world.Ready) { world.Offer(peer,false); offered = true; }
                        var other = world.Bags[theirs];
                        if (!seller && !accepted && world.Ready && other.OfferedTo == session.LocalPlayer)
                        {
                            world.Resolve(peer,other.OfferId,true);
                            accepted = true;
                        }
                        var bag = world.Bags[mine];
                        string expected = $"{session.GetPeerDisplayName(peer)}: " + (seller ? "buyer ready" : "seller ready");
                        if (bag.Shells == (seller ? 2 : 4) && bag.Pearls == (seller ? 3 : 1) && world.Messages.Contains(expected))
                        {
                            Debug.Log("COASTAL CHECK PASSED: roster, remote chat and bilateral exchange");
                            yield return new WaitForSecondsRealtime(3);
                            Application.Quit(0);
                            yield break;
                        }
                    }
                }
                yield return null;
            }
            Debug.LogError("COASTAL CHECK FAILED: "+session.State+" "+session.LastStatusMessage+" peers="+session.PeerCount);
            Application.Quit(1);
        }
    }
}
