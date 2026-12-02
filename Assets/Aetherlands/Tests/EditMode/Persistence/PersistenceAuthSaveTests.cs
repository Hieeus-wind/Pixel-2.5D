using System;
using System.IO;
using Aetherlands.Character;
using NUnit.Framework;

namespace Aetherlands.Persistence.Tests
{
    public sealed class PersistenceAuthSaveTests
    {
        string tempDir;
        AtomicJsonFileStore store;
        LocalJsonSaveService saveService;
        LocalJsonAuthService authService;

        [SetUp]
        public void SetUp()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "AetherlandsPersistTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            store = new AtomicJsonFileStore(tempDir);
            saveService = new LocalJsonSaveService(store);
            authService = new LocalJsonAuthService(store, saveService);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void RegisterAndLogin_HashesPasswordAndRejectsDuplicatesAndWrongPassword()
        {
            var reg = authService.Register("AriaCoast", "Secret123");
            Assert.IsTrue(reg.Success);
            Assert.IsNotNull(reg.Account);
            Assert.AreEqual("AriaCoast", reg.Account.Username);

            // Verify plaintext password is NOT stored in accounts.json
            string rawJson = File.ReadAllText(store.GetPath("accounts.json"));
            Assert.IsFalse(rawJson.Contains("Secret123"), "Plaintext password must never be stored.");

            // Duplicate username (case-insensitive) rejected
            var dup = authService.Register("ariacoast", "OtherPass1");
            Assert.IsFalse(dup.Success);
            Assert.AreEqual("username_taken", dup.ErrorCode);

            // Wrong password rejected
            var bad = authService.Login("AriaCoast", "WrongPass", false);
            Assert.IsFalse(bad.Success);

            // Correct password succeeds & RememberMe persists
            var ok = authService.Login("AriaCoast", "Secret123", true);
            Assert.IsTrue(ok.Success);
            Assert.IsTrue(authService.TryRestoreRememberedAccount(out var restored));
            Assert.AreEqual(reg.Account.AccountId, restored.AccountId);
        }

        [Test]
        public void CharacterSlots_SaveLoadUpdateAndDeleteWorkUpTo4Slots()
        {
            var acc = authService.Register("Builder01", "Pass1234").Account;

            for (int i = 0; i < PersistenceSchema.MaxCharacterSlots; i++)
            {
                var c = CharacterSlotData.CreateNew(i, $"Hero{i}", CharacterAppearanceData.CreateRandom(50 + i));
                c.Gold = 100 + i * 25;
                Assert.IsTrue(saveService.SaveCharacter(acc.AccountId, c));
            }

            var loaded = saveService.LoadCharacters(acc.AccountId);
            Assert.AreEqual(4, loaded.Count);
            Assert.AreEqual("Hero2", loaded[2].DisplayName);
            Assert.AreEqual(150, loaded[2].Gold);
            Assert.AreEqual("fishing_rod", loaded[0].InventorySlots[0].ItemId);

            // Delete slot 1
            Assert.IsTrue(saveService.DeleteCharacter(acc.AccountId, loaded[1].CharacterId));
            Assert.AreEqual(3, saveService.LoadCharacters(acc.AccountId).Count);
        }

        [Test]
        public void AtomicStore_RecoversFromBackupWhenPrimaryFileIsCorrupted()
        {
            var acc = authService.Register("BackupTester", "Pass1234").Account;
            var hero = CharacterSlotData.CreateNew(0, "FirstSave", CharacterAppearanceData.CreateDefaultTraveler());
            Assert.IsTrue(saveService.SaveCharacter(acc.AccountId, hero));

            // Second write creates .bak of FirstSave and writes SecondSave to primary
            hero.DisplayName = "SecondSave";
            hero.Gold = 777;
            Assert.IsTrue(saveService.SaveCharacter(acc.AccountId, hero));

            string primaryPath = store.GetPath("chars_" + AtomicJsonFileStore.SanitizeFileSegment(acc.AccountId) + ".json");
            Assert.IsTrue(File.Exists(primaryPath + ".bak"));

            // Corrupt primary file
            File.WriteAllText(primaryPath, "{ CORRUPTED_JSON !!!");

            var recovered = saveService.LoadCharacters(acc.AccountId);
            Assert.AreEqual(1, recovered.Count);
            Assert.AreEqual("FirstSave", recovered[0].DisplayName);
        }

        [Test]
        public void GuestLogin_CreatesIsolatedAccountSummary()
        {
            var guest = authService.LoginAsGuest("mppm_clone_2");
            Assert.IsTrue(guest.Success);
            Assert.IsTrue(guest.Account.IsGuest);
            Assert.AreEqual("guest_mppm_clone_2", guest.Account.AccountId);
        }
    }
}
