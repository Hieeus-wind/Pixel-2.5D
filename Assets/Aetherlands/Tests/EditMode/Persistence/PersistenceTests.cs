using System;
using System.IO;
using System.Text.RegularExpressions;
using Aetherlands.Character;
using NUnit.Framework;

namespace Aetherlands.Persistence.Tests
{
    public sealed class PersistenceTests
    {
        string tempDir;
        DateTime fakeUtcNow;
        AtomicJsonFileStore store;
        LocalJsonSaveService saveService;
        LocalJsonAuthService authService;
        LocalJsonAdminService adminService;

        [SetUp]
        public void SetUp()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "AetherlandsAdminPersistTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            fakeUtcNow = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);
            store = new AtomicJsonFileStore(tempDir);
            saveService = new LocalJsonSaveService(store);
            authService = new LocalJsonAuthService(store, saveService, () => fakeUtcNow);
            adminService = new LocalJsonAdminService(store, saveService, () => fakeUtcNow);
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
        public void RegisteredAccountsDefaultToPlayer_OnlyOneSoleAdminAllowed_AndLegacyJsonIsCompatible()
        {
            var first = authService.Register("FounderOne", "Pass1234");
            Assert.IsTrue(first.Success);
            Assert.AreEqual(AccountRole.Player, first.Account.Role);

            var second = authService.Register("PlayerTwo", "Pass1234");
            Assert.IsTrue(second.Success);
            Assert.AreEqual(AccountRole.Player, second.Account.Role);

            // Promoting FounderOne makes them the sole Admin
            Assert.IsTrue(adminService.SetAccountRole("Owner", "EditorWindow", first.Account.AccountId, AccountRole.Admin, out _));
            Assert.AreEqual(AccountRole.Admin, adminService.ListAccounts()[0].Role);
            Assert.AreEqual(AccountRole.Player, adminService.ListAccounts()[1].Role);

            // Promoting PlayerTwo automatically demotes FounderOne so only 1 Admin ever exists
            Assert.IsTrue(adminService.SetAccountRole("Owner", "EditorWindow", second.Account.AccountId, AccountRole.Admin, out _));
            var all = adminService.ListAccounts();
            int adminCount = 0;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Role == AccountRole.Admin) adminCount++;
            }
            Assert.AreEqual(1, adminCount);
            Assert.AreEqual(AccountRole.Player, all[0].Role);
            Assert.AreEqual(AccountRole.Admin, all[1].Role);

            var guest = authService.LoginAsGuest("test_guest");
            Assert.IsTrue(guest.Success);
            Assert.AreEqual(AccountRole.Player, guest.Account.Role);

            // Backward compatibility: legacy SchemaVersion=1 JSON without new fields
            string legacyDir = Path.Combine(tempDir, "legacy");
            Directory.CreateDirectory(legacyDir);
            var legacyStore = new AtomicJsonFileStore(legacyDir);
            var legacySave = new LocalJsonSaveService(legacyStore);
            var legacyAuth = new LocalJsonAuthService(legacyStore, legacySave, () => fakeUtcNow);

            PasswordHasher.CreateHash("LegacyPass1", out string hash, out string salt);
            string legacyJson =
                "{\n" +
                "  \"SchemaVersion\": 1,\n" +
                "  \"Accounts\": [\n" +
                "    {\n" +
                "      \"SchemaVersion\": 1,\n" +
                "      \"AccountId\": \"legacy_acc_1\",\n" +
                "      \"Username\": \"OldHero\",\n" +
                "      \"NormalizedUsername\": \"oldhero\",\n" +
                $"      \"PasswordHash\": \"{hash}\",\n" +
                $"      \"PasswordSalt\": \"{salt}\",\n" +
                "      \"CreatedUtc\": \"2026-01-01T00:00:00.0000000Z\",\n" +
                "      \"LastLoginUtc\": \"2026-01-01T00:00:00.0000000Z\"\n" +
                "    }\n" +
                "  ]\n" +
                "}";
            File.WriteAllText(legacyStore.GetPath("accounts.json"), legacyJson);

            var login = legacyAuth.Login("OldHero", "LegacyPass1", false);
            Assert.IsTrue(login.Success);
            Assert.AreEqual(AccountRole.Player, login.Account.Role);
            Assert.IsFalse(login.Account.IsBanned);
            Assert.IsFalse(login.Account.MustChangePassword);
        }

        [Test]
        public void SecurityQuestionReset_HashesSecretsAndResetsPasswordCaseInsensitively()
        {
            var reg = authService.Register("SecUser", "Initial123", 2, "  Golden Carp  ", out string recoveryCode);
            Assert.IsTrue(reg.Success);
            Assert.IsTrue(Regex.IsMatch(recoveryCode, "^[A-Z0-9]{4}-[A-Z0-9]{4}$"), $"Unexpected code format: {recoveryCode}");
            Assert.AreEqual(SecurityQuestions.Presets[2], SecurityQuestions.GetLabel(2));
            Assert.AreEqual(string.Empty, SecurityQuestions.GetLabel(-1));

            // Plaintext answer and recovery code must never be written to accounts.json
            string rawJson = File.ReadAllText(store.GetPath("accounts.json"));
            Assert.IsFalse(rawJson.Contains("Golden Carp"));
            Assert.IsFalse(rawJson.Contains("golden carp"));
            Assert.IsFalse(rawJson.Contains(recoveryCode));

            Assert.IsTrue(authService.TryGetRecoveryChallenge("secuser", out int qId, out bool hasQ, out bool hasCode));
            Assert.IsTrue(hasQ);
            Assert.IsTrue(hasCode);
            Assert.AreEqual(2, qId);

            // Wrong answer rejected
            var bad = authService.ResetPasswordWithSecurityAnswer("SecUser", "Silver Trout", "NewPass999");
            Assert.IsFalse(bad.Success);
            Assert.AreEqual("invalid_security_answer", bad.ErrorCode);

            // Normalized answer succeeds
            var ok = authService.ResetPasswordWithSecurityAnswer("SecUser", "golden carp", "NewPass999");
            Assert.IsTrue(ok.Success);
            Assert.IsFalse(authService.Login("SecUser", "Initial123", false).Success);
            Assert.IsTrue(authService.Login("SecUser", "NewPass999", false).Success);
        }

        [Test]
        public void OneTimeRecoveryCode_RotatesOnUseAndInvalidatesOldCode()
        {
            var reg = authService.Register("CodeUser", "OldPass1", 0, "Fluffy", out string code1);
            Assert.IsTrue(reg.Success);

            // Reset using code1 (lowercase without hyphen also accepted)
            var reset1 = authService.ResetPasswordWithRecoveryCode("CodeUser", code1.Replace("-", "").ToLowerInvariant(), "MidPass2", out string code2);
            Assert.IsTrue(reset1.Success);
            Assert.IsTrue(Regex.IsMatch(code2, "^[A-Z0-9]{4}-[A-Z0-9]{4}$"));
            Assert.AreNotEqual(code1, code2);

            // Reusing old code1 fails
            var reuse = authService.ResetPasswordWithRecoveryCode("CodeUser", code1, "FailPass3", out string unused);
            Assert.IsFalse(reuse.Success);
            Assert.AreEqual("invalid_recovery_code", reuse.ErrorCode);
            Assert.AreEqual(string.Empty, unused);

            // New code2 works and rotates to code3
            var reset2 = authService.ResetPasswordWithRecoveryCode("CodeUser", code2, "FinalPass4", out string code3);
            Assert.IsTrue(reset2.Success);
            Assert.IsTrue(Regex.IsMatch(code3, "^[A-Z0-9]{4}-[A-Z0-9]{4}$"));
            Assert.IsTrue(authService.Login("CodeUser", "FinalPass4", false).Success);
        }

        [Test]
        public void AdminResetToken_SetsMustChangePassword_ConsumesOnce_AndEnforcesExpiry()
        {
            var admin = authService.Register("RootAdmin", "AdminPass1").Account;
            var target = authService.Register("LostUser", "UserPass1").Account;

            Assert.IsTrue(adminService.IssuePasswordResetToken(admin.Username, "EditorWindow", target.AccountId, out string tempToken, out _));
            Assert.IsTrue(Regex.IsMatch(tempToken, "^[A-Z0-9]{4}-[A-Z0-9]{4}$"));

            // Never stored in plaintext in accounts.json or admin_audit.json
            Assert.IsFalse(File.ReadAllText(store.GetPath("accounts.json")).Contains(tempToken));
            Assert.IsFalse(File.ReadAllText(store.GetPath("admin_audit.json")).Contains(tempToken));

            // User logging in with old password sees MustChangePassword = true
            var preLogin = authService.Login("LostUser", "UserPass1", false);
            Assert.IsTrue(preLogin.Success);
            Assert.IsTrue(preLogin.Account.MustChangePassword);

            // Advance past expiry -> rejected as reset_token_expired
            fakeUtcNow = fakeUtcNow.AddMinutes(LocalJsonAdminService.TempResetTokenExpiryMinutes + 1);
            var expired = authService.ResetPasswordWithRecoveryCode("LostUser", tempToken, "NewPass123", out _);
            Assert.IsFalse(expired.Success);
            Assert.AreEqual("reset_token_expired", expired.ErrorCode);

            // Issue fresh token -> valid before expiry, consumed once, clears MustChangePassword
            Assert.IsTrue(adminService.IssuePasswordResetToken(admin.Username, "InGamePanel", target.AccountId, out string freshToken, out _));
            var ok = authService.ResetPasswordWithRecoveryCode("LostUser", freshToken, "FreshPass123", out string rotated);
            Assert.IsTrue(ok.Success);
            Assert.AreEqual(string.Empty, rotated);
            Assert.IsFalse(ok.Account.MustChangePassword);

            // Consumed token cannot be reused
            var replay = authService.ResetPasswordWithRecoveryCode("LostUser", freshToken, "ReplayPass123", out _);
            Assert.IsFalse(replay.Success);
            Assert.AreEqual("invalid_recovery_code", replay.ErrorCode);

            Assert.IsTrue(authService.Login("LostUser", "FreshPass123", false).Success);
        }

        [Test]
        public void BanGate_BlocksLoginAndRememberedRestore_UntilUnbanned()
        {
            var admin = authService.Register("ModAdmin", "AdminPass1").Account;
            var player = authService.Register("Griefer01", "PlayerPass1").Account;

            // Remember player
            Assert.IsTrue(authService.Login("Griefer01", "PlayerPass1", true).Success);
            Assert.IsTrue(authService.TryRestoreRememberedAccount(out _));

            // Ban player
            Assert.IsTrue(adminService.SetAccountBan(admin.Username, "InGamePanel", player.AccountId, true, "Harassment in harbor", out _));

            var bannedLogin = authService.Login("Griefer01", "PlayerPass1", false);
            Assert.IsFalse(bannedLogin.Success);
            Assert.AreEqual("account_banned", bannedLogin.ErrorCode);
            Assert.IsTrue(bannedLogin.Message.Contains("Harassment in harbor"));

            Assert.IsFalse(authService.TryRestoreRememberedAccount(out var restored));
            Assert.IsNull(restored);

            // Unban restores login
            Assert.IsTrue(adminService.SetAccountBan(admin.Username, "InGamePanel", player.AccountId, false, null, out _));
            var unbannedLogin = authService.Login("Griefer01", "PlayerPass1", false);
            Assert.IsTrue(unbannedLogin.Success);
            Assert.IsFalse(unbannedLogin.Account.IsBanned);
        }

        [Test]
        public void FailedLoginThrottle_LocksAfter5AttemptsFor60Seconds_AndResetsAfterExpiryOrReset()
        {
            authService.Register("ThrottleMe", "RightPass1", 1, "Harbor City", out _);

            for (int i = 0; i < 4; i++)
            {
                var fail = authService.Login("ThrottleMe", "WrongPass", false);
                Assert.IsFalse(fail.Success);
                Assert.AreEqual("invalid_credentials", fail.ErrorCode);
            }

            // 5th failure triggers 60s lockout
            var fifth = authService.Login("ThrottleMe", "WrongPass", false);
            Assert.IsFalse(fifth.Success);
            Assert.AreEqual("account_locked", fifth.ErrorCode);

            // Even the correct password is blocked while locked out
            var blocked = authService.Login("ThrottleMe", "RightPass1", false);
            Assert.IsFalse(blocked.Success);
            Assert.AreEqual("account_locked", blocked.ErrorCode);

            // Advance 61s -> unlocked and valid login succeeds
            fakeUtcNow = fakeUtcNow.AddSeconds(61);
            var unlocked = authService.Login("ThrottleMe", "RightPass1", false);
            Assert.IsTrue(unlocked.Success);

            // Lock again and verify password reset clears lockout immediately
            for (int i = 0; i < 5; i++)
            {
                authService.Login("ThrottleMe", "WrongPass", false);
            }
            Assert.AreEqual("account_locked", authService.Login("ThrottleMe", "RightPass1", false).ErrorCode);

            var reset = authService.ResetPasswordWithSecurityAnswer("ThrottleMe", "harbor city", "NewRightPass2");
            Assert.IsTrue(reset.Success);
            Assert.IsTrue(authService.Login("ThrottleMe", "NewRightPass2", false).Success);
        }

        [Test]
        public void ChangePassword_ValidatesCurrentPasswordAndClearsMustChangeFlag()
        {
            var admin = authService.Register("MainAdmin", "AdminPass1").Account;
            var user = authService.Register("ChangeUser", "StartPass1").Account;
            adminService.IssuePasswordResetToken(admin.Username, "EditorWindow", user.AccountId, out _, out _);

            Assert.IsTrue(authService.Login("ChangeUser", "StartPass1", false).Account.MustChangePassword);

            var wrong = authService.ChangePassword(user.AccountId, "WrongCurrent", "NextPass2");
            Assert.IsFalse(wrong.Success);
            Assert.AreEqual("invalid_credentials", wrong.ErrorCode);

            var ok = authService.ChangePassword(user.AccountId, "StartPass1", "NextPass2");
            Assert.IsTrue(ok.Success);
            Assert.IsFalse(ok.Account.MustChangePassword);
            Assert.IsFalse(authService.CurrentAccount.MustChangePassword);
            Assert.IsTrue(authService.Login("ChangeUser", "NextPass2", false).Success);
        }

        [Test]
        public void AdminService_CrudCharacterModerationAuditAndBackupRestoreRoundTrip()
        {
            var admin = authService.Register("SuperAdmin", "AdminPass1").Account;
            var player = authService.Register("Adventurer", "PlayPass1").Account;

            // ListAccounts with filter
            Assert.AreEqual(2, adminService.ListAccounts().Count);
            var filtered = adminService.ListAccounts("adven");
            Assert.AreEqual(1, filtered.Count);
            Assert.AreEqual(player.AccountId, filtered[0].AccountId);

            // Promote & demote role
            Assert.IsTrue(adminService.SetAccountRole(admin.Username, "EditorWindow", player.AccountId, AccountRole.Admin, out _));
            Assert.AreEqual(AccountRole.Admin, adminService.ListAccounts("Adventurer")[0].Role);
            Assert.IsTrue(adminService.SetAccountRole(admin.Username, "EditorWindow", player.AccountId, AccountRole.Player, out _));
            Assert.AreEqual(AccountRole.Player, adminService.ListAccounts("Adventurer")[0].Role);

            // Create character and moderate stats / items / equipment
            var hero = CharacterSlotData.CreateNew(0, "Marina", CharacterAppearanceData.CreateDefaultTraveler());
            Assert.IsTrue(saveService.SaveCharacter(player.AccountId, hero));

            Assert.IsTrue(adminService.UpdateCharacterStats(
                admin.Username, "InGamePanel", player.AccountId, hero.CharacterId,
                level: 12, xp: 450, gold: 9999, hp: 220, mana: 140, lastZoneId: "whispering_forest", out _));

            Assert.IsTrue(adminService.GrantItemToCharacter(
                admin.Username, "InGamePanel", player.AccountId, hero.CharacterId, "blue_crystal", 5, out _));
            Assert.IsTrue(adminService.GrantItemToCharacter(
                admin.Username, "InGamePanel", player.AccountId, hero.CharacterId, "blue_crystal", 3, out _));
            Assert.IsTrue(adminService.RemoveItemFromCharacter(
                admin.Username, "InGamePanel", player.AccountId, hero.CharacterId, "blue_crystal", 2, out _));
            Assert.IsTrue(adminService.SetCharacterEquipment(
                admin.Username, "InGamePanel", player.AccountId, hero.CharacterId,
                "crystal_blade", "reef_mail", "tidecaller_ring", out _));

            var chars = adminService.GetAccountCharacters(player.AccountId);
            Assert.AreEqual(1, chars.Count);
            Assert.AreEqual(12, chars[0].Level);
            Assert.AreEqual(9999, chars[0].Gold);
            Assert.AreEqual("whispering_forest", chars[0].LastZoneId);
            Assert.AreEqual("crystal_blade", chars[0].EquippedWeaponId);
            Assert.AreEqual("reef_mail", chars[0].EquippedArmorId);
            Assert.AreEqual("tidecaller_ring", chars[0].EquippedAccessoryId);

            int crystalCount = 0;
            for (int i = 0; i < chars[0].InventorySlots.Length; i++)
            {
                if (chars[0].InventorySlots[i].ItemId == "blue_crystal")
                {
                    crystalCount += chars[0].InventorySlots[i].Quantity;
                }
            }
            Assert.AreEqual(6, crystalCount);

            // Create backup snapshot BEFORE destructive reset + account delete
            Assert.IsTrue(adminService.CreateBackupSnapshot(admin.Username, "EditorWindow", out var backupInfo, out _));
            Assert.IsNotNull(backupInfo);
            Assert.IsTrue(Directory.Exists(backupInfo.DirectoryPath));
            Assert.GreaterOrEqual(backupInfo.FileCount, 2);

            var backups = adminService.ListBackups();
            Assert.AreEqual(1, backups.Count);
            Assert.AreEqual(backupInfo.BackupId, backups[0].BackupId);

            // Reset inventory & delete player account
            Assert.IsTrue(adminService.ResetCharacterInventory(admin.Username, "EditorWindow", player.AccountId, hero.CharacterId, out _));
            var resetChar = adminService.GetAccountCharacters(player.AccountId)[0];
            Assert.AreEqual("fishing_rod", resetChar.InventorySlots[0].ItemId);
            Assert.AreEqual(string.Empty, resetChar.EquippedWeaponId);

            Assert.IsTrue(adminService.DeleteAccount(admin.Username, "EditorWindow", player.AccountId, out _));
            Assert.AreEqual(1, adminService.ListAccounts().Count);
            Assert.AreEqual(0, adminService.GetAccountCharacters(player.AccountId).Count);

            // Restore backup snapshot -> player account & modded character return intact
            Assert.IsTrue(adminService.RestoreBackupSnapshot(admin.Username, "EditorWindow", backupInfo.BackupId, out _));
            Assert.AreEqual(2, adminService.ListAccounts().Count);
            var restoredChars = adminService.GetAccountCharacters(player.AccountId);
            Assert.AreEqual(1, restoredChars.Count);
            Assert.AreEqual(12, restoredChars[0].Level);
            Assert.AreEqual(9999, restoredChars[0].Gold);
            Assert.AreEqual("crystal_blade", restoredChars[0].EquippedWeaponId);

            // Audit log recorded all mutations (newest first)
            var audit = adminService.GetAuditLog(50);
            Assert.GreaterOrEqual(audit.Count, 8);
            Assert.AreEqual("RestoreBackupSnapshot", audit[0].Action);
            Assert.AreEqual("SuperAdmin", audit[0].ActorUsername);
        }
    }
}
