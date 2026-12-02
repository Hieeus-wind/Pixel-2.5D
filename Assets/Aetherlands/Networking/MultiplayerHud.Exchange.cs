using Fusion;
using UnityEngine;

namespace Aetherlands.Networking
{
    public sealed partial class MultiplayerHud
    {
        private string draft = "";
        private bool givePearl;
        private Vector2 exchangeScroll;

        private void DrawExchange(CoastalWorldRecord world)
        {
            var local = sessionRunner.LocalPlayer;
            int index = world.BagIndex(local);
            if (index < 0 || !world.IsInteractionAllowed) return;
            var bag = world.Bags[index];
            float width = Mathf.Min(315, Screen.width * .49f);
            GUILayout.BeginArea(new Rect(Screen.width-width-8,8,width,Screen.height-16),GUI.skin.box);
            exchangeScroll = GUILayout.BeginScrollView(exchangeScroll);
            GUILayout.Label($"My inventory · P{local.PlayerId}");
            GUILayout.Label($"{bag.Shells} shells    {bag.Pearls} pearls");
            GUILayout.Label($"Online · {sessionRunner.PeerCount}");
            GUI.enabled = world.Ready;
            givePearl = GUILayout.Toggle(givePearl,"Offer pearl for shell (off: shell for pearl)");
            foreach (var peer in sessionRunner.Runner.ActivePlayers)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"P{peer.PlayerId}" + (peer == local ? " (you)" : ""));
                if (peer != local && bag.OfferedTo == PlayerRef.None && (givePearl ? bag.Pearls : bag.Shells)>0 && GUILayout.Button("Offer 1 for 1"))
                    world.Offer(peer,givePearl);
                GUILayout.EndHorizontal();
                int other = world.BagIndex(peer);
                if (other < 0) continue;
                var offer = world.Bags[other];
                if (offer.OfferedTo != local) continue;
                GUILayout.Label($"P{peer.PlayerId} offers " + (offer.GivesPearl ? "1 pearl for 1 shell" : "1 shell for 1 pearl"));
                if ((offer.GivesPearl ? bag.Shells : bag.Pearls)>0 && GUILayout.Button("Accept")) world.Resolve(peer,offer.OfferId,true);
                if (GUILayout.Button("Decline")) world.Resolve(peer,offer.OfferId,false);
            }
            if (bag.OfferedTo != PlayerRef.None && GUILayout.Button($"Cancel offer to P{bag.OfferedTo.PlayerId}"))
                world.Resolve(local,bag.OfferId,false);
            GUILayout.Label("Room chat");
            foreach (string message in world.Messages) GUILayout.Label(message);
            GUI.SetNextControlName("CoastalChat");
            draft = GUILayout.TextField(draft,64);
            if (GUILayout.Button("Send") && !string.IsNullOrWhiteSpace(draft))
            {
                world.Chat(draft.Trim());
                draft="";
                GUI.FocusControl(null);
            }
            GUI.enabled = true;
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            Aetherlands.Coast.TravelerKeyboard.EditingChat = GUI.GetNameOfFocusedControl()=="CoastalChat";
        }
    }
}
