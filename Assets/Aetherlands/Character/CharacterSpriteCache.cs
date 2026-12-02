using System.Collections.Generic;
using UnityEngine;

namespace Aetherlands.Character
{
    /// <summary>
    /// Bounded LRU cache of runtime-composed Traveler sprite sets keyed by 64-bit appearance hash.
    /// Prevents redundant Texture2D generation and cleans up evicted GPU textures safely.
    /// </summary>
    public static class CharacterSpriteCache
    {
        public const int MaxEntries = 32;

        sealed class CacheEntry
        {
            public ulong Hash;
            public TravelerSpriteComposer.ComposedSpriteSet Set;
            public LinkedListNode<ulong> LruNode;
        }

        static readonly Dictionary<ulong, CacheEntry> Entries = new Dictionary<ulong, CacheEntry>();
        static readonly LinkedList<ulong> LruOrder = new LinkedList<ulong>();

        public static int Count => Entries.Count;

        public static TravelerSpriteComposer.ComposedSpriteSet GetOrBuild(CharacterAppearanceData appearance)
        {
            var sanitized = appearance.Sanitized();
            ulong hash = sanitized.ComputeStableHash();

            if (Entries.TryGetValue(hash, out var existing) && existing.Set != null && existing.Set.WalkFrames != null)
            {
                LruOrder.Remove(existing.LruNode);
                LruOrder.AddFirst(existing.LruNode);
                return existing.Set;
            }

            if (Entries.Count >= MaxEntries && LruOrder.Last != null)
            {
                ulong oldestHash = LruOrder.Last.Value;
                LruOrder.RemoveLast();
                if (Entries.TryGetValue(oldestHash, out var evicted))
                {
                    evicted.Set?.Dispose();
                    Entries.Remove(oldestHash);
                }
            }

            var built = TravelerSpriteComposer.BuildSpriteSet(sanitized);
            var node = LruOrder.AddFirst(hash);
            Entries[hash] = new CacheEntry
            {
                Hash = hash,
                Set = built,
                LruNode = node
            };

            return built;
        }

        public static void Clear()
        {
            foreach (var kv in Entries)
            {
                kv.Value.Set?.Dispose();
            }
            Entries.Clear();
            LruOrder.Clear();
        }
    }
}
