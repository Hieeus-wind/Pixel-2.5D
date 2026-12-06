using System;
using NUnit.Framework;
using UnityEngine;

namespace Aetherlands.Audio.Tests
{
    public sealed class AudioTests
    {
        [Test]
        public void ProceduralAudioClips_GeneratesValidNonEmptyPcmForAllSfxAndBgmAndDisposesCleanly()
        {
            var bank = new ProceduralAudioClips();
            try
            {
                Array sfxKinds = Enum.GetValues(typeof(SfxKind));
                Assert.AreEqual(18, sfxKinds.Length);

                for (int i = 0; i < sfxKinds.Length; i++)
                {
                    SfxKind kind = (SfxKind)sfxKinds.GetValue(i);
                    AudioClip clip = bank.GetSfx(kind);

                    AssertValidMonoClip(clip, "SFX_" + kind);
                    Assert.AreSame(clip, bank.GetSfx(kind), "Expected cached clip instance for " + kind);
                }

                Array bgmTracks = Enum.GetValues(typeof(BgmTrack));
                Assert.AreEqual(4, bgmTracks.Length);

                for (int i = 0; i < bgmTracks.Length; i++)
                {
                    BgmTrack track = (BgmTrack)bgmTracks.GetValue(i);
                    AudioClip clip = bank.GetBgm(track);

                    AssertValidMonoClip(clip, "BGM_" + track);
                    Assert.GreaterOrEqual(clip.samples, ProceduralAudioClips.SampleRate * 2, "Expected multi-second BGM loop for " + track);
                    Assert.AreSame(clip, bank.GetBgm(track), "Expected cached clip instance for " + track);
                }

                Assert.AreEqual(22, bank.CachedClipCount);
            }
            finally
            {
                bank.Dispose();
            }

            Assert.AreEqual(0, bank.CachedClipCount);
            Assert.IsNull(bank.GetSfx(SfxKind.UiClick));
            Assert.IsNull(bank.GetBgm(BgmTrack.CoastalCrossing));
        }

        [Test]
        public void CoastalAudioManager_PlayMuteAndDispose_SafeInEditMode()
        {
            var go = new GameObject("TestCoastalAudioManager");
            try
            {
                CoastalAudioManager manager = go.AddComponent<CoastalAudioManager>();
                manager.EnsureInitialized();

                bool? lastMuteEvent = null;
                manager.OnMuteChanged += muted => lastMuteEvent = muted;

                manager.MasterVolume = 0.6f;
                Assert.AreEqual(0.6f, manager.MasterVolume, 0.001f);

                Assert.DoesNotThrow(() => manager.PlaySfx(SfxKind.CraftAnvil));
                Assert.DoesNotThrow(() => manager.PlayBgm(BgmTrack.CoastalVillage));
                Assert.AreEqual(BgmTrack.CoastalVillage, manager.CurrentBgm);

                Assert.IsFalse(manager.IsMuted);
                manager.ToggleMute();
                Assert.IsTrue(manager.IsMuted);
                Assert.AreEqual(true, lastMuteEvent);

                manager.ToggleMute();
                Assert.IsFalse(manager.IsMuted);
                Assert.AreEqual(false, lastMuteEvent);

                manager.StopBgm();
                Assert.IsNull(manager.CurrentBgm);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void AssertValidMonoClip(AudioClip clip, string label)
        {
            Assert.IsNotNull(clip, "Clip was null: " + label);
            Assert.AreEqual(1, clip.channels, "Expected mono clip: " + label);
            Assert.AreEqual(ProceduralAudioClips.SampleRate, clip.frequency, "Unexpected sample rate: " + label);
            Assert.Greater(clip.samples, 0, "Expected non-empty samples: " + label);

            var data = new float[clip.samples];
            Assert.IsTrue(clip.GetData(data, 0), "GetData failed: " + label);

            float maxAbs = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float s = data[i];
                Assert.IsFalse(float.IsNaN(s) || float.IsInfinity(s), "Non-finite PCM sample in " + label);
                float abs = Mathf.Abs(s);
                if (abs > maxAbs)
                {
                    maxAbs = abs;
                }
            }

            Assert.Greater(maxAbs, 0.01f, "Clip appears silent: " + label);
        }
    }
}
