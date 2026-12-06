using System;
using System.Collections.Generic;
using System.IO;
using Aetherlands.AppFlow;
using Aetherlands.Coast;
using Aetherlands.Combat;
using Aetherlands.Economy;
using Aetherlands.Networking;
using Aetherlands.Persistence;
using Aetherlands.Vitals;
using Fusion;
using UnityEditor;
using UnityEngine;

namespace Aetherlands.Editor
{
    /// <summary>
    /// Unity Editor Admin Control Center (Tools > Aetherlands > Admin Control Center).
    /// Works in BOTH EditMode & PlayMode directly on LocalJsonAdminService across any
    /// AetherlandsSave profile (default or mppm_*), with 4 tabs:
    /// Accounts & Security, Characters & Economy, Live World & Multiplayer, Audit Log & Backups.
    /// </summary>
    public sealed class AdminControlCenterWindow : EditorWindow
    {
        const string EditorActor = "UnityEditorAdmin";
        const string EditorSurface = "EditorWindow";

        static readonly string[] ZoneOptions =
        {
            AppSceneNames.CoastalCrossingId,
            AppSceneNames.CoastalVillageId,
            AppSceneNames.WhisperingForestId,
            AppSceneNames.SunkenReefArenaId
        };

        readonly string[] localizedTabNames = new string[4];
        readonly string[] localizedZoneLabels = new string[4];

        int activeTab;
        string[] profileNames = { "default" };
        int selectedProfileIndex;
        string currentProfileDir;
        LocalJsonAdminService adminService;

        string statusMessage = string.Empty;
        MessageType statusType = MessageType.Info;

        // Tab 0: Accounts & Security
        string accountSearch = string.Empty;
        string selectedAccountId = string.Empty;
        string banReasonDraft = "Violation of coastal conduct";
        string lastIssuedResetToken = string.Empty;
        string lastIssuedResetUsername = string.Empty;
        Vector2 accountsScroll;

        // Tab 1: Characters & Economy
        string selectedCharacterId = string.Empty;
        int editLevel = 1;
        int editXp;
        int editGold = 50;
        int editHp = 100;
        int editMana = 50;
        int editZoneIndex;
        int grantItemIndex;
        int grantItemQty = 1;
        string editWeaponId = string.Empty;
        string editArmorId = string.Empty;
        string editAccessoryId = string.Empty;
        Vector2 charScroll;

        // Tab 2: Live World & Multiplayer
        string liveBroadcastDraft = string.Empty;
        Vector2 liveScroll;

        // Tab 3: Audit Log & Backups
        string auditSearch = string.Empty;
        string selectedBackupId = string.Empty;
        Vector2 auditScroll;
        Vector2 backupsScroll;

        [MenuItem("Tools/Aetherlands/Admin Control Center", priority = 5)]
        public static void OpenWindow()
        {
            var win = GetWindow<AdminControlCenterWindow>(GameLocalization.T("Aetherlands Admin", "Quản Trị Aetherlands"));
            win.minSize = new Vector2(880f, 560f);
            win.Show();
        }

        void OnEnable()
        {
            GameLocalization.OnLanguageChanged += HandleLanguageChanged;
            UpdateWindowTitle();
            if (string.IsNullOrEmpty(statusMessage))
            {
                statusMessage = GameLocalization.T("Ready.", "Sẵn sàng.");
            }
            RefreshProfiles();
            BindProfileService();
        }

        void OnDisable()
        {
            GameLocalization.OnLanguageChanged -= HandleLanguageChanged;
        }

        void HandleLanguageChanged(GameLanguage _)
        {
            UpdateWindowTitle();
            Repaint();
        }

        void UpdateWindowTitle()
        {
            titleContent = new GUIContent(GameLocalization.T("Aetherlands Admin", "Quản Trị Aetherlands"));
        }

        void OnInspectorUpdate()
        {
            if (Application.isPlaying && activeTab == 2)
            {
                Repaint();
            }
        }

        void RefreshProfiles()
        {
            string baseDir = Path.Combine(Application.persistentDataPath, "AetherlandsSave");
            var list = new List<string> { "default" };
            if (Directory.Exists(baseDir))
            {
                string[] dirs = Directory.GetDirectories(baseDir);
                for (int i = 0; i < dirs.Length; i++)
                {
                    string name = Path.GetFileName(dirs[i]);
                    if (!string.IsNullOrWhiteSpace(name) && !list.Contains(name))
                    {
                        list.Add(name);
                    }
                }
            }

            profileNames = list.ToArray();
            selectedProfileIndex = Mathf.Clamp(selectedProfileIndex, 0, profileNames.Length - 1);
        }

        void BindProfileService()
        {
            string scope = profileNames != null && profileNames.Length > 0
                ? profileNames[Mathf.Clamp(selectedProfileIndex, 0, profileNames.Length - 1)]
                : "default";
            currentProfileDir = Path.Combine(Application.persistentDataPath, "AetherlandsSave", scope);
            var store = new AtomicJsonFileStore(currentProfileDir);
            adminService = new LocalJsonAdminService(store);
        }

        void OnGUI()
        {
            if (adminService == null)
            {
                RefreshProfiles();
                BindProfileService();
            }

            DrawTopHeader();

            localizedTabNames[0] = GameLocalization.T("Accounts & Security", "Tài Khoản & Bảo Mật");
            localizedTabNames[1] = GameLocalization.T("Characters & Economy", "Nhân Vật & Kinh Tế");
            localizedTabNames[2] = GameLocalization.T("Live World & Multiplayer", "Thế Giới & Multiplayer");
            localizedTabNames[3] = GameLocalization.T("Audit Log & Backups", "Nhật Ký & Sao Lưu");

            activeTab = GUILayout.Toolbar(activeTab, localizedTabNames, GUILayout.Height(28f));
            EditorGUILayout.Space(6f);

            switch (activeTab)
            {
                case 0: DrawAccountsTab(); break;
                case 1: DrawCharactersTab(); break;
                case 2: DrawLiveWorldTab(); break;
                case 3: DrawAuditAndBackupsTab(); break;
            }

            GUILayout.FlexibleSpace();
            EditorGUILayout.HelpBox(string.IsNullOrEmpty(statusMessage) ? GameLocalization.T("Ready.", "Sẵn sàng.") : statusMessage, statusType);
        }

        void DrawTopHeader()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label(GameLocalization.T("Aetherlands Admin Control Center", "Trung Tâm Quản Trị Aetherlands"), EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();

                GUILayout.Label(GameLocalization.T("Profile:", "Hồ sơ:"), GUILayout.Width(48f));
                int newIdx = EditorGUILayout.Popup(selectedProfileIndex, profileNames, EditorStyles.toolbarPopup, GUILayout.Width(150f));
                if (newIdx != selectedProfileIndex)
                {
                    selectedProfileIndex = newIdx;
                    selectedAccountId = string.Empty;
                    selectedCharacterId = string.Empty;
                    BindProfileService();
                    SetStatus(GameLocalization.TF("Switched profile to '{0}'.", "Đã chuyển hồ sơ sang '{0}'.", profileNames[selectedProfileIndex]), MessageType.Info);
                }

                var refreshContent = new GUIContent(
                    GameLocalization.T("Refresh", "Làm Mới"),
                    GameLocalization.T("Reload profiles and account data from disk", "Tải lại danh sách hồ sơ và dữ liệu từ ổ đĩa"));
                if (GUILayout.Button(refreshContent, EditorStyles.toolbarButton, GUILayout.Width(68f)))
                {
                    RefreshProfiles();
                    BindProfileService();
                    SetStatus(GameLocalization.T("Refreshed profile data.", "Đã làm mới dữ liệu hồ sơ."), MessageType.Info);
                }

                var langToggleContent = new GUIContent(
                    GameLocalization.IsVietnamese ? "VI | English" : "EN | Tiếng Việt",
                    GameLocalization.T("Switch between English and Vietnamese (synced with Play Mode)", "Chuyển đổi giữa Tiếng Anh và Tiếng Việt (đồng bộ với Play Mode)"));
                if (GUILayout.Button(langToggleContent, EditorStyles.toolbarButton, GUILayout.Width(112f)))
                {
                    GameLocalization.ToggleLanguage();
                    UpdateWindowTitle();
                    SetStatus(GameLocalization.T("Language switched to English.", "Đã chuyển ngôn ngữ sang Tiếng Việt."), MessageType.Info);
                    Repaint();
                }

                var folderContent = new GUIContent(
                    GameLocalization.T("Open Folder", "Mở Thư Mục"),
                    GameLocalization.T("Reveal the active save profile folder in Explorer", "Mở thư mục lưu dữ liệu hồ sơ hiện tại"));
                if (GUILayout.Button(folderContent, EditorStyles.toolbarButton, GUILayout.Width(86f)))
                {
                    Directory.CreateDirectory(currentProfileDir);
                    EditorUtility.RevealInFinder(currentProfileDir);
                }
            }

            string modeLabel = Application.isPlaying
                ? GameLocalization.T("PLAY MODE (Live Sync Enabled)", "PLAY MODE (Đồng Bộ Trực Tiếp)")
                : GameLocalization.T("EDIT MODE", "CHẾ ĐỘ CHỈNH SỬA (EDIT MODE)");
            EditorGUILayout.LabelField(
                GameLocalization.TF("Save Directory: {0}  |  Mode: {1}", "Thư mục lưu: {0}  |  Chế độ: {1}", currentProfileDir, modeLabel),
                EditorStyles.miniLabel);
            EditorGUILayout.Space(4f);
        }

        // =====================================================================
        // TAB 0: ACCOUNTS & SECURITY
        // =====================================================================
        void DrawAccountsTab()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(GameLocalization.T("Search:", "Tìm kiếm:"), GUILayout.Width(62f));
                accountSearch = EditorGUILayout.TextField(accountSearch);
                if (GUILayout.Button(GameLocalization.T("Clear", "Xóa"), GUILayout.Width(54f)))
                {
                    accountSearch = string.Empty;
                }
            }

            var accounts = adminService.ListAccounts(accountSearch);
            AccountRecord selected = null;

            using (new EditorGUILayout.HorizontalScope())
            {
                var makeFirstAdminContent = new GUIContent(
                    GameLocalization.T("Make First Account Admin", "Cấp Quyền Admin Cho Tài Khoản Đầu Tiên"),
                    GameLocalization.T("Promote the first registered account in this profile to Admin role", "Thăng cấp tài khoản đầu tiên trong hồ sơ này thành Admin"));
                if (GUILayout.Button(makeFirstAdminContent, GUILayout.Height(24f)))
                {
                    var all = adminService.ListAccounts(null);
                    if (all.Count > 0)
                    {
                        bool ok = adminService.SetAccountRole(EditorActor, EditorSurface, all[0].AccountId, AccountRole.Admin, out string msg);
                        SetStatus(ok
                            ? GameLocalization.TF("Promoted '{0}' to Admin.", "Đã thăng cấp '{0}' thành Admin.", all[0].Username)
                            : msg,
                            ok ? MessageType.Info : MessageType.Error);
                    }
                    else
                    {
                        SetStatus(GameLocalization.T("No accounts exist in this profile yet.", "Chưa có tài khoản nào trong hồ sơ này."), MessageType.Warning);
                    }
                }
            }

            EditorGUILayout.Space(4f);

            using (new EditorGUILayout.HorizontalScope())
            {
                // Left column: Account List
                using (new EditorGUILayout.VerticalScope("box", GUILayout.Width(350f), GUILayout.ExpandHeight(true)))
                {
                    EditorGUILayout.LabelField(GameLocalization.TF("Accounts ({0})", "Tài khoản ({0})", accounts.Count), EditorStyles.boldLabel);
                    accountsScroll = EditorGUILayout.BeginScrollView(accountsScroll);
                    for (int i = 0; i < accounts.Count; i++)
                    {
                        AccountRecord acc = accounts[i];
                        bool isSel = string.Equals(acc.AccountId, selectedAccountId, StringComparison.Ordinal);
                        if (isSel) selected = acc;

                        string roleBadge = acc.Role == AccountRole.Admin ? "[ADMIN] " : string.Empty;
                        string banBadge = acc.IsBanned ? GameLocalization.T(" [BANNED]", " [BỊ KHÓA]") : string.Empty;
                        string label = $"{roleBadge}{acc.Username}{banBadge}";

                        GUIStyle btnStyle = isSel ? EditorStyles.miniButtonMid : EditorStyles.miniButton;
                        Color prevBg = GUI.backgroundColor;
                        if (isSel) GUI.backgroundColor = new Color(0.55f, 0.85f, 0.95f);
                        if (GUILayout.Button(label, btnStyle, GUILayout.Height(24f)))
                        {
                            selectedAccountId = acc.AccountId;
                            selected = acc;
                            selectedCharacterId = string.Empty;
                        }
                        GUI.backgroundColor = prevBg;
                    }
                    EditorGUILayout.EndScrollView();
                }

                // Right column: Account Details & Security Actions
                using (new EditorGUILayout.VerticalScope("box", GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)))
                {
                    if (selected == null)
                    {
                        EditorGUILayout.HelpBox(
                            GameLocalization.T(
                                "Select an account from the list to manage role, password reset tokens, bans, or deletion.",
                                "Chọn một tài khoản từ danh sách để quản lý quyền, cấp mã đặt lại mật khẩu, khóa/mở khóa hoặc xóa tài khoản."),
                            MessageType.Info);
                    }
                    else
                    {
                        string roleDisplay = selected.Role == AccountRole.Admin
                            ? GameLocalization.T("Admin", "Quản trị viên (Admin)")
                            : GameLocalization.T("Player", "Người chơi (Player)");
                        string statusDisplay = selected.IsBanned
                            ? GameLocalization.TF("BANNED ({0})", "BỊ KHÓA ({0})", selected.BanReason)
                            : GameLocalization.T("Active", "Đang hoạt động");
                        string secQuestionDisplay = !string.IsNullOrEmpty(selected.SecurityAnswerHash)
                            ? GameLocalization.GetSecurityQuestion(selected.SecurityQuestionId)
                            : GameLocalization.T("(Not configured)", "(Chưa thiết lập)");

                        EditorGUILayout.LabelField(GameLocalization.TF("Selected Account: {0}", "Tài khoản đang chọn: {0}", selected.Username), EditorStyles.boldLabel);
                        EditorGUILayout.LabelField(GameLocalization.T("Account ID:", "Mã tài khoản:"), selected.AccountId);
                        EditorGUILayout.LabelField(GameLocalization.T("Role:", "Quyền hạn:"), roleDisplay);
                        EditorGUILayout.LabelField(GameLocalization.T("Status:", "Trạng thái:"), statusDisplay);
                        EditorGUILayout.LabelField(GameLocalization.T("Must Change Password:", "Bắt buộc đổi mật khẩu:"), selected.MustChangePassword ? GameLocalization.T("Yes", "Có") : GameLocalization.T("No", "Không"));
                        EditorGUILayout.LabelField(GameLocalization.T("Security Question:", "Câu hỏi bảo mật:"), secQuestionDisplay);
                        EditorGUILayout.LabelField(GameLocalization.T("Failed Logins:", "Số lần đăng nhập sai:"), selected.FailedLoginAttempts.ToString());
                        EditorGUILayout.LabelField(GameLocalization.T("Created UTC:", "Ngày tạo (UTC):"), selected.CreatedUtc ?? "-");

                        EditorGUILayout.Space(8f);
                        EditorGUILayout.LabelField(GameLocalization.T("Role & Access", "Quyền Hạn & Truy Cập"), EditorStyles.boldLabel);
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            bool isAdmin = selected.Role == AccountRole.Admin;
                            string roleBtnLabel = isAdmin
                                ? GameLocalization.T("Demote to Player", "Hạ Cấp Xuống Người Chơi")
                                : GameLocalization.T("Promote to Admin", "Thăng Cấp Lên Admin");
                            if (GUILayout.Button(roleBtnLabel, GUILayout.Height(26f)))
                            {
                                AccountRole targetRole = isAdmin ? AccountRole.Player : AccountRole.Admin;
                                bool ok = adminService.SetAccountRole(EditorActor, EditorSurface, selected.AccountId, targetRole, out string msg);
                                SetStatus(ok
                                    ? (targetRole == AccountRole.Admin
                                        ? GameLocalization.TF("Promoted '{0}' to Admin.", "Đã thăng cấp '{0}' thành Admin.", selected.Username)
                                        : GameLocalization.TF("Demoted '{0}' to Player.", "Đã hạ cấp '{0}' xuống Người chơi.", selected.Username))
                                    : msg,
                                    ok ? MessageType.Info : MessageType.Error);
                            }

                            if (GUILayout.Button(GameLocalization.T("Inspect Characters >", "Xem Nhân Vật >"), GUILayout.Height(26f)))
                            {
                                activeTab = 1;
                                LoadSelectedAccountCharacters(selected.AccountId);
                            }
                        }

                        EditorGUILayout.Space(8f);
                        EditorGUILayout.LabelField(GameLocalization.T("Password Recovery Token (24h)", "Mã Khôi Phục Mật Khẩu (24 giờ)"), EditorStyles.boldLabel);
                        var resetBtnContent = new GUIContent(
                            GameLocalization.T("Issue Reset Token 24h (Copy to Clipboard)", "Cấp Mã Đặt Lại 24h (Tự Sao Chép)"),
                            GameLocalization.T("Generates a one-time 8-character Admin reset token and copies it to clipboard", "Tạo mã đặt lại mật khẩu 8 ký tự dùng một lần và tự động sao chép"));
                        if (GUILayout.Button(resetBtnContent, GUILayout.Height(28f)))
                        {
                            bool ok = adminService.IssuePasswordResetToken(EditorActor, EditorSurface, selected.AccountId, out string tempCode, out string msg);
                            if (ok)
                            {
                                lastIssuedResetToken = tempCode;
                                lastIssuedResetUsername = selected.Username;
                                EditorGUIUtility.systemCopyBuffer = tempCode;
                                SetStatus(GameLocalization.TF(
                                    "Issued reset token {0} for '{1}' (copied to clipboard).",
                                    "Đã cấp mã đặt lại {0} cho '{1}' (đã sao chép vào bộ nhớ tạm).",
                                    tempCode, selected.Username), MessageType.Info);
                            }
                            else
                            {
                                SetStatus(msg, MessageType.Error);
                            }
                        }

                        if (!string.IsNullOrEmpty(lastIssuedResetToken) && string.Equals(lastIssuedResetUsername, selected.Username, StringComparison.Ordinal))
                        {
                            EditorGUILayout.HelpBox(
                                GameLocalization.TF(
                                    "Active Reset Token for {0}:  {1}\n(Copied to clipboard. User enters this on Auth -> Forgot Password -> Recovery / Admin Code.)",
                                    "Mã Đặt Lại Đang Hiệu Lực cho {0}:  {1}\n(Đã sao chép. Người chơi nhập mã này tại màn Đăng Nhập -> Quên Mật Khẩu -> Mã Khôi Phục / Admin.)",
                                    lastIssuedResetUsername, lastIssuedResetToken),
                                MessageType.Warning);
                        }

                        EditorGUILayout.Space(8f);
                        EditorGUILayout.LabelField(GameLocalization.T("Ban / Unban", "Khóa / Mở Khóa Tài Khoản"), EditorStyles.boldLabel);
                        banReasonDraft = EditorGUILayout.TextField(GameLocalization.T("Ban Reason", "Lý Do Khóa"), banReasonDraft);
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            if (!selected.IsBanned)
                            {
                                if (GUILayout.Button(GameLocalization.T("Ban Account", "Khóa Tài Khoản"), GUILayout.Height(26f)))
                                {
                                    bool ok = adminService.SetAccountBan(EditorActor, EditorSurface, selected.AccountId, true, banReasonDraft, out string msg);
                                    SetStatus(ok
                                        ? GameLocalization.TF("Banned account '{0}'.", "Đã khóa tài khoản '{0}'.", selected.Username)
                                        : msg,
                                        ok ? MessageType.Warning : MessageType.Error);
                                }
                            }
                            else
                            {
                                if (GUILayout.Button(GameLocalization.T("Unban Account", "Mở Khóa Tài Khoản"), GUILayout.Height(26f)))
                                {
                                    bool ok = adminService.SetAccountBan(EditorActor, EditorSurface, selected.AccountId, false, string.Empty, out string msg);
                                    SetStatus(ok
                                        ? GameLocalization.TF("Unbanned account '{0}'.", "Đã mở khóa tài khoản '{0}'.", selected.Username)
                                        : msg,
                                        ok ? MessageType.Info : MessageType.Error);
                                }
                            }
                        }

                        EditorGUILayout.Space(12f);
                        Color prev = GUI.backgroundColor;
                        GUI.backgroundColor = new Color(0.95f, 0.45f, 0.45f);
                        if (GUILayout.Button(GameLocalization.T("Delete Account (Creates Auto-Backup First)", "Xóa Tài Khoản (Tự Động Sao Lưu Trước)"), GUILayout.Height(28f)))
                        {
                            if (EditorUtility.DisplayDialog(
                                GameLocalization.T("Delete Account", "Xóa Tài Khoản"),
                                GameLocalization.TF(
                                    "Create a backup snapshot and permanently delete account '{0}'?",
                                    "Tạo bản sao lưu tự động và xóa vĩnh viễn tài khoản '{0}'?",
                                    selected.Username),
                                GameLocalization.T("Delete", "Xóa"),
                                GameLocalization.T("Cancel", "Hủy")))
                            {
                                string deletedName = selected.Username;
                                adminService.CreateBackupSnapshot(EditorActor, EditorSurface, out _, out _);
                                bool ok = adminService.DeleteAccount(EditorActor, EditorSurface, selected.AccountId, out string msg);
                                if (ok)
                                {
                                    selectedAccountId = string.Empty;
                                    selectedCharacterId = string.Empty;
                                }
                                SetStatus(ok
                                    ? GameLocalization.TF("Backed up and deleted account '{0}'.", "Đã sao lưu và xóa tài khoản '{0}'.", deletedName)
                                    : msg,
                                    ok ? MessageType.Warning : MessageType.Error);
                            }
                        }
                        GUI.backgroundColor = prev;
                    }
                }
            }
        }

        // =====================================================================
        // TAB 1: CHARACTERS & ECONOMY
        // =====================================================================
        void DrawCharactersTab()
        {
            var accounts = adminService.ListAccounts(null);
            if (accounts.Count == 0)
            {
                EditorGUILayout.HelpBox(GameLocalization.T("No accounts found in this profile.", "Không tìm thấy tài khoản nào trong hồ sơ này."), MessageType.Info);
                return;
            }

            string[] accLabels = new string[accounts.Count];
            int currentAccIdx = 0;
            for (int i = 0; i < accounts.Count; i++)
            {
                string roleStr = accounts[i].Role == AccountRole.Admin
                    ? GameLocalization.T("Admin", "Admin")
                    : GameLocalization.T("Player", "Người chơi");
                accLabels[i] = $"{accounts[i].Username} ({roleStr})";
                if (string.Equals(accounts[i].AccountId, selectedAccountId, StringComparison.Ordinal))
                {
                    currentAccIdx = i;
                }
            }

            int newAccIdx = EditorGUILayout.Popup(GameLocalization.T("Account", "Tài Khoản"), currentAccIdx, accLabels);
            string activeAccountId = accounts[newAccIdx].AccountId;
            if (!string.Equals(activeAccountId, selectedAccountId, StringComparison.Ordinal))
            {
                selectedAccountId = activeAccountId;
                selectedCharacterId = string.Empty;
            }

            var chars = adminService.GetAccountCharacters(selectedAccountId);
            if (chars == null || chars.Count == 0)
            {
                EditorGUILayout.HelpBox(GameLocalization.T("This account has no saved characters yet.", "Tài khoản này chưa có nhân vật nào được lưu."), MessageType.Info);
                return;
            }

            CharacterSlotData selectedChar = null;
            using (new EditorGUILayout.HorizontalScope())
            {
                for (int i = 0; i < chars.Count; i++)
                {
                    var ch = chars[i];
                    bool isSel = string.Equals(ch.CharacterId, selectedCharacterId, StringComparison.Ordinal);
                    if (isSel) selectedChar = ch;

                    Color prev = GUI.backgroundColor;
                    if (isSel) GUI.backgroundColor = new Color(0.55f, 0.85f, 0.95f);
                    string slotBtnLabel = GameLocalization.TF(
                        "Slot {0}: {1} (Lv.{2})",
                        "Ô {0}: {1} (Cấp {2})",
                        ch.SlotIndex + 1, ch.DisplayName, ch.Level);
                    if (GUILayout.Button(slotBtnLabel, GUILayout.Height(26f)))
                    {
                        SelectCharacterForEditing(ch);
                        selectedChar = ch;
                    }
                    GUI.backgroundColor = prev;
                }
            }

            if (selectedChar == null)
            {
                SelectCharacterForEditing(chars[0]);
                selectedChar = chars[0];
            }

            charScroll = EditorGUILayout.BeginScrollView(charScroll);

            // Stats section
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField(GameLocalization.TF("Character Stats: {0}", "Chỉ Số Nhân Vật: {0}", selectedChar.DisplayName), EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    editLevel = EditorGUILayout.IntField(GameLocalization.T("Level", "Cấp Độ"), editLevel);
                    editXp = EditorGUILayout.IntField(GameLocalization.T("XP", "Kinh Nghiệm (XP)"), editXp);
                    editGold = EditorGUILayout.IntField(GameLocalization.T("Gold", "Vàng"), editGold);
                }

                for (int i = 0; i < ZoneOptions.Length; i++)
                {
                    localizedZoneLabels[i] = $"{GameLocalization.GetZoneName(ZoneOptions[i], ZoneOptions[i])} ({ZoneOptions[i]})";
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    editHp = EditorGUILayout.IntField(GameLocalization.T("HP", "Máu (HP)"), editHp);
                    editMana = EditorGUILayout.IntField(GameLocalization.T("Mana", "Năng Lượng (MP)"), editMana);
                    editZoneIndex = EditorGUILayout.Popup(GameLocalization.T("Last Zone", "Khu Vực"), editZoneIndex, localizedZoneLabels);
                }

                var saveStatsContent = new GUIContent(
                    GameLocalization.T("Save & Push Live (if Playing)", "Lưu & Đẩy Trực Tiếp (Nếu Đang Chơi)"),
                    GameLocalization.T("Persist character stats to JSON and immediately update the live character in Play Mode", "Lưu chỉ số nhân vật vào JSON và cập nhật ngay vào nhân vật đang chơi"));
                if (GUILayout.Button(saveStatsContent, GUILayout.Height(26f)))
                {
                    string zoneId = ZoneOptions[Mathf.Clamp(editZoneIndex, 0, ZoneOptions.Length - 1)];
                    bool ok = adminService.UpdateCharacterStats(EditorActor, EditorSurface, selectedAccountId, selectedChar.CharacterId, editLevel, editXp, editGold, editHp, editMana, zoneId, out string msg);
                    if (ok) PushLiveCharacterUpdateIfActive(selectedAccountId, selectedChar.CharacterId);
                    SetStatus(ok
                        ? GameLocalization.TF("Saved stats for '{0}'.", "Đã lưu chỉ số cho nhân vật '{0}'.", selectedChar.DisplayName)
                        : msg,
                        ok ? MessageType.Info : MessageType.Error);
                }
            }

            EditorGUILayout.Space(4f);

            // Grant / Remove Item section (all 25 DefaultItemData items)
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField(GameLocalization.T("Inventory Grant / Remove (All 25 Items)", "Cấp / Xóa Vật Phẩm (Tất Cả 25 Loại)"), EditorStyles.boldLabel);
                string[] itemLabels = new string[DefaultItemData.Entries.Length];
                for (int i = 0; i < DefaultItemData.Entries.Length; i++)
                {
                    var spec = DefaultItemData.Entries[i].Spec;
                    string locName = GameLocalization.GetItemName(spec.Id, spec.DisplayName);
                    itemLabels[i] = $"{locName} ({spec.Id})";
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    grantItemIndex = EditorGUILayout.Popup(GameLocalization.T("Item", "Vật Phẩm"), Mathf.Clamp(grantItemIndex, 0, itemLabels.Length - 1), itemLabels);
                    grantItemQty = Mathf.Max(1, EditorGUILayout.IntField(GameLocalization.T("Qty", "SL"), grantItemQty, GUILayout.Width(160f)));
                }

                var chosenSpec = DefaultItemData.Entries[Mathf.Clamp(grantItemIndex, 0, DefaultItemData.Entries.Length - 1)].Spec;
                string chosenItemId = chosenSpec.Id;
                string chosenItemName = GameLocalization.GetItemName(chosenSpec.Id, chosenSpec.DisplayName);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(GameLocalization.T("Grant Item", "Cấp Vật Phẩm"), GUILayout.Height(24f)))
                    {
                        bool ok = adminService.GrantItemToCharacter(EditorActor, EditorSurface, selectedAccountId, selectedChar.CharacterId, chosenItemId, grantItemQty, out string msg);
                        if (ok) PushLiveCharacterUpdateIfActive(selectedAccountId, selectedChar.CharacterId);
                        SetStatus(ok
                            ? GameLocalization.TF("Granted {0}x {1} to '{2}'.", "Đã cấp {0}x {1} cho '{2}'.", grantItemQty, chosenItemName, selectedChar.DisplayName)
                            : msg,
                            ok ? MessageType.Info : MessageType.Error);
                    }

                    if (GUILayout.Button(GameLocalization.T("Remove Item", "Xóa Vật Phẩm"), GUILayout.Height(24f)))
                    {
                        bool ok = adminService.RemoveItemFromCharacter(EditorActor, EditorSurface, selectedAccountId, selectedChar.CharacterId, chosenItemId, grantItemQty, out string msg);
                        if (ok) PushLiveCharacterUpdateIfActive(selectedAccountId, selectedChar.CharacterId);
                        SetStatus(ok
                            ? GameLocalization.TF("Removed {0}x {1} from '{2}'.", "Đã xóa {0}x {1} khỏi '{2}'.", grantItemQty, chosenItemName, selectedChar.DisplayName)
                            : msg,
                            ok ? MessageType.Info : MessageType.Error);
                    }

                    if (GUILayout.Button(GameLocalization.T("Reset Inventory", "Đặt Lại Túi Đồ"), GUILayout.Height(24f)))
                    {
                        if (EditorUtility.DisplayDialog(
                            GameLocalization.T("Reset Inventory", "Đặt Lại Túi Đồ"),
                            GameLocalization.TF("Clear and reset inventory for '{0}'?", "Xóa sạch và đặt lại túi đồ cho nhân vật '{0}'?", selectedChar.DisplayName),
                            GameLocalization.T("Reset", "Đặt Lại"),
                            GameLocalization.T("Cancel", "Hủy")))
                        {
                            bool ok = adminService.ResetCharacterInventory(EditorActor, EditorSurface, selectedAccountId, selectedChar.CharacterId, out string msg);
                            if (ok) PushLiveCharacterUpdateIfActive(selectedAccountId, selectedChar.CharacterId);
                            SetStatus(ok
                                ? GameLocalization.TF("Reset inventory for '{0}'.", "Đã đặt lại túi đồ cho '{0}'.", selectedChar.DisplayName)
                                : msg,
                                ok ? MessageType.Warning : MessageType.Error);
                        }
                    }
                }
            }

            EditorGUILayout.Space(4f);

            // Equipment section
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField(GameLocalization.T("Equipment Slots (leave blank to unequip)", "Ô Trang Bị (để trống để tháo)"), EditorStyles.boldLabel);
                editWeaponId = EditorGUILayout.TextField(GameLocalization.T("Weapon ID", "Mã Vũ Khí"), editWeaponId);
                editArmorId = EditorGUILayout.TextField(GameLocalization.T("Armor ID", "Mã Giáp"), editArmorId);
                editAccessoryId = EditorGUILayout.TextField(GameLocalization.T("Accessory ID", "Mã Phụ Kiện"), editAccessoryId);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(GameLocalization.T("Save Equipment", "Lưu Trang Bị"), GUILayout.Height(24f)))
                    {
                        bool ok = adminService.SetCharacterEquipment(EditorActor, EditorSurface, selectedAccountId, selectedChar.CharacterId, editWeaponId, editArmorId, editAccessoryId, out string msg);
                        if (ok) PushLiveCharacterUpdateIfActive(selectedAccountId, selectedChar.CharacterId);
                        SetStatus(ok
                            ? GameLocalization.TF("Updated equipment for '{0}'.", "Đã cập nhật trang bị cho '{0}'.", selectedChar.DisplayName)
                            : msg,
                            ok ? MessageType.Info : MessageType.Error);
                    }

                    if (GUILayout.Button(GameLocalization.T("Unequip All", "Tháo Toàn Bộ"), GUILayout.Height(24f)))
                    {
                        editWeaponId = string.Empty;
                        editArmorId = string.Empty;
                        editAccessoryId = string.Empty;
                        bool ok = adminService.SetCharacterEquipment(EditorActor, EditorSurface, selectedAccountId, selectedChar.CharacterId, string.Empty, string.Empty, string.Empty, out string msg);
                        if (ok) PushLiveCharacterUpdateIfActive(selectedAccountId, selectedChar.CharacterId);
                        SetStatus(ok
                            ? GameLocalization.TF("Unequipped all gear on '{0}'.", "Đã tháo toàn bộ trang bị của '{0}'.", selectedChar.DisplayName)
                            : msg,
                            ok ? MessageType.Info : MessageType.Error);
                    }
                }
            }

            EditorGUILayout.Space(4f);

            // Current Inventory Listing
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField(GameLocalization.T("Current Inventory Contents", "Vật Phẩm Hiện Có Trong Túi"), EditorStyles.boldLabel);
                int nonEmpty = 0;
                if (selectedChar.InventorySlots != null)
                {
                    for (int i = 0; i < selectedChar.InventorySlots.Length; i++)
                    {
                        var slot = selectedChar.InventorySlots[i];
                        if (!string.IsNullOrWhiteSpace(slot.ItemId) && slot.Quantity > 0)
                        {
                            nonEmpty++;
                            string localizedItem = GameLocalization.GetItemName(slot.ItemId, slot.ItemId);
                            EditorGUILayout.LabelField(GameLocalization.TF(
                                "Slot {0:00}: {1} ({2}) x{3}",
                                "Ô {0:00}: {1} ({2}) x{3}",
                                i, localizedItem, slot.ItemId, slot.Quantity));
                        }
                    }
                }
                if (nonEmpty == 0)
                {
                    EditorGUILayout.LabelField(GameLocalization.T("(Inventory is empty)", "(Túi đồ đang trống)"), EditorStyles.miniLabel);
                }
            }

            EditorGUILayout.EndScrollView();
        }

        void LoadSelectedAccountCharacters(string accountId)
        {
            var chars = adminService.GetAccountCharacters(accountId);
            if (chars != null && chars.Count > 0)
            {
                SelectCharacterForEditing(chars[0]);
            }
        }

        void SelectCharacterForEditing(CharacterSlotData ch)
        {
            selectedCharacterId = ch.CharacterId;
            editLevel = Mathf.Max(1, ch.Level);
            editXp = Mathf.Max(0, ch.Xp);
            editGold = Mathf.Max(0, ch.Gold);
            editHp = Mathf.Max(1, ch.Hp);
            editMana = Mathf.Max(0, ch.Mana);
            editWeaponId = ch.EquippedWeaponId ?? string.Empty;
            editArmorId = ch.EquippedArmorId ?? string.Empty;
            editAccessoryId = ch.EquippedAccessoryId ?? string.Empty;
            editZoneIndex = 0;
            for (int i = 0; i < ZoneOptions.Length; i++)
            {
                if (string.Equals(ZoneOptions[i], ch.LastZoneId, StringComparison.OrdinalIgnoreCase))
                {
                    editZoneIndex = i;
                    break;
                }
            }
        }

        void PushLiveCharacterUpdateIfActive(string accountId, string characterId)
        {
            if (!Application.isPlaying) return;
            var session = AppSessionRoot.Instance;
            if (session == null || session.ActiveCharacter == null) return;
            if (!string.Equals(session.ActiveCharacter.CharacterId, characterId, StringComparison.Ordinal)) return;

            var refreshedChars = adminService.GetAccountCharacters(accountId);
            for (int i = 0; i < refreshedChars.Count; i++)
            {
                if (string.Equals(refreshedChars[i].CharacterId, characterId, StringComparison.Ordinal))
                {
                    session.SetActiveCharacter(refreshedChars[i]);
                    var inv = UnityEngine.Object.FindFirstObjectByType<PlayerInventory>();
                    var vitals = UnityEngine.Object.FindFirstObjectByType<PlayerVitals>();
                    session.ApplyActiveCharacterToLive(inv, vitals, null);
                    SelectCharacterForEditing(refreshedChars[i]);
                    break;
                }
            }
        }

        // =====================================================================
        // TAB 2: LIVE WORLD & MULTIPLAYER
        // =====================================================================
        void DrawLiveWorldTab()
        {
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    GameLocalization.T(
                        "Enter Unity Play Mode to control the live world, inspect active Photon Fusion Shared Mode rooms, kick/mute peers, broadcast messages, or respawn enemies & Boss.",
                        "Vào Unity Play Mode để điều khiển thế giới trực tiếp, xem phòng Photon Fusion Shared Mode đang mở, đuổi/cấm chat người chơi, gửi thông báo toàn phòng hoặc hồi sinh quái & Boss."),
                    MessageType.Info);
                return;
            }

            var runner = UnityEngine.Object.FindFirstObjectByType<CoastalSessionRunner>();
            var record = CoastalWorldRecord.Active;
            bool inShared = runner != null && runner.IsInSharedRoom && runner.Runner != null;

            liveScroll = EditorGUILayout.BeginScrollView(liveScroll);

            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField(GameLocalization.T("Live Session Info", "Thông Tin Phiên Chơi Trực Tiếp"), EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    GameLocalization.T("Mode:", "Chế độ:"),
                    inShared ? GameLocalization.T("Photon Fusion 2 Shared Mode", "Photon Fusion 2 Shared Mode (Đa người chơi)") : GameLocalization.T("Local Solo", "Chơi Đơn (Local Solo)"));
                if (inShared)
                {
                    EditorGUILayout.LabelField(GameLocalization.T("Room Name:", "Tên phòng:"), runner.ActiveRoomName);
                    EditorGUILayout.LabelField(GameLocalization.T("Peers:", "Người chơi:"), $"{runner.PeerCount} / {runner.MaxPlayers}");
                    EditorGUILayout.LabelField(GameLocalization.T("Role:", "Vai trò:"), runner.IsMasterClient ? GameLocalization.T("Master Client", "Chủ Phòng (Master)") : GameLocalization.T("Peer", "Thành Viên (Peer)"));
                }
            }

            EditorGUILayout.Space(4f);

            // System Broadcast
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField(GameLocalization.T("System Broadcast", "Thông Báo Hệ Thống"), EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    liveBroadcastDraft = EditorGUILayout.TextField(liveBroadcastDraft);
                    if (GUILayout.Button(GameLocalization.T("Send Broadcast", "Gửi Thông Báo"), GUILayout.Width(130f)))
                    {
                        if (!string.IsNullOrWhiteSpace(liveBroadcastDraft))
                        {
                            string trimmed = liveBroadcastDraft.Trim();
                            DispatchEditorWorldCommand(runner, AdminWorldCommandKind.BroadcastSystem, 0, trimmed);
                            adminService.RecordAudit(EditorActor, EditorSurface, "BroadcastSystem", "room", trimmed);
                            SetStatus(GameLocalization.TF("Broadcast sent: {0}", "Đã gửi thông báo: {0}", trimmed), MessageType.Info);
                            liveBroadcastDraft = string.Empty;
                        }
                    }
                }
            }

            EditorGUILayout.Space(4f);

            // World Actions
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField(GameLocalization.T("World Controls", "Điều Khiển Thế Giới"), EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(GameLocalization.T("Reset Forest Nodes", "Reset Tài Nguyên Rừng"), GUILayout.Height(26f)))
                    {
                        DispatchEditorWorldCommand(runner, AdminWorldCommandKind.ResetForestNodes, 0, string.Empty);
                        adminService.RecordAudit(EditorActor, EditorSurface, "ResetForestNodes", "world", "Editor trigger");
                        SetStatus(GameLocalization.T("Forest resource nodes reset.", "Đã đặt lại tài nguyên rừng."), MessageType.Info);
                    }

                    if (GUILayout.Button(GameLocalization.T("Respawn Enemies & Boss", "Hồi Sinh Quái & Boss"), GUILayout.Height(26f)))
                    {
                        DispatchEditorWorldCommand(runner, AdminWorldCommandKind.RespawnEnemies, 0, string.Empty);
                        adminService.RecordAudit(EditorActor, EditorSurface, "RespawnEnemies", "world", "Editor trigger");
                        SetStatus(GameLocalization.T("Respawned enemies & boss.", "Đã hồi sinh quái & Boss."), MessageType.Info);
                    }

                    if (GUILayout.Button(GameLocalization.T("Clear Encounter Grants", "Xóa Sổ Thưởng Boss"), GUILayout.Height(26f)))
                    {
                        DispatchEditorWorldCommand(runner, AdminWorldCommandKind.ClearEncounterGrants, 0, string.Empty);
                        adminService.RecordAudit(EditorActor, EditorSurface, "ClearEncounterGrants", "world", "Editor trigger");
                        SetStatus(GameLocalization.T("Cleared encounter reward grants.", "Đã xóa sổ thưởng Boss."), MessageType.Info);
                    }
                }
            }

            EditorGUILayout.Space(4f);

            // Day / Night Cycle controls
            DrawLiveDayNightSection(record);

            EditorGUILayout.Space(4f);

            // Dynamic Weather & Aether Storm controls
            DrawLiveWeatherSection(runner, record);

            EditorGUILayout.Space(4f);

            // Peer Roster
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField(GameLocalization.T("Connected Peer Roster", "Danh Sách Người Chơi Trong Phòng"), EditorStyles.boldLabel);
                if (!inShared)
                {
                    EditorGUILayout.LabelField(GameLocalization.T("Not connected to a Shared Mode room.", "Chưa kết nối vào phòng Shared Mode nào."), EditorStyles.miniLabel);
                }
                else
                {
                    PlayerRef local = runner.LocalPlayer;
                    PlayerRef master = runner.MasterClient;
                    foreach (PlayerRef peer in runner.Runner.ActivePlayers)
                    {
                        bool isLocal = peer == local;
                        bool isMaster = peer == master;
                        bool isMuted = record != null && record.IsPlayerMuted(peer.PlayerId);
                        string pName = runner.GetPeerDisplayName(peer);

                        using (new EditorGUILayout.HorizontalScope("box"))
                        {
                            string tags = (isMaster ? GameLocalization.T(" [Master]", " [Chủ]") : string.Empty)
                                + (isLocal ? GameLocalization.T(" [You]", " [Bạn]") : string.Empty)
                                + (isMuted ? GameLocalization.T(" [MUTED]", " [BỊ CẤM CHAT]") : string.Empty);
                            EditorGUILayout.LabelField($"#{peer.PlayerId}  {pName}{tags}");
                            using (new EditorGUI.DisabledScope(isLocal))
                            {
                                string muteLabel = isMuted
                                    ? GameLocalization.T("Unmute", "Bỏ cấm")
                                    : GameLocalization.T("Mute", "Cấm chat");
                                if (GUILayout.Button(muteLabel, GUILayout.Width(80f)))
                                {
                                    var kind = isMuted ? AdminWorldCommandKind.UnmutePlayer : AdminWorldCommandKind.MutePlayer;
                                    DispatchEditorWorldCommand(runner, kind, peer.PlayerId, pName);
                                    adminService.RecordAudit(EditorActor, EditorSurface, kind.ToString(), peer.PlayerId.ToString(), pName);
                                    SetStatus(isMuted
                                        ? GameLocalization.TF("Unmuted peer #{0}.", "Đã bỏ cấm chat người chơi #{0}.", peer.PlayerId)
                                        : GameLocalization.TF("Muted peer #{0}.", "Đã cấm chat người chơi #{0}.", peer.PlayerId),
                                        MessageType.Info);
                                }
                                if (GUILayout.Button(GameLocalization.T("Kick", "Đuổi"), GUILayout.Width(68f)))
                                {
                                    DispatchEditorWorldCommand(runner, AdminWorldCommandKind.KickPlayer, peer.PlayerId, pName);
                                    adminService.RecordAudit(EditorActor, EditorSurface, "KickPlayer", peer.PlayerId.ToString(), pName);
                                    SetStatus(GameLocalization.TF("Kicked peer #{0} ({1}).", "Đã đuổi người chơi #{0} ({1}).", peer.PlayerId, pName), MessageType.Warning);
                                }
                            }
                        }
                    }
                }
            }

            EditorGUILayout.EndScrollView();
        }

        void DrawLiveDayNightSection(CoastalWorldRecord record)
        {
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField(GameLocalization.T("Day / Night Cycle", "Chu Kỳ Ngày / Đêm"), EditorStyles.boldLabel);

                DayNightCycleController cycle = DayNightCycleController.Instance;
                if (cycle == null)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(
                            GameLocalization.T("No DayNightCycleController active in current scene.", "Chưa có DayNightCycleController trong cảnh hiện tại."),
                            EditorStyles.miniLabel);
                        if (GUILayout.Button(GameLocalization.T("Initialize Cycle", "Khởi Tạo Chu Kỳ"), GUILayout.Width(136f)))
                        {
                            cycle = DayNightCycleController.EnsureInstance();
                            SetStatus(GameLocalization.T("Initialized DayNightCycleController.", "Đã khởi tạo DayNightCycleController."), MessageType.Info);
                        }
                    }
                    return;
                }

                string clock = DayNightCycleController.FormatClock(cycle.TimeOfDayHours);
                string phaseLabel = GetLocalizedDayPhase(cycle.CurrentPhase);
                string stateBadge = cycle.pauseCycle
                    ? GameLocalization.T("PAUSED", "TẠM DỪNG")
                    : (cycle.externalTimeDriven
                        ? GameLocalization.T("SYNCED FROM MASTER", "ĐỒNG BỘ TỪ CHỦ PHÒNG")
                        : GameLocalization.T("RUNNING", "ĐANG CHẠY"));

                EditorGUILayout.LabelField(
                    GameLocalization.TF(
                        "Clock: {0}  |  Phase: {1}  |  Status: {2}",
                        "Đồng hồ: {0}  |  Giai đoạn: {1}  |  Trạng thái: {2}",
                        clock, phaseLabel, stateBadge),
                    EditorStyles.boldLabel);

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    float newHours = EditorGUILayout.Slider(
                        GameLocalization.T("Time (0..24h)", "Giờ (0..24h)"),
                        cycle.TimeOfDayHours,
                        0f,
                        24f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        ApplyEditorTimeOfDay(cycle, record, newHours, logAudit: false);
                    }

                    string pauseBtnLabel = cycle.pauseCycle
                        ? GameLocalization.T("Resume Cycle", "Tiếp Tục")
                        : GameLocalization.T("Pause Cycle", "Tạm Dừng");
                    if (GUILayout.Button(pauseBtnLabel, GUILayout.Width(116f)))
                    {
                        cycle.pauseCycle = !cycle.pauseCycle;
                        adminService.RecordAudit(EditorActor, EditorSurface, "ToggleDayNightPause", "world", cycle.pauseCycle ? "paused" : "resumed");
                        SetStatus(cycle.pauseCycle
                            ? GameLocalization.T("Paused Day/Night cycle.", "Đã tạm dừng chu kỳ Ngày/Đêm.")
                            : GameLocalization.T("Resumed Day/Night cycle.", "Đã tiếp tục chu kỳ Ngày/Đêm."),
                            MessageType.Info);
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(GameLocalization.T("Dawn 06:00", "Bình Minh 06:00"), GUILayout.Height(24f)))
                    {
                        ApplyEditorTimeOfDay(cycle, record, 6f, logAudit: true);
                    }
                    if (GUILayout.Button(GameLocalization.T("Noon 12:00", "Trưa 12:00"), GUILayout.Height(24f)))
                    {
                        ApplyEditorTimeOfDay(cycle, record, 12f, logAudit: true);
                    }
                    if (GUILayout.Button(GameLocalization.T("Sunset 18:00", "Hoàng Hôn 18:00"), GUILayout.Height(24f)))
                    {
                        ApplyEditorTimeOfDay(cycle, record, 18f, logAudit: true);
                    }
                    if (GUILayout.Button(GameLocalization.T("Night 22:30", "Đêm 22:30"), GUILayout.Height(24f)))
                    {
                        ApplyEditorTimeOfDay(cycle, record, 22.5f, logAudit: true);
                    }
                }
            }
        }

        void ApplyEditorTimeOfDay(DayNightCycleController cycle, CoastalWorldRecord record, float hours, bool logAudit)
        {
            if (cycle == null) return;
            cycle.SetTimeOfDay(hours);
            if (record != null && record.Object != null && record.Object.IsValid && record.Object.HasStateAuthority)
            {
                record.SetAuthoritativeTimeOfDay(cycle.TimeOfDayHours);
            }

            if (logAudit)
            {
                string clock = DayNightCycleController.FormatClock(cycle.TimeOfDayHours);
                string phaseLabel = GetLocalizedDayPhase(cycle.CurrentPhase);
                adminService.RecordAudit(EditorActor, EditorSurface, "SetTimeOfDay", "world", $"hours={cycle.TimeOfDayHours:0.##} ({clock})");
                SetStatus(GameLocalization.TF(
                    "World time set to {0} ({1}).",
                    "Đã đặt thời gian thế giới thành {0} ({1}).",
                    clock, phaseLabel), MessageType.Info);
            }
        }

        static string GetLocalizedDayPhase(DayPhase phase)
        {
            switch (phase)
            {
                case DayPhase.Dawn: return GameLocalization.T("Dawn", "Bình Minh");
                case DayPhase.Sunset: return GameLocalization.T("Sunset", "Hoàng Hôn");
                case DayPhase.Night: return GameLocalization.T("Night", "Đêm");
                default: return GameLocalization.T("Day", "Ban Ngày");
            }
        }

        void DrawLiveWeatherSection(CoastalSessionRunner runner, CoastalWorldRecord record)
        {
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField(GameLocalization.T("Dynamic Weather & Aether Storm", "Thời Tiết Động & Bão Aether"), EditorStyles.boldLabel);

                WeatherController weather = WeatherController.Instance;
                if (weather == null)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(
                            GameLocalization.T("No WeatherController active in current scene.", "Chưa có WeatherController trong cảnh hiện tại."),
                            EditorStyles.miniLabel);
                        if (GUILayout.Button(GameLocalization.T("Initialize Weather", "Khởi Tạo Thời Tiết"), GUILayout.Width(136f)))
                        {
                            weather = WeatherController.EnsureInstance();
                            SetStatus(GameLocalization.T("Initialized WeatherController.", "Đã khởi tạo WeatherController."), MessageType.Info);
                        }
                    }
                    return;
                }

                string weatherLabel = GetLocalizedWeatherKind(weather.CurrentWeather);
                string stateBadge = weather.pauseWeatherCycle
                    ? GameLocalization.T("PAUSED", "TẠM DỪNG")
                    : (weather.externalWeatherDriven
                        ? GameLocalization.T("SYNCED FROM MASTER", "ĐỒNG BỘ TỪ CHỦ PHÒNG")
                        : GameLocalization.T("RUNNING", "ĐANG CHẠY"));

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(
                        GameLocalization.TF(
                            "Weather: {0}  |  Rain: {1:0}%  |  Status: {2}",
                            "Thời tiết: {0}  |  Mưa: {1:0}%  |  Trạng thái: {2}",
                            weatherLabel, weather.RainIntensity * 100f, stateBadge),
                        EditorStyles.boldLabel);

                    string pauseBtnLabel = weather.pauseWeatherCycle
                        ? GameLocalization.T("Resume Cycle", "Tiếp Tục")
                        : GameLocalization.T("Pause Cycle", "Tạm Dừng");
                    if (GUILayout.Button(pauseBtnLabel, GUILayout.Width(116f)))
                    {
                        weather.pauseWeatherCycle = !weather.pauseWeatherCycle;
                        adminService.RecordAudit(EditorActor, EditorSurface, "ToggleWeatherPause", "world", weather.pauseWeatherCycle ? "paused" : "resumed");
                        SetStatus(weather.pauseWeatherCycle
                            ? GameLocalization.T("Paused weather cycle.", "Đã tạm dừng chu kỳ thời tiết.")
                            : GameLocalization.T("Resumed weather cycle.", "Đã tiếp tục chu kỳ thời tiết."),
                            MessageType.Info);
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(GameLocalization.T("Clear", "Quang Đãng"), GUILayout.Height(24f)))
                    {
                        ApplyEditorWeather(runner, weather, record, WeatherKind.Clear);
                    }
                    if (GUILayout.Button(GameLocalization.T("Rain", "Mưa"), GUILayout.Height(24f)))
                    {
                        ApplyEditorWeather(runner, weather, record, WeatherKind.Rain);
                    }
                    if (GUILayout.Button(GameLocalization.T("Fog", "Sương Mù"), GUILayout.Height(24f)))
                    {
                        ApplyEditorWeather(runner, weather, record, WeatherKind.CoastalFog);
                    }
                    if (GUILayout.Button(GameLocalization.T("Storm", "Bão Aether"), GUILayout.Height(24f)))
                    {
                        ApplyEditorWeather(runner, weather, record, WeatherKind.AetherStorm);
                    }
                }
            }
        }

        void ApplyEditorWeather(CoastalSessionRunner runner, WeatherController weather, CoastalWorldRecord record, WeatherKind kind)
        {
            if (weather == null) return;
            weather.SetWeather(kind);

            if (runner != null && runner.IsInSharedRoom)
            {
                DispatchEditorWorldCommand(runner, AdminWorldCommandKind.SetWeather, (int)kind, kind.ToString().ToLowerInvariant());
            }
            else if (record != null && record.Object != null && record.Object.IsValid && record.Object.HasStateAuthority)
            {
                record.SetAuthoritativeWeather((byte)kind);
            }

            string weatherLabel = GetLocalizedWeatherKind(kind);
            adminService.RecordAudit(EditorActor, EditorSurface, "SetWeather", "world", kind.ToString());
            SetStatus(GameLocalization.TF(
                "World weather set to {0}.",
                "Đã đặt thời tiết thế giới thành {0}.",
                weatherLabel), MessageType.Info);
        }

        static string GetLocalizedWeatherKind(WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Rain: return GameLocalization.T("Rain", "Mưa");
                case WeatherKind.CoastalFog: return GameLocalization.T("Coastal Fog", "Sương Mù Biển");
                case WeatherKind.AetherStorm: return GameLocalization.T("Aether Storm", "Bão Aether");
                default: return GameLocalization.T("Clear", "Quang Đãng");
            }
        }

        static void DispatchEditorWorldCommand(CoastalSessionRunner runner, AdminWorldCommandKind kind, int targetPlayerId, string argText)
        {
            if (runner != null && runner.IsInSharedRoom)
            {
                CoastalWorldRecord record = CoastalWorldRecord.Active;
                if (record != null && record.HasStateAuthority)
                {
                    record.ExecuteAdminCommand(kind, targetPlayerId, argText);
                    return;
                }
                if (runner.LocalTraveler != null)
                {
                    runner.LocalTraveler.SubmitAdminCommand(kind, targetPlayerId, argText);
                    return;
                }
            }

            if (kind == AdminWorldCommandKind.ResetForestNodes)
            {
                WorldNodeStateRegistry.ResetAll();
            }
            else if (kind == AdminWorldCommandKind.RespawnEnemies)
            {
                for (int i = 0; i < CombatEnemyController.ActiveEnemies.Count; i++)
                {
                    if (CombatEnemyController.ActiveEnemies[i] != null)
                    {
                        CombatEnemyController.ActiveEnemies[i].ForceRespawnNow();
                    }
                }
            }
        }

        // =====================================================================
        // TAB 3: AUDIT LOG & BACKUPS
        // =====================================================================
        void DrawAuditAndBackupsTab()
        {
            // Backups section
            using (new EditorGUILayout.VerticalScope("box"))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(GameLocalization.T("Backup Snapshots", "Các Bản Sao Lưu Dữ Liệu"), EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button(GameLocalization.T("Create Backup Snapshot", "Tạo Bản Sao Lưu Mới"), GUILayout.Width(186f), GUILayout.Height(24f)))
                    {
                        bool ok = adminService.CreateBackupSnapshot(EditorActor, EditorSurface, out AdminBackupInfo info, out string msg);
                        if (ok && info != null) selectedBackupId = info.BackupId;
                        SetStatus(ok && info != null
                            ? GameLocalization.TF("Created backup snapshot '{0}'.", "Đã tạo bản sao lưu '{0}'.", info.BackupId)
                            : msg,
                            ok ? MessageType.Info : MessageType.Error);
                    }
                }

                var backups = adminService.ListBackups();
                if (backups == null || backups.Count == 0)
                {
                    EditorGUILayout.LabelField(GameLocalization.T("No backup snapshots created yet.", "Chưa có bản sao lưu nào được tạo."), EditorStyles.miniLabel);
                }
                else
                {
                    backupsScroll = EditorGUILayout.BeginScrollView(backupsScroll, GUILayout.Height(110f));
                    for (int i = backups.Count - 1; i >= 0; i--)
                    {
                        AdminBackupInfo b = backups[i];
                        bool isSel = string.Equals(b.BackupId, selectedBackupId, StringComparison.Ordinal);
                        Color prev = GUI.backgroundColor;
                        if (isSel) GUI.backgroundColor = new Color(0.55f, 0.85f, 0.95f);
                        string backupRowLabel = GameLocalization.TF(
                            "{0}  |  {1}  |  {2} file(s)",
                            "{0}  |  {1}  |  {2} tệp",
                            b.BackupId, b.CreatedUtc, b.FileCount);
                        if (GUILayout.Button(backupRowLabel, EditorStyles.miniButton))
                        {
                            selectedBackupId = b.BackupId;
                        }
                        GUI.backgroundColor = prev;
                    }
                    EditorGUILayout.EndScrollView();

                    using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(selectedBackupId)))
                    {
                        string restoreBtnLabel = GameLocalization.TF(
                            "Restore Selected Backup ({0})",
                            "Khôi Phục Bản Sao Lưu Đã Chọn ({0})",
                            selectedBackupId);
                        if (GUILayout.Button(restoreBtnLabel, GUILayout.Height(24f)))
                        {
                            if (EditorUtility.DisplayDialog(
                                GameLocalization.T("Restore Backup", "Khôi Phục Bản Sao Lưu"),
                                GameLocalization.TF(
                                    "Restore profile '{0}' from backup '{1}'? Current JSON files will be overwritten.",
                                    "Khôi phục hồ sơ '{0}' từ bản sao lưu '{1}'? Các tệp JSON hiện tại sẽ bị ghi đè.",
                                    profileNames[selectedProfileIndex], selectedBackupId),
                                GameLocalization.T("Restore", "Khôi Phục"),
                                GameLocalization.T("Cancel", "Hủy")))
                            {
                                bool ok = adminService.RestoreBackupSnapshot(EditorActor, EditorSurface, selectedBackupId, out string msg);
                                SetStatus(ok
                                    ? GameLocalization.TF("Restored backup '{0}'.", "Đã khôi phục bản sao lưu '{0}'.", selectedBackupId)
                                    : msg,
                                    ok ? MessageType.Warning : MessageType.Error);
                            }
                        }
                    }
                }
            }

            EditorGUILayout.Space(4f);

            // Audit Log section
            using (new EditorGUILayout.VerticalScope("box", GUILayout.ExpandHeight(true)))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(GameLocalization.T("Admin Audit Log (admin_audit.json)", "Nhật Ký Quản Trị (admin_audit.json)"), EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(GameLocalization.T("Filter:", "Lọc:"), GUILayout.Width(38f));
                    auditSearch = EditorGUILayout.TextField(auditSearch, GUILayout.Width(190f));
                    if (GUILayout.Button(GameLocalization.T("Refresh", "Làm Mới"), GUILayout.Width(72f)))
                    {
                        SetStatus(GameLocalization.T("Audit log refreshed.", "Đã làm mới nhật ký quản trị."), MessageType.Info);
                        Repaint();
                    }
                }

                var entries = adminService.GetAuditLog(200);
                auditScroll = EditorGUILayout.BeginScrollView(auditScroll);
                if (entries == null || entries.Count == 0)
                {
                    EditorGUILayout.LabelField(GameLocalization.T("No audit entries recorded yet.", "Chưa có bản ghi nhật ký nào."), EditorStyles.miniLabel);
                }
                else
                {
                    string filter = string.IsNullOrWhiteSpace(auditSearch) ? null : auditSearch.Trim();
                    for (int i = entries.Count - 1; i >= 0; i--)
                    {
                        AdminAuditEntry e = entries[i];
                        string line = $"[{e.TimestampUtc}] {e.ActorUsername} ({e.Surface})  {e.Action}  ->  {e.TargetId}  |  {e.Details}";
                        if (filter != null && line.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            continue;
                        }
                        EditorGUILayout.LabelField(line, EditorStyles.miniLabel);
                    }
                }
                EditorGUILayout.EndScrollView();
            }
        }

        void SetStatus(string msg, MessageType type)
        {
            statusMessage = msg ?? string.Empty;
            statusType = type;
            Repaint();
        }
    }
}
