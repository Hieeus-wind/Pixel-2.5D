using System;
using Aetherlands.AppFlow;
using Aetherlands.Coast;
using Aetherlands.Persistence;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Aetherlands.UI
{
    public enum AuthMode
    {
        Login = 0,
        Register = 1,
        Recover = 2
    }

    /// <summary>
    /// Controller for 01_Auth: Silver-Steel & Slate-Navy Login / Register / Guest / Password Recovery UI
    /// matching the exact CoastalUiPixelArt aesthetic.
    /// </summary>
    public sealed class AuthSceneController : MonoBehaviour
    {
        CoastalUiSpriteBank sprites;
        AppSessionRoot session;
        Font font;

        AuthMode currentMode = AuthMode.Login;
        bool rememberMe = true;
        bool showPassword;
        int selectedSecurityQuestionId;

        bool isRecoverCodeTab;
        bool showRecoverPassword;

        Image loginTabImg;
        Image registerTabImg;
        Text loginTabLabel;
        Text registerTabLabel;
        Text langToggleLabel;

        // Standard Login / Register container
        GameObject authFieldsContainer;
        Text subtitleText;
        Text usernameFieldLabel;
        Text passwordFieldLabel;
        Text confirmFieldLabel;
        Text securityQuestionFieldLabel;
        Text securityAnswerFieldLabel;
        InputField usernameInput;
        InputField passwordInput;
        Text passwordToggleLabel;
        GameObject confirmRow;
        InputField confirmPasswordInput;
        GameObject securityRow;
        Text securityQuestionLabel;
        InputField securityAnswerInput;
        GameObject rememberRow;
        Image rememberCheckMark;
        Text rememberLabel;
        Text forgotPasswordLabel;
        Text feedbackText;
        GameObject primaryBtnObj;
        Text primaryBtnLabel;
        GameObject guestBtnObj;
        Text guestBtnLabel;

        // Recover Mode container
        GameObject recoverContainer;
        Text recoverTitleText;
        Image recQuestionTabImg;
        Image recCodeTabImg;
        Text recQuestionTabLabel;
        Text recCodeTabLabel;
        Text recUsernameFieldLabel;
        Text recLookupBtnLabel;
        InputField recUsernameInput;
        GameObject recQuestionSection;
        Text recQuestionFieldLabel;
        Text recLoadedQuestionText;
        Text recAnswerFieldLabel;
        InputField recAnswerInput;
        GameObject recCodeSection;
        Text recCodeFieldLabel;
        InputField recCodeInput;
        Text recCodeHintText;
        Text recNewPassFieldLabel;
        InputField recNewPasswordInput;
        Text recPassToggleLabel;
        Text recFeedbackText;
        Text recSubmitBtnLabel;
        Text recBackBtnLabel;
        int loadedRecoveryQuestionId = -1;

        // Recovery Code Display Modal
        GameObject recoveryModalRoot;
        Text recoveryModalTitle;
        Text recoveryModalSubtitle;
        Text recoveryModalCodeText;
        Text recoveryModalCopyStatus;
        Text recoveryModalCopyBtnLabel;
        Text recoveryModalContinueBtnLabel;
        string activeRecoveryCode = string.Empty;
        Action pendingRecoveryContinueAction;

        void Start()
        {
            session = AppSessionRoot.EnsureInitialized();
            LoadingScreenOverlay.EnsureCreated(session);
            CoastalUiFactory.EnsureEventSystem();

            sprites = new CoastalUiSpriteBank();
            font = CoastalUiFactory.ResolveFont();
            BuildUi();
            GameLocalization.OnLanguageChanged += HandleLanguageChanged;
            ApplyMode(AuthMode.Login);
            RefreshLocalizedTexts();
        }

        void OnDestroy()
        {
            GameLocalization.OnLanguageChanged -= HandleLanguageChanged;
            sprites?.Dispose();
        }

        void HandleLanguageChanged(GameLanguage _)
        {
            RefreshLocalizedTexts();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (recoveryModalRoot != null && recoveryModalRoot.activeSelf)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)
                {
                    HandleRecoveryModalContinue();
                }
                return;
            }

            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                if (currentMode == AuthMode.Recover)
                {
                    HandleRecoverSubmit();
                }
                else
                {
                    HandlePrimaryAction();
                }
            }
        }

        void BuildUi()
        {
            var canvasGo = new GameObject("AuthCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Subtle dim backdrop over 2.5D coastal background
            var dim = CoastalUiFactory.CreatePanel("Backdrop", canvasGo.transform, sprites.SolidWhite, Image.Type.Simple, true, out var dimRect);
            dim.GetComponent<Image>().color = new Color32(12, 16, 26, 130);
            CoastalUiFactory.Stretch(dimRect, 0f, 0f, 0f, 0f);

            // Game Logo Banner above the Auth Window (visible across Login, Register & Recover)
            Sprite logoSprite = GameLogoLoader.LoadLogoSprite();
            if (logoSprite != null)
            {
                var logoObj = new GameObject("AuthGameLogo");
                logoObj.transform.SetParent(canvasGo.transform, false);
                var logoImg = logoObj.AddComponent<Image>();
                logoImg.sprite = logoSprite;
                logoImg.preserveAspect = true;
                logoImg.raycastTarget = false;
                var logoRect = logoImg.rectTransform;
                CoastalUiFactory.SetCenter(logoRect, 300f, 150f);
                logoRect.anchoredPosition = new Vector2(0f, 282f);
            }

            // Centered Silver-Steel Window (shifted cleanly below the logo)
            var window = CoastalUiFactory.CreatePanel("AuthWindow", canvasGo.transform, sprites.SilverPanel, Image.Type.Sliced, true, out var winRect);
            CoastalUiFactory.SetCenter(winRect, 540f, logoSprite != null ? 552f : 568f);
            if (logoSprite != null)
            {
                winRect.anchoredPosition = new Vector2(0f, -68f);
            }

            var clasp = CoastalUiFactory.CreatePanel("TopDiamondClasp", window.transform, sprites.DiamondClasp, Image.Type.Simple, false, out var claspRect);
            clasp.GetComponent<Image>().preserveAspect = true;
            claspRect.anchorMin = new Vector2(0.5f, 1f);
            claspRect.anchorMax = new Vector2(0.5f, 1f);
            claspRect.pivot = new Vector2(0.5f, 0.5f);
            claspRect.anchoredPosition = new Vector2(0f, 6f);
            claspRect.sizeDelta = new Vector2(26f, 26f);

            // Header
            var header = CoastalUiFactory.CreatePanel("Header", window.transform, sprites.SilverHeader, Image.Type.Sliced, false, out var hdrRect);
            hdrRect.anchorMin = new Vector2(0f, 1f);
            hdrRect.anchorMax = new Vector2(1f, 1f);
            hdrRect.pivot = new Vector2(0.5f, 1f);
            hdrRect.anchoredPosition = new Vector2(0f, -12f);
            hdrRect.sizeDelta = new Vector2(-24f, 44f);

            var title = CoastalUiFactory.CreateText("Title", header.transform, font, "AETHERLANDS COAST", 20, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(title.rectTransform, 16f, 2f, 96f, 2f);

            CoastalUiFactory.CreateButton("LanguageToggleBtn", header.transform, sprites.SilverButton, font, GameLocalization.T("EN / VI", "VI / EN"), 11, CoastalUiPixelArt.InkOutline, GameLocalization.ToggleLanguage, out var langRect, out langToggleLabel);
            langRect.anchorMin = new Vector2(1f, 0.5f);
            langRect.anchorMax = new Vector2(1f, 0.5f);
            langRect.pivot = new Vector2(1f, 0.5f);
            langRect.anchoredPosition = new Vector2(-10f, 0f);
            langRect.sizeDelta = new Vector2(74f, 28f);

            // Tabs: LOGIN | REGISTER
            var loginTabBtn = CoastalUiFactory.CreateButton("LoginTab", window.transform, sprites.TabActiveButton, font, "LOGIN", 13, CoastalUiPixelArt.SelectIceWhite, () => ApplyMode(AuthMode.Login), out var ltRect, out loginTabLabel);
            loginTabImg = loginTabBtn.GetComponent<Image>();
            ltRect.anchorMin = new Vector2(0f, 1f);
            ltRect.anchorMax = new Vector2(0.5f, 1f);
            ltRect.pivot = new Vector2(0.5f, 1f);
            ltRect.anchoredPosition = new Vector2(10f, -64f);
            ltRect.sizeDelta = new Vector2(-28f, 36f);

            var regTabBtn = CoastalUiFactory.CreateButton("RegisterTab", window.transform, sprites.TabInactiveButton, font, "REGISTER", 13, CoastalUiPixelArt.MutedText, () => ApplyMode(AuthMode.Register), out var rtRect, out registerTabLabel);
            registerTabImg = regTabBtn.GetComponent<Image>();
            rtRect.anchorMin = new Vector2(0.5f, 1f);
            rtRect.anchorMax = new Vector2(1f, 1f);
            rtRect.pivot = new Vector2(0.5f, 1f);
            rtRect.anchoredPosition = new Vector2(-10f, -64f);
            rtRect.sizeDelta = new Vector2(-28f, 36f);

            // Inner Slate-Navy Card
            var card = CoastalUiFactory.CreatePanel("AuthCard", window.transform, sprites.SlateInnerBox, Image.Type.Sliced, false, out var cardRect);
            cardRect.anchorMin = new Vector2(0f, 0f);
            cardRect.anchorMax = new Vector2(1f, 1f);
            cardRect.offsetMin = new Vector2(18f, 18f);
            cardRect.offsetMax = new Vector2(-18f, -104f);

            BuildLoginRegisterCard(card.transform);
            BuildRecoverCard(card.transform);
            BuildRecoveryCodeModal(canvasGo.transform);
        }

        void BuildLoginRegisterCard(Transform card)
        {
            authFieldsContainer = new GameObject("AuthFieldsContainer");
            authFieldsContainer.transform.SetParent(card, false);
            var containerRect = authFieldsContainer.AddComponent<RectTransform>();
            CoastalUiFactory.Stretch(containerRect, 0f, 0f, 0f, 0f);

            subtitleText = CoastalUiFactory.CreateText(
                "Subtitle", authFieldsContainer.transform, font,
                "Sign in to load your saved travelers and join shared coastal zones.",
                12, CoastalUiPixelArt.MutedText, TextAnchor.MiddleLeft, FontStyle.Normal, false, false);
            subtitleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            subtitleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            subtitleText.rectTransform.pivot = new Vector2(0.5f, 1f);
            subtitleText.rectTransform.anchoredPosition = new Vector2(0f, -10f);
            subtitleText.rectTransform.sizeDelta = new Vector2(-32f, 20f);

            // Username
            string prefUser = session.SaveService != null ? session.SaveService.LoadSessionPreference().RememberedUsername : string.Empty;
            usernameFieldLabel = CreateFieldLabel(authFieldsContainer.transform, font, "USERNAME", -34f);
            usernameInput = CoastalUiFactory.CreateInputField("UsernameInput", authFieldsContainer.transform, sprites.InputFieldBg, font, "Enter username (3-16 chars)...", prefUser ?? string.Empty, 13, 16, out var userRect);
            userRect.anchorMin = new Vector2(0f, 1f);
            userRect.anchorMax = new Vector2(1f, 1f);
            userRect.pivot = new Vector2(0.5f, 1f);
            userRect.anchoredPosition = new Vector2(0f, -52f);
            userRect.sizeDelta = new Vector2(-32f, 34f);

            // Password + Show/Hide toggle
            passwordFieldLabel = CreateFieldLabel(authFieldsContainer.transform, font, "PASSWORD", -92f);
            passwordInput = CoastalUiFactory.CreateInputField("PasswordInput", authFieldsContainer.transform, sprites.InputFieldBg, font, "Enter password (min 4 chars)...", string.Empty, 13, 64, out var passRect);
            passwordInput.contentType = InputField.ContentType.Password;
            passRect.anchorMin = new Vector2(0f, 1f);
            passRect.anchorMax = new Vector2(1f, 1f);
            passRect.pivot = new Vector2(0f, 1f);
            passRect.anchoredPosition = new Vector2(16f, -110f);
            passRect.sizeDelta = new Vector2(-102f, 34f);

            CoastalUiFactory.CreateButton("PasswordToggleBtn", authFieldsContainer.transform, sprites.SlateButton, font, "Show", 11, CoastalUiPixelArt.SelectIceWhite, ToggleShowPassword, out var toggleRect, out passwordToggleLabel);
            toggleRect.anchorMin = new Vector2(1f, 1f);
            toggleRect.anchorMax = new Vector2(1f, 1f);
            toggleRect.pivot = new Vector2(1f, 1f);
            toggleRect.anchoredPosition = new Vector2(-16f, -110f);
            toggleRect.sizeDelta = new Vector2(64f, 34f);

            // Confirm Password row (Register only)
            confirmRow = new GameObject("ConfirmRow");
            confirmRow.transform.SetParent(authFieldsContainer.transform, false);
            var cRowRect = confirmRow.AddComponent<RectTransform>();
            cRowRect.anchorMin = new Vector2(0f, 1f);
            cRowRect.anchorMax = new Vector2(1f, 1f);
            cRowRect.pivot = new Vector2(0.5f, 1f);
            cRowRect.anchoredPosition = new Vector2(0f, -150f);
            cRowRect.sizeDelta = new Vector2(0f, 52f);

            confirmFieldLabel = CreateFieldLabel(confirmRow.transform, font, "CONFIRM PASSWORD", 0f);
            confirmPasswordInput = CoastalUiFactory.CreateInputField("ConfirmInput", confirmRow.transform, sprites.InputFieldBg, font, "Re-enter password...", string.Empty, 13, 64, out var cpRect);
            confirmPasswordInput.contentType = InputField.ContentType.Password;
            cpRect.anchorMin = new Vector2(0f, 1f);
            cpRect.anchorMax = new Vector2(1f, 1f);
            cpRect.pivot = new Vector2(0.5f, 1f);
            cpRect.anchoredPosition = new Vector2(0f, -18f);
            cpRect.sizeDelta = new Vector2(-32f, 34f);

            // Security Question + Answer row (Register only)
            securityRow = new GameObject("SecurityRow");
            securityRow.transform.SetParent(authFieldsContainer.transform, false);
            var sRowRect = securityRow.AddComponent<RectTransform>();
            sRowRect.anchorMin = new Vector2(0f, 1f);
            sRowRect.anchorMax = new Vector2(1f, 1f);
            sRowRect.pivot = new Vector2(0.5f, 1f);
            sRowRect.anchoredPosition = new Vector2(0f, -208f);
            sRowRect.sizeDelta = new Vector2(0f, 98f);

            securityQuestionFieldLabel = CreateFieldLabel(securityRow.transform, font, "SECURITY QUESTION (RECOVERY)", 0f);

            CoastalUiFactory.CreateButton("PrevQuestionBtn", securityRow.transform, sprites.SlateButton, font, "<", 12, CoastalUiPixelArt.SelectIceWhite, () => CycleSecurityQuestion(-1), out var pqRect, out _);
            pqRect.anchorMin = new Vector2(0f, 1f);
            pqRect.anchorMax = new Vector2(0f, 1f);
            pqRect.pivot = new Vector2(0f, 1f);
            pqRect.anchoredPosition = new Vector2(16f, -18f);
            pqRect.sizeDelta = new Vector2(30f, 28f);

            var qBox = CoastalUiFactory.CreatePanel("QuestionBox", securityRow.transform, sprites.RecessedSlot, Image.Type.Sliced, false, out var qbRect);
            qbRect.anchorMin = new Vector2(0f, 1f);
            qbRect.anchorMax = new Vector2(1f, 1f);
            qbRect.pivot = new Vector2(0.5f, 1f);
            qbRect.anchoredPosition = new Vector2(0f, -18f);
            qbRect.sizeDelta = new Vector2(-100f, 28f);

            securityQuestionLabel = CoastalUiFactory.CreateText("QuestionLabel", qBox.transform, font, GameLocalization.GetSecurityQuestion(0), 11, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(securityQuestionLabel.rectTransform, 6f, 2f, 6f, 2f);

            CoastalUiFactory.CreateButton("NextQuestionBtn", securityRow.transform, sprites.SlateButton, font, ">", 12, CoastalUiPixelArt.SelectIceWhite, () => CycleSecurityQuestion(1), out var nqRect, out _);
            nqRect.anchorMin = new Vector2(1f, 1f);
            nqRect.anchorMax = new Vector2(1f, 1f);
            nqRect.pivot = new Vector2(1f, 1f);
            nqRect.anchoredPosition = new Vector2(-16f, -18f);
            nqRect.sizeDelta = new Vector2(30f, 28f);

            securityAnswerFieldLabel = CreateFieldLabel(securityRow.transform, font, "SECURITY ANSWER (OPTIONAL)", -50f);
            securityAnswerInput = CoastalUiFactory.CreateInputField("SecurityAnswerInput", securityRow.transform, sprites.InputFieldBg, font, "Enter memorable answer for recovery...", string.Empty, 12, 64, out var saRect);
            saRect.anchorMin = new Vector2(0f, 1f);
            saRect.anchorMax = new Vector2(1f, 1f);
            saRect.pivot = new Vector2(0.5f, 1f);
            saRect.anchoredPosition = new Vector2(0f, -66f);
            saRect.sizeDelta = new Vector2(-32f, 32f);

            // Remember Me + Forgot Password row (Login only)
            rememberRow = new GameObject("RememberRow");
            rememberRow.transform.SetParent(authFieldsContainer.transform, false);
            var rRowRect = rememberRow.AddComponent<RectTransform>();
            rRowRect.anchorMin = new Vector2(0f, 1f);
            rRowRect.anchorMax = new Vector2(1f, 1f);
            rRowRect.pivot = new Vector2(0.5f, 1f);
            rRowRect.anchoredPosition = new Vector2(0f, -154f);
            rRowRect.sizeDelta = new Vector2(-32f, 28f);

            var checkBtn = CoastalUiFactory.CreateButton("RememberCheck", rememberRow.transform, sprites.RecessedSlot, font, string.Empty, 12, Color.white, ToggleRememberMe, out var chkRect, out _);
            chkRect.anchorMin = new Vector2(0f, 0.5f);
            chkRect.anchorMax = new Vector2(0f, 0.5f);
            chkRect.pivot = new Vector2(0f, 0.5f);
            chkRect.anchoredPosition = Vector2.zero;
            chkRect.sizeDelta = new Vector2(22f, 22f);

            var markObj = CoastalUiFactory.CreatePanel("CheckMark", checkBtn.transform, sprites.SolidWhite, Image.Type.Simple, false, out var markRect);
            rememberCheckMark = markObj.GetComponent<Image>();
            rememberCheckMark.color = CoastalUiPixelArt.MintFoam;
            CoastalUiFactory.Stretch(markRect, 5f, 5f, 5f, 5f);

            rememberLabel = CoastalUiFactory.CreateText("RememberLabel", rememberRow.transform, font, "Remember account", 12, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleLeft, FontStyle.Normal, false, true);
            rememberLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            rememberLabel.rectTransform.anchorMax = new Vector2(0.58f, 1f);
            rememberLabel.rectTransform.offsetMin = new Vector2(28f, 0f);
            rememberLabel.rectTransform.offsetMax = Vector2.zero;

            CoastalUiFactory.CreateButton("ForgotPasswordBtn", rememberRow.transform, sprites.SlateButton, font, "Forgot Password?", 11, CoastalUiPixelArt.MintFoam, OpenRecoverMode, out var fpRect, out forgotPasswordLabel);
            fpRect.anchorMin = new Vector2(1f, 0.5f);
            fpRect.anchorMax = new Vector2(1f, 0.5f);
            fpRect.pivot = new Vector2(1f, 0.5f);
            fpRect.anchoredPosition = Vector2.zero;
            fpRect.sizeDelta = new Vector2(150f, 26f);

            // Feedback text
            feedbackText = CoastalUiFactory.CreateText("Feedback", authFieldsContainer.transform, font, string.Empty, 12, CoastalUiPixelArt.CoralLight, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            feedbackText.rectTransform.anchorMin = new Vector2(0f, 0f);
            feedbackText.rectTransform.anchorMax = new Vector2(1f, 0f);
            feedbackText.rectTransform.pivot = new Vector2(0.5f, 0f);
            feedbackText.rectTransform.anchoredPosition = new Vector2(0f, 98f);
            feedbackText.rectTransform.sizeDelta = new Vector2(-32f, 24f);

            // Primary Action Button
            var primaryBtn = CoastalUiFactory.CreateButton("PrimaryActionBtn", authFieldsContainer.transform, sprites.TealButton, font, "SIGN IN", 14, CoastalUiPixelArt.SelectIceWhite, HandlePrimaryAction, out var pBtnRect, out primaryBtnLabel);
            primaryBtnObj = primaryBtn.gameObject;
            pBtnRect.anchorMin = new Vector2(0f, 0f);
            pBtnRect.anchorMax = new Vector2(1f, 0f);
            pBtnRect.pivot = new Vector2(0.5f, 0f);
            pBtnRect.anchoredPosition = new Vector2(0f, 54f);
            pBtnRect.sizeDelta = new Vector2(-32f, 40f);

            // Play as Guest Button
            var guestBtn = CoastalUiFactory.CreateButton("GuestBtn", authFieldsContainer.transform, sprites.SlateButton, font, "PLAY AS GUEST (LOCAL PROFILE)", 13, CoastalUiPixelArt.SelectIceWhite, HandleGuestLogin, out var gBtnRect, out guestBtnLabel);
            guestBtnObj = guestBtn.gameObject;
            gBtnRect.anchorMin = new Vector2(0f, 0f);
            gBtnRect.anchorMax = new Vector2(1f, 0f);
            gBtnRect.pivot = new Vector2(0.5f, 0f);
            gBtnRect.anchoredPosition = new Vector2(0f, 12f);
            gBtnRect.sizeDelta = new Vector2(-32f, 36f);
        }

        void BuildRecoverCard(Transform card)
        {
            recoverContainer = new GameObject("RecoverContainer");
            recoverContainer.transform.SetParent(card, false);
            var recRect = recoverContainer.AddComponent<RectTransform>();
            CoastalUiFactory.Stretch(recRect, 0f, 0f, 0f, 0f);

            recoverTitleText = CoastalUiFactory.CreateText("RecoverTitle", recoverContainer.transform, font, "ACCOUNT PASSWORD RECOVERY", 13, CoastalUiPixelArt.Gold, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            recoverTitleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            recoverTitleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            recoverTitleText.rectTransform.pivot = new Vector2(0.5f, 1f);
            recoverTitleText.rectTransform.anchoredPosition = new Vector2(0f, -10f);
            recoverTitleText.rectTransform.sizeDelta = new Vector2(-32f, 20f);

            // Sub-tabs: Security Question | Recovery / Admin Code
            var qTab = CoastalUiFactory.CreateButton("RecoverQuestionTab", recoverContainer.transform, sprites.TabActiveButton, font, "SECURITY QUESTION", 11, CoastalUiPixelArt.SelectIceWhite, () => SetRecoverSubTab(false), out var qtRect, out recQuestionTabLabel);
            recQuestionTabImg = qTab.GetComponent<Image>();
            qtRect.anchorMin = new Vector2(0f, 1f);
            qtRect.anchorMax = new Vector2(0.5f, 1f);
            qtRect.pivot = new Vector2(0f, 1f);
            qtRect.anchoredPosition = new Vector2(16f, -34f);
            qtRect.sizeDelta = new Vector2(-20f, 30f);

            var cTab = CoastalUiFactory.CreateButton("RecoverCodeTab", recoverContainer.transform, sprites.TabInactiveButton, font, "RECOVERY / ADMIN CODE", 11, CoastalUiPixelArt.MutedText, () => SetRecoverSubTab(true), out var ctRect, out recCodeTabLabel);
            recCodeTabImg = cTab.GetComponent<Image>();
            ctRect.anchorMin = new Vector2(0.5f, 1f);
            ctRect.anchorMax = new Vector2(1f, 1f);
            ctRect.pivot = new Vector2(1f, 1f);
            ctRect.anchoredPosition = new Vector2(-16f, -34f);
            ctRect.sizeDelta = new Vector2(-20f, 30f);

            // Username + Lookup button
            recUsernameFieldLabel = CreateFieldLabel(recoverContainer.transform, font, "USERNAME", -72f);
            recUsernameInput = CoastalUiFactory.CreateInputField("RecoverUsernameInput", recoverContainer.transform, sprites.InputFieldBg, font, "Enter account username...", string.Empty, 13, 16, out var ruRect);
            ruRect.anchorMin = new Vector2(0f, 1f);
            ruRect.anchorMax = new Vector2(1f, 1f);
            ruRect.pivot = new Vector2(0f, 1f);
            ruRect.anchoredPosition = new Vector2(16f, -90f);
            ruRect.sizeDelta = new Vector2(-120f, 34f);

            CoastalUiFactory.CreateButton("LookupAccountBtn", recoverContainer.transform, sprites.SilverButton, font, "LOOKUP", 11, CoastalUiPixelArt.InkOutline, HandleLookupAccount, out var luRect, out recLookupBtnLabel);
            luRect.anchorMin = new Vector2(1f, 1f);
            luRect.anchorMax = new Vector2(1f, 1f);
            luRect.pivot = new Vector2(1f, 1f);
            luRect.anchoredPosition = new Vector2(-16f, -90f);
            luRect.sizeDelta = new Vector2(82f, 34f);

            // Security Question section
            recQuestionSection = new GameObject("RecoverQuestionSection");
            recQuestionSection.transform.SetParent(recoverContainer.transform, false);
            var rqSecRect = recQuestionSection.AddComponent<RectTransform>();
            rqSecRect.anchorMin = new Vector2(0f, 1f);
            rqSecRect.anchorMax = new Vector2(1f, 1f);
            rqSecRect.pivot = new Vector2(0.5f, 1f);
            rqSecRect.anchoredPosition = new Vector2(0f, -132f);
            rqSecRect.sizeDelta = new Vector2(0f, 108f);

            recQuestionFieldLabel = CreateFieldLabel(recQuestionSection.transform, font, "SECURITY QUESTION", 0f);
            var qDisplay = CoastalUiFactory.CreatePanel("LoadedQuestionBox", recQuestionSection.transform, sprites.RecessedSlot, Image.Type.Sliced, false, out var qdRect);
            qdRect.anchorMin = new Vector2(0f, 1f);
            qdRect.anchorMax = new Vector2(1f, 1f);
            qdRect.pivot = new Vector2(0.5f, 1f);
            qdRect.anchoredPosition = new Vector2(0f, -18f);
            qdRect.sizeDelta = new Vector2(-32f, 30f);

            recLoadedQuestionText = CoastalUiFactory.CreateText("LoadedQuestionText", qDisplay.transform, font, "Enter username and press [LOOKUP].", 11, CoastalUiPixelArt.MintFoam, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(recLoadedQuestionText.rectTransform, 10f, 2f, 10f, 2f);

            recAnswerFieldLabel = CreateFieldLabel(recQuestionSection.transform, font, "SECURITY ANSWER", -54f);
            recAnswerInput = CoastalUiFactory.CreateInputField("RecoverAnswerInput", recQuestionSection.transform, sprites.InputFieldBg, font, "Enter your security answer...", string.Empty, 13, 64, out var raRect);
            raRect.anchorMin = new Vector2(0f, 1f);
            raRect.anchorMax = new Vector2(1f, 1f);
            raRect.pivot = new Vector2(0.5f, 1f);
            raRect.anchoredPosition = new Vector2(0f, -72f);
            raRect.sizeDelta = new Vector2(-32f, 34f);

            // Recovery / Admin Code section
            recCodeSection = new GameObject("RecoverCodeSection");
            recCodeSection.transform.SetParent(recoverContainer.transform, false);
            var rcSecRect = recCodeSection.AddComponent<RectTransform>();
            rcSecRect.anchorMin = new Vector2(0f, 1f);
            rcSecRect.anchorMax = new Vector2(1f, 1f);
            rcSecRect.pivot = new Vector2(0.5f, 1f);
            rcSecRect.anchoredPosition = new Vector2(0f, -132f);
            rcSecRect.sizeDelta = new Vector2(0f, 108f);

            recCodeFieldLabel = CreateFieldLabel(recCodeSection.transform, font, "RECOVERY OR ADMIN RESET CODE (XXXX-XXXX)", 0f);
            recCodeInput = CoastalUiFactory.CreateInputField("RecoverCodeInput", recCodeSection.transform, sprites.InputFieldBg, font, "e.g. ABCD-1234", string.Empty, 14, 16, out var rcRect);
            rcRect.anchorMin = new Vector2(0f, 1f);
            rcRect.anchorMax = new Vector2(1f, 1f);
            rcRect.pivot = new Vector2(0.5f, 1f);
            rcRect.anchoredPosition = new Vector2(0f, -20f);
            rcRect.sizeDelta = new Vector2(-32f, 36f);

            recCodeHintText = CoastalUiFactory.CreateText("CodeHint", recCodeSection.transform, font, "Accepts your one-time recovery code (auto-rotates) or a temporary Admin reset token.", 11, CoastalUiPixelArt.MutedText, TextAnchor.UpperLeft, FontStyle.Normal, false, false);
            recCodeHintText.rectTransform.anchorMin = new Vector2(0f, 1f);
            recCodeHintText.rectTransform.anchorMax = new Vector2(1f, 1f);
            recCodeHintText.rectTransform.pivot = new Vector2(0.5f, 1f);
            recCodeHintText.rectTransform.anchoredPosition = new Vector2(0f, -62f);
            recCodeHintText.rectTransform.sizeDelta = new Vector2(-32f, 36f);

            // New Password + Show toggle
            recNewPassFieldLabel = CreateFieldLabel(recoverContainer.transform, font, "NEW PASSWORD", -246f);
            recNewPasswordInput = CoastalUiFactory.CreateInputField("RecoverNewPasswordInput", recoverContainer.transform, sprites.InputFieldBg, font, "Enter new password (min 4 chars)...", string.Empty, 13, 64, out var rnpRect);
            recNewPasswordInput.contentType = InputField.ContentType.Password;
            rnpRect.anchorMin = new Vector2(0f, 1f);
            rnpRect.anchorMax = new Vector2(1f, 1f);
            rnpRect.pivot = new Vector2(0f, 1f);
            rnpRect.anchoredPosition = new Vector2(16f, -264f);
            rnpRect.sizeDelta = new Vector2(-102f, 34f);

            CoastalUiFactory.CreateButton("RecoverPassToggleBtn", recoverContainer.transform, sprites.SlateButton, font, "Show", 11, CoastalUiPixelArt.SelectIceWhite, ToggleShowRecoverPassword, out var rptRect, out recPassToggleLabel);
            rptRect.anchorMin = new Vector2(1f, 1f);
            rptRect.anchorMax = new Vector2(1f, 1f);
            rptRect.pivot = new Vector2(1f, 1f);
            rptRect.anchoredPosition = new Vector2(-16f, -264f);
            rptRect.sizeDelta = new Vector2(64f, 34f);

            // Recover Feedback
            recFeedbackText = CoastalUiFactory.CreateText("RecoverFeedback", recoverContainer.transform, font, string.Empty, 12, CoastalUiPixelArt.CoralLight, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            recFeedbackText.rectTransform.anchorMin = new Vector2(0f, 0f);
            recFeedbackText.rectTransform.anchorMax = new Vector2(1f, 0f);
            recFeedbackText.rectTransform.pivot = new Vector2(0.5f, 0f);
            recFeedbackText.rectTransform.anchoredPosition = new Vector2(0f, 96f);
            recFeedbackText.rectTransform.sizeDelta = new Vector2(-32f, 24f);

            // Reset Password button
            CoastalUiFactory.CreateButton("ResetPasswordSubmitBtn", recoverContainer.transform, sprites.TealButton, font, "RESET PASSWORD", 14, CoastalUiPixelArt.SelectIceWhite, HandleRecoverSubmit, out var rsRect, out recSubmitBtnLabel);
            rsRect.anchorMin = new Vector2(0f, 0f);
            rsRect.anchorMax = new Vector2(1f, 0f);
            rsRect.pivot = new Vector2(0.5f, 0f);
            rsRect.anchoredPosition = new Vector2(0f, 52f);
            rsRect.sizeDelta = new Vector2(-32f, 40f);

            // Back to Login button
            CoastalUiFactory.CreateButton("BackToLoginBtn", recoverContainer.transform, sprites.SlateButton, font, "< BACK TO LOGIN", 12, CoastalUiPixelArt.SelectIceWhite, () => ApplyMode(AuthMode.Login), out var blRect, out recBackBtnLabel);
            blRect.anchorMin = new Vector2(0f, 0f);
            blRect.anchorMax = new Vector2(1f, 0f);
            blRect.pivot = new Vector2(0.5f, 0f);
            blRect.anchoredPosition = new Vector2(0f, 12f);
            blRect.sizeDelta = new Vector2(-32f, 34f);

            recoverContainer.SetActive(false);
        }

        void BuildRecoveryCodeModal(Transform canvasTransform)
        {
            recoveryModalRoot = CoastalUiFactory.CreatePanel("RecoveryCodeModalBackdrop", canvasTransform, sprites.SolidWhite, Image.Type.Simple, true, out var bgRect);
            recoveryModalRoot.GetComponent<Image>().color = CoastalUiPixelArt.DimBackdrop;
            CoastalUiFactory.Stretch(bgRect, 0f, 0f, 0f, 0f);

            var modal = CoastalUiFactory.CreatePanel("RecoveryCodeModal", recoveryModalRoot.transform, sprites.SilverPanel, Image.Type.Sliced, true, out var mRect);
            CoastalUiFactory.SetCenter(mRect, 480f, 270f);

            var hdr = CoastalUiFactory.CreatePanel("ModalHeader", modal.transform, sprites.SilverHeader, Image.Type.Sliced, false, out var hRect);
            hRect.anchorMin = new Vector2(0f, 1f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.pivot = new Vector2(0.5f, 1f);
            hRect.anchoredPosition = new Vector2(0f, -10f);
            hRect.sizeDelta = new Vector2(-20f, 38f);

            recoveryModalTitle = CoastalUiFactory.CreateText("ModalTitle", hdr.transform, font, "SAVE YOUR RECOVERY CODE", 16, CoastalUiPixelArt.Gold, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(recoveryModalTitle.rectTransform, 10f, 2f, 10f, 2f);

            var inner = CoastalUiFactory.CreatePanel("ModalInner", modal.transform, sprites.SlateInnerBox, Image.Type.Sliced, false, out var iRect);
            iRect.anchorMin = new Vector2(0f, 0f);
            iRect.anchorMax = new Vector2(1f, 1f);
            iRect.offsetMin = new Vector2(16f, 16f);
            iRect.offsetMax = new Vector2(-16f, -54f);

            recoveryModalSubtitle = CoastalUiFactory.CreateText("ModalSubtitle", inner.transform, font, "Store this one-time code safely. You can use it to recover your password if forgotten.", 12, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleCenter, FontStyle.Normal, false, false);
            recoveryModalSubtitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            recoveryModalSubtitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            recoveryModalSubtitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            recoveryModalSubtitle.rectTransform.anchoredPosition = new Vector2(0f, -12f);
            recoveryModalSubtitle.rectTransform.sizeDelta = new Vector2(-24f, 36f);

            var codeBox = CoastalUiFactory.CreatePanel("CodeBox", inner.transform, sprites.RecessedSlot, Image.Type.Sliced, false, out var cbRect);
            cbRect.anchorMin = new Vector2(0.12f, 1f);
            cbRect.anchorMax = new Vector2(0.88f, 1f);
            cbRect.pivot = new Vector2(0.5f, 1f);
            cbRect.anchoredPosition = new Vector2(0f, -58f);
            cbRect.sizeDelta = new Vector2(0f, 48f);

            recoveryModalCodeText = CoastalUiFactory.CreateText("CodeText", codeBox.transform, font, "XXXX-XXXX", 24, CoastalUiPixelArt.Gold, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(recoveryModalCodeText.rectTransform, 8f, 4f, 8f, 4f);

            recoveryModalCopyStatus = CoastalUiFactory.CreateText("CopyStatus", inner.transform, font, string.Empty, 11, CoastalUiPixelArt.MintFoam, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            recoveryModalCopyStatus.rectTransform.anchorMin = new Vector2(0f, 0f);
            recoveryModalCopyStatus.rectTransform.anchorMax = new Vector2(1f, 0f);
            recoveryModalCopyStatus.rectTransform.pivot = new Vector2(0.5f, 0f);
            recoveryModalCopyStatus.rectTransform.anchoredPosition = new Vector2(0f, 58f);
            recoveryModalCopyStatus.rectTransform.sizeDelta = new Vector2(-24f, 20f);

            CoastalUiFactory.CreateButton("CopyRecoveryCodeBtn", inner.transform, sprites.SilverButton, font, "COPY CODE", 12, CoastalUiPixelArt.InkOutline, HandleCopyRecoveryCode, out var cpRect, out recoveryModalCopyBtnLabel);
            cpRect.anchorMin = new Vector2(0f, 0f);
            cpRect.anchorMax = new Vector2(0.48f, 0f);
            cpRect.pivot = new Vector2(0f, 0f);
            cpRect.anchoredPosition = new Vector2(14f, 14f);
            cpRect.sizeDelta = new Vector2(-20f, 38f);

            CoastalUiFactory.CreateButton("ContinueRecoveryBtn", inner.transform, sprites.TealButton, font, "CONTINUE >", 13, CoastalUiPixelArt.SelectIceWhite, HandleRecoveryModalContinue, out var ctRect, out recoveryModalContinueBtnLabel);
            ctRect.anchorMin = new Vector2(0.52f, 0f);
            ctRect.anchorMax = new Vector2(1f, 0f);
            ctRect.pivot = new Vector2(1f, 0f);
            ctRect.anchoredPosition = new Vector2(-14f, 14f);
            ctRect.sizeDelta = new Vector2(-20f, 38f);

            recoveryModalRoot.SetActive(false);
        }

        static Text CreateFieldLabel(Transform parent, Font font, string text, float yOffset)
        {
            var lbl = CoastalUiFactory.CreateText(text + "Label", parent, font, text, 11, CoastalUiPixelArt.SilverHighlight, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            lbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            lbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            lbl.rectTransform.pivot = new Vector2(0.5f, 1f);
            lbl.rectTransform.anchoredPosition = new Vector2(0f, yOffset);
            lbl.rectTransform.sizeDelta = new Vector2(-32f, 16f);
            return lbl;
        }

        static void SetPlaceholder(InputField field, string text)
        {
            if (field != null && field.placeholder is Text ph)
            {
                ph.text = text;
            }
        }

        void RefreshLocalizedTexts()
        {
            if (langToggleLabel != null) langToggleLabel.text = GameLocalization.T("EN / VI", "VI / EN");
            if (loginTabLabel != null) loginTabLabel.text = GameLocalization.T("LOGIN", "ĐĂNG NHẬP");
            if (registerTabLabel != null) registerTabLabel.text = GameLocalization.T("REGISTER", "ĐĂNG KÝ");

            if (usernameFieldLabel != null) usernameFieldLabel.text = GameLocalization.T("USERNAME", "TÊN ĐĂNG NHẬP");
            if (passwordFieldLabel != null) passwordFieldLabel.text = GameLocalization.T("PASSWORD", "MẬT KHẨU");
            if (confirmFieldLabel != null) confirmFieldLabel.text = GameLocalization.T("CONFIRM PASSWORD", "XÁC NHẬN MẬT KHẨU");
            if (securityQuestionFieldLabel != null) securityQuestionFieldLabel.text = GameLocalization.T("SECURITY QUESTION (RECOVERY)", "CÂU HỎI BẢO MẬT (KHÔI PHỤC)");
            if (securityAnswerFieldLabel != null) securityAnswerFieldLabel.text = GameLocalization.T("SECURITY ANSWER (OPTIONAL)", "CÂU TRẢ LỜI BẢO MẬT (TÙY CHỌN)");

            SetPlaceholder(usernameInput, GameLocalization.T("Enter username (3-16 chars)...", "Nhập tên đăng nhập (3-16 ký tự)..."));
            SetPlaceholder(passwordInput, GameLocalization.T("Enter password (min 4 chars)...", "Nhập mật khẩu (tối thiểu 4 ký tự)..."));
            SetPlaceholder(confirmPasswordInput, GameLocalization.T("Re-enter password...", "Nhập lại mật khẩu..."));
            SetPlaceholder(securityAnswerInput, GameLocalization.T("Enter memorable answer for recovery...", "Nhập câu trả lời dễ nhớ để khôi phục..."));

            if (passwordToggleLabel != null) passwordToggleLabel.text = showPassword ? GameLocalization.T("Hide", "Ẩn") : GameLocalization.T("Show", "Hiện");
            if (securityQuestionLabel != null) securityQuestionLabel.text = GameLocalization.GetSecurityQuestion(selectedSecurityQuestionId);
            if (rememberLabel != null) rememberLabel.text = GameLocalization.T("Remember account", "Ghi nhớ tài khoản");
            if (forgotPasswordLabel != null) forgotPasswordLabel.text = GameLocalization.T("Forgot Password?", "Quên mật khẩu?");
            if (guestBtnLabel != null) guestBtnLabel.text = GameLocalization.T("PLAY AS GUEST (LOCAL PROFILE)", "CHƠI KHÁCH (HỒ SƠ CỤC BỘ)");

            bool isRegister = currentMode == AuthMode.Register;
            if (primaryBtnLabel != null)
            {
                primaryBtnLabel.text = isRegister
                    ? GameLocalization.T("CREATE ACCOUNT", "TẠO TÀI KHOẢN")
                    : GameLocalization.T("SIGN IN", "ĐĂNG NHẬP");
            }
            if (subtitleText != null)
            {
                subtitleText.text = isRegister
                    ? GameLocalization.T(
                        "Create a local account. First account automatically receives Admin privileges.",
                        "Tạo tài khoản cục bộ. Tài khoản đầu tiên tự động có quyền Quản trị viên (Admin).")
                    : GameLocalization.T(
                        "Sign in to load your saved travelers and join shared coastal zones.",
                        "Đăng nhập để tải nhân vật đã lưu và tham gia vùng biển chung.");
            }

            // Recover view
            if (recoverTitleText != null) recoverTitleText.text = GameLocalization.T("ACCOUNT PASSWORD RECOVERY", "KHÔI PHỤC MẬT KHẨU TÀI KHOẢN");
            if (recQuestionTabLabel != null) recQuestionTabLabel.text = GameLocalization.T("SECURITY QUESTION", "CÂU HỎI BẢO MẬT");
            if (recCodeTabLabel != null) recCodeTabLabel.text = GameLocalization.T("RECOVERY / ADMIN CODE", "MÃ KHÔI PHỤC / ADMIN");
            if (recUsernameFieldLabel != null) recUsernameFieldLabel.text = GameLocalization.T("USERNAME", "TÊN ĐĂNG NHẬP");
            if (recLookupBtnLabel != null) recLookupBtnLabel.text = GameLocalization.T("LOOKUP", "TRA CỨU");
            if (recQuestionFieldLabel != null) recQuestionFieldLabel.text = GameLocalization.T("SECURITY QUESTION", "CÂU HỎI BẢO MẬT");
            if (recAnswerFieldLabel != null) recAnswerFieldLabel.text = GameLocalization.T("SECURITY ANSWER", "CÂU TRẢ LỜI BẢO MẬT");
            if (recCodeFieldLabel != null) recCodeFieldLabel.text = GameLocalization.T("RECOVERY OR ADMIN RESET CODE (XXXX-XXXX)", "MÃ KHÔI PHỤC HOẶC MÃ ADMIN (XXXX-XXXX)");
            if (recCodeHintText != null)
            {
                recCodeHintText.text = GameLocalization.T(
                    "Accepts your one-time recovery code (auto-rotates) or a temporary Admin reset token.",
                    "Chấp nhận mã khôi phục dùng một lần (tự đổi mới) hoặc mã đặt lại tạm thời từ Admin.");
            }
            if (recNewPassFieldLabel != null) recNewPassFieldLabel.text = GameLocalization.T("NEW PASSWORD", "MẬT KHẨU MỚI");
            if (recPassToggleLabel != null) recPassToggleLabel.text = showRecoverPassword ? GameLocalization.T("Hide", "Ẩn") : GameLocalization.T("Show", "Hiện");
            if (recSubmitBtnLabel != null) recSubmitBtnLabel.text = GameLocalization.T("RESET PASSWORD", "ĐẶT LẠI MẬT KHẨU");
            if (recBackBtnLabel != null) recBackBtnLabel.text = GameLocalization.T("< BACK TO LOGIN", "< QUAY LẠI ĐĂNG NHẬP");

            SetPlaceholder(recUsernameInput, GameLocalization.T("Enter account username...", "Nhập tên tài khoản..."));
            SetPlaceholder(recAnswerInput, GameLocalization.T("Enter your security answer...", "Nhập câu trả lời bảo mật..."));
            SetPlaceholder(recCodeInput, GameLocalization.T("e.g. ABCD-1234", "VD: ABCD-1234"));
            SetPlaceholder(recNewPasswordInput, GameLocalization.T("Enter new password (min 4 chars)...", "Nhập mật khẩu mới (tối thiểu 4 ký tự)..."));

            if (recLoadedQuestionText != null)
            {
                recLoadedQuestionText.text = loadedRecoveryQuestionId >= 0
                    ? GameLocalization.GetSecurityQuestion(loadedRecoveryQuestionId)
                    : GameLocalization.T("Enter username and press [LOOKUP].", "Nhập tên tài khoản và nhấn [TRA CỨU].");
            }

            if (recoveryModalCopyBtnLabel != null) recoveryModalCopyBtnLabel.text = GameLocalization.T("COPY CODE", "SAO CHÉP MÃ");
            if (recoveryModalContinueBtnLabel != null) recoveryModalContinueBtnLabel.text = GameLocalization.T("CONTINUE >", "TIẾP TỤC >");
        }

        void ApplyMode(AuthMode mode)
        {
            currentMode = mode;
            bool isLogin = mode == AuthMode.Login;
            bool isRegister = mode == AuthMode.Register;
            bool isRecover = mode == AuthMode.Recover;

            if (loginTabImg != null) loginTabImg.sprite = isLogin ? sprites.TabActiveButton : sprites.TabInactiveButton;
            if (registerTabImg != null) registerTabImg.sprite = isRegister ? sprites.TabActiveButton : sprites.TabInactiveButton;
            if (loginTabLabel != null) loginTabLabel.color = isLogin ? CoastalUiPixelArt.SelectIceWhite : CoastalUiPixelArt.MutedText;
            if (registerTabLabel != null) registerTabLabel.color = isRegister ? CoastalUiPixelArt.SelectIceWhite : CoastalUiPixelArt.MutedText;

            if (authFieldsContainer != null) authFieldsContainer.SetActive(!isRecover);
            if (recoverContainer != null) recoverContainer.SetActive(isRecover);

            if (confirmRow != null) confirmRow.SetActive(isRegister);
            if (securityRow != null) securityRow.SetActive(isRegister);
            if (rememberRow != null) rememberRow.SetActive(isLogin);
            if (primaryBtnObj != null) primaryBtnObj.SetActive(!isRecover);
            if (guestBtnObj != null) guestBtnObj.SetActive(!isRecover);
            if (primaryBtnLabel != null)
            {
                primaryBtnLabel.text = isRegister
                    ? GameLocalization.T("CREATE ACCOUNT", "TẠO TÀI KHOẢN")
                    : GameLocalization.T("SIGN IN", "ĐĂNG NHẬP");
            }
            if (subtitleText != null)
            {
                subtitleText.text = isRegister
                    ? GameLocalization.T(
                        "Create a local account. First account automatically receives Admin privileges.",
                        "Tạo tài khoản cục bộ. Tài khoản đầu tiên tự động có quyền Quản trị viên (Admin).")
                    : GameLocalization.T(
                        "Sign in to load your saved travelers and join shared coastal zones.",
                        "Đăng nhập để tải nhân vật đã lưu và tham gia vùng biển chung.");
            }

            SetFeedback(string.Empty, false);
            SetRecoverFeedback(string.Empty, false);
        }

        void OpenRecoverMode()
        {
            if (recUsernameInput != null && usernameInput != null && !string.IsNullOrWhiteSpace(usernameInput.text))
            {
                recUsernameInput.text = usernameInput.text.Trim();
            }

            if (recAnswerInput != null) recAnswerInput.text = string.Empty;
            if (recCodeInput != null) recCodeInput.text = string.Empty;
            if (recNewPasswordInput != null) recNewPasswordInput.text = string.Empty;
            loadedRecoveryQuestionId = -1;
            if (recLoadedQuestionText != null)
            {
                recLoadedQuestionText.text = GameLocalization.T("Enter username and press [LOOKUP].", "Nhập tên tài khoản và nhấn [TRA CỨU].");
            }

            ApplyMode(AuthMode.Recover);
            SetRecoverSubTab(false);

            if (recUsernameInput != null && !string.IsNullOrWhiteSpace(recUsernameInput.text))
            {
                HandleLookupAccount();
            }
        }

        void SetRecoverSubTab(bool useCodeTab)
        {
            isRecoverCodeTab = useCodeTab;
            if (recQuestionTabImg != null) recQuestionTabImg.sprite = useCodeTab ? sprites.TabInactiveButton : sprites.TabActiveButton;
            if (recCodeTabImg != null) recCodeTabImg.sprite = useCodeTab ? sprites.TabActiveButton : sprites.TabInactiveButton;
            if (recQuestionTabLabel != null) recQuestionTabLabel.color = useCodeTab ? CoastalUiPixelArt.MutedText : CoastalUiPixelArt.SelectIceWhite;
            if (recCodeTabLabel != null) recCodeTabLabel.color = useCodeTab ? CoastalUiPixelArt.SelectIceWhite : CoastalUiPixelArt.MutedText;
            if (recQuestionSection != null) recQuestionSection.SetActive(!useCodeTab);
            if (recCodeSection != null) recCodeSection.SetActive(useCodeTab);
            SetRecoverFeedback(string.Empty, false);
        }

        void CycleSecurityQuestion(int delta)
        {
            int count = SecurityQuestions.Presets != null ? SecurityQuestions.Presets.Length : 1;
            selectedSecurityQuestionId = (selectedSecurityQuestionId + delta + count) % count;
            if (securityQuestionLabel != null)
            {
                securityQuestionLabel.text = GameLocalization.GetSecurityQuestion(selectedSecurityQuestionId);
            }
        }

        void ToggleShowPassword()
        {
            showPassword = !showPassword;
            if (passwordInput != null)
            {
                passwordInput.contentType = showPassword ? InputField.ContentType.Standard : InputField.ContentType.Password;
                passwordInput.ForceLabelUpdate();
            }
            if (confirmPasswordInput != null)
            {
                confirmPasswordInput.contentType = showPassword ? InputField.ContentType.Standard : InputField.ContentType.Password;
                confirmPasswordInput.ForceLabelUpdate();
            }
            if (passwordToggleLabel != null)
            {
                passwordToggleLabel.text = showPassword ? GameLocalization.T("Hide", "Ẩn") : GameLocalization.T("Show", "Hiện");
            }
        }

        void ToggleShowRecoverPassword()
        {
            showRecoverPassword = !showRecoverPassword;
            if (recNewPasswordInput != null)
            {
                recNewPasswordInput.contentType = showRecoverPassword ? InputField.ContentType.Standard : InputField.ContentType.Password;
                recNewPasswordInput.ForceLabelUpdate();
            }
            if (recPassToggleLabel != null)
            {
                recPassToggleLabel.text = showRecoverPassword ? GameLocalization.T("Hide", "Ẩn") : GameLocalization.T("Show", "Hiện");
            }
        }

        void ToggleRememberMe()
        {
            rememberMe = !rememberMe;
            if (rememberCheckMark != null)
            {
                rememberCheckMark.enabled = rememberMe;
            }
        }

        void HandlePrimaryAction()
        {
            if (session == null || session.AuthService == null) return;
            string user = usernameInput != null ? usernameInput.text : string.Empty;
            string pass = passwordInput != null ? passwordInput.text : string.Empty;

            if (currentMode == AuthMode.Register)
            {
                string confirm = confirmPasswordInput != null ? confirmPasswordInput.text : string.Empty;
                if (!string.Equals(pass, confirm, StringComparison.Ordinal))
                {
                    SetFeedback(GameLocalization.T("Passwords do not match.", "Mật khẩu xác nhận không khớp."), true);
                    return;
                }

                string secAnswer = securityAnswerInput != null ? securityAnswerInput.text : string.Empty;
                var reg = session.AuthService.Register(user, pass, selectedSecurityQuestionId, secAnswer, out string recoveryCode);
                if (!reg.Success)
                {
                    SetFeedback(reg.Message, true);
                    return;
                }

                SetFeedback(reg.Message, false);
                if (!string.IsNullOrWhiteSpace(recoveryCode))
                {
                    ShowRecoveryCodeModal(
                        GameLocalization.T("ACCOUNT CREATED - SAVE RECOVERY CODE", "TẠO TÀI KHOẢN THÀNH CÔNG - LƯU MÃ KHÔI PHỤC"),
                        GameLocalization.T(
                            "Write down or copy this one-time recovery code. It lets you reset your password anytime.",
                            "Ghi lại hoặc sao chép mã khôi phục dùng một lần này để đặt lại mật khẩu bất cứ lúc nào."),
                        recoveryCode,
                        () => session.Transitions.LoadSceneSimple(AppSceneNames.Character, GameLocalization.T("Account created! Opening Character Select...", "Tạo tài khoản thành công! Đang mở Chọn Nhân Vật...")));
                }
                else
                {
                    session.Transitions.LoadSceneSimple(AppSceneNames.Character, GameLocalization.T("Account created! Opening Character Select...", "Tạo tài khoản thành công! Đang mở Chọn Nhân Vật..."));
                }
            }
            else
            {
                var login = session.AuthService.Login(user, pass, rememberMe);
                if (!login.Success)
                {
                    SetFeedback(login.Message, true);
                    return;
                }

                SetFeedback(login.Message, false);
                session.Transitions.LoadSceneSimple(AppSceneNames.Character, GameLocalization.T("Loading your travelers...", "Đang tải danh sách nhân vật..."));
            }
        }

        void HandleLookupAccount()
        {
            if (session == null || session.AuthService == null) return;
            string user = recUsernameInput != null ? recUsernameInput.text : string.Empty;
            if (string.IsNullOrWhiteSpace(user))
            {
                loadedRecoveryQuestionId = -1;
                SetRecoverFeedback(GameLocalization.T("Enter a username to look up.", "Nhập tên tài khoản để tra cứu."), true);
                return;
            }

            if (!session.AuthService.TryGetRecoveryChallenge(user, out int qId, out bool hasQuestion, out bool hasCode))
            {
                loadedRecoveryQuestionId = -1;
                string notFound = GameLocalization.T("Account not found.", "Không tìm thấy tài khoản.");
                if (recLoadedQuestionText != null) recLoadedQuestionText.text = notFound;
                SetRecoverFeedback(notFound, true);
                return;
            }

            if (hasQuestion)
            {
                loadedRecoveryQuestionId = qId;
                if (recLoadedQuestionText != null) recLoadedQuestionText.text = GameLocalization.GetSecurityQuestion(qId);
                SetRecoverFeedback(GameLocalization.T("Security question loaded. Enter your answer and new password.", "Đã tải câu hỏi bảo mật. Nhập câu trả lời và mật khẩu mới."), false);
            }
            else
            {
                loadedRecoveryQuestionId = -1;
                if (recLoadedQuestionText != null) recLoadedQuestionText.text = GameLocalization.T("No security question configured on this account.", "Tài khoản này chưa thiết lập câu hỏi bảo mật.");
                SetRecoverFeedback(hasCode
                    ? GameLocalization.T("Use the Recovery / Admin Code tab instead.", "Hãy dùng thẻ Mã Khôi Phục / Admin.")
                    : GameLocalization.T("Ask an Admin for a reset token.", "Hãy liên hệ Admin để nhận mã đặt lại."), true);
            }
        }

        void HandleRecoverSubmit()
        {
            if (session == null || session.AuthService == null) return;
            string user = recUsernameInput != null ? recUsernameInput.text : string.Empty;
            string newPass = recNewPasswordInput != null ? recNewPasswordInput.text : string.Empty;

            if (string.IsNullOrWhiteSpace(user))
            {
                SetRecoverFeedback(GameLocalization.T("Enter your username.", "Vui lòng nhập tên tài khoản."), true);
                return;
            }

            if (string.IsNullOrEmpty(newPass) || newPass.Length < 4)
            {
                SetRecoverFeedback(GameLocalization.T("New password must be at least 4 characters.", "Mật khẩu mới phải có ít nhất 4 ký tự."), true);
                return;
            }

            if (!isRecoverCodeTab)
            {
                string answer = recAnswerInput != null ? recAnswerInput.text : string.Empty;
                var res = session.AuthService.ResetPasswordWithSecurityAnswer(user, answer, newPass);
                if (!res.Success)
                {
                    SetRecoverFeedback(res.Message, true);
                    return;
                }

                if (usernameInput != null) usernameInput.text = user.Trim();
                if (passwordInput != null) passwordInput.text = string.Empty;
                ApplyMode(AuthMode.Login);
                SetFeedback(GameLocalization.T("Password reset! Sign in with your new password.", "Đặt lại mật khẩu thành công! Hãy đăng nhập bằng mật khẩu mới."), false);
            }
            else
            {
                string code = recCodeInput != null ? recCodeInput.text : string.Empty;
                var res = session.AuthService.ResetPasswordWithRecoveryCode(user, code, newPass, out string rotatedCode);
                if (!res.Success)
                {
                    SetRecoverFeedback(res.Message, true);
                    return;
                }

                if (usernameInput != null) usernameInput.text = user.Trim();
                if (passwordInput != null) passwordInput.text = string.Empty;

                if (!string.IsNullOrWhiteSpace(rotatedCode))
                {
                    ShowRecoveryCodeModal(
                        GameLocalization.T("PASSWORD RESET - NEW RECOVERY CODE", "ĐẶT LẠI MẬT KHẨU - MÃ KHÔI PHỤC MỚI"),
                        GameLocalization.T(
                            "Your previous recovery code was consumed. Save your new rotated recovery code below:",
                            "Mã khôi phục cũ đã được sử dụng. Hãy lưu lại mã khôi phục mới bên dưới:"),
                        rotatedCode,
                        () =>
                        {
                            ApplyMode(AuthMode.Login);
                            SetFeedback(GameLocalization.T("Password reset! Sign in with your new password.", "Đặt lại mật khẩu thành công! Hãy đăng nhập bằng mật khẩu mới."), false);
                        });
                }
                else
                {
                    ApplyMode(AuthMode.Login);
                    SetFeedback(GameLocalization.T("Password reset! Sign in with your new password.", "Đặt lại mật khẩu thành công! Hãy đăng nhập bằng mật khẩu mới."), false);
                }
            }
        }

        void ShowRecoveryCodeModal(string title, string subtitle, string code, Action onContinue)
        {
            activeRecoveryCode = code ?? string.Empty;
            pendingRecoveryContinueAction = onContinue;
            if (recoveryModalTitle != null) recoveryModalTitle.text = title;
            if (recoveryModalSubtitle != null) recoveryModalSubtitle.text = subtitle;
            if (recoveryModalCodeText != null) recoveryModalCodeText.text = activeRecoveryCode;
            if (recoveryModalCopyStatus != null) recoveryModalCopyStatus.text = string.Empty;
            if (recoveryModalRoot != null) recoveryModalRoot.SetActive(true);
        }

        void HandleCopyRecoveryCode()
        {
            if (string.IsNullOrEmpty(activeRecoveryCode)) return;
            GUIUtility.systemCopyBuffer = activeRecoveryCode;
            if (recoveryModalCopyStatus != null)
            {
                recoveryModalCopyStatus.text = GameLocalization.T("Copied recovery code to clipboard!", "Đã sao chép mã khôi phục vào bộ nhớ tạm!");
            }
        }

        void HandleRecoveryModalContinue()
        {
            if (recoveryModalRoot != null) recoveryModalRoot.SetActive(false);
            var action = pendingRecoveryContinueAction;
            pendingRecoveryContinueAction = null;
            action?.Invoke();
        }

        void HandleGuestLogin()
        {
            if (session == null || session.AuthService == null) return;
            var res = session.AuthService.LoginAsGuest(null);
            if (res.Success)
            {
                session.Transitions.LoadSceneSimple(AppSceneNames.Character, GameLocalization.T("Loading guest profile...", "Đang tải hồ sơ khách..."));
            }
            else
            {
                SetFeedback(res.Message, true);
            }
        }

        void SetFeedback(string message, bool isError)
        {
            if (feedbackText == null) return;
            feedbackText.text = message ?? string.Empty;
            feedbackText.color = isError ? CoastalUiPixelArt.CoralLight : CoastalUiPixelArt.MintFoam;
        }

        void SetRecoverFeedback(string message, bool isError)
        {
            if (recFeedbackText == null) return;
            recFeedbackText.text = message ?? string.Empty;
            recFeedbackText.color = isError ? CoastalUiPixelArt.CoralLight : CoastalUiPixelArt.MintFoam;
        }
    }
}
