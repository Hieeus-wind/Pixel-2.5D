using Aetherlands.AppFlow;
using Aetherlands.Persistence;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Aetherlands.UI
{
    /// <summary>
    /// Controller for 01_Auth: Silver-Steel & Slate-Navy Login / Register / Guest UI
    /// matching the exact CoastalUiPixelArt aesthetic and mockup_01_auth_v2.
    /// </summary>
    public sealed class AuthSceneController : MonoBehaviour
    {
        CoastalUiSpriteBank sprites;
        AppSessionRoot session;

        bool isRegisterMode;
        bool rememberMe = true;

        Image loginTabImg;
        Image registerTabImg;
        Text loginTabLabel;
        Text registerTabLabel;

        InputField usernameInput;
        InputField passwordInput;
        GameObject confirmRow;
        InputField confirmPasswordInput;
        GameObject rememberRow;
        Image rememberCheckMark;
        Text primaryBtnLabel;
        Text feedbackText;

        void Start()
        {
            session = AppSessionRoot.EnsureInitialized();
            LoadingScreenOverlay.EnsureCreated(session);
            CoastalUiFactory.EnsureEventSystem();

            sprites = new CoastalUiSpriteBank();
            BuildUi();
            ApplyMode(false);
        }

        void OnDestroy()
        {
            sprites?.Dispose();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            {
                HandlePrimaryAction();
            }
        }

        void BuildUi()
        {
            Font font = CoastalUiFactory.ResolveFont();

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

            // Centered Silver-Steel Window
            var window = CoastalUiFactory.CreatePanel("AuthWindow", canvasGo.transform, sprites.SilverPanel, Image.Type.Sliced, true, out var winRect);
            CoastalUiFactory.SetCenter(winRect, 520f, 510f);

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
            CoastalUiFactory.Stretch(title.rectTransform, 16f, 2f, 16f, 2f);

            // Tabs: LOGIN | REGISTER
            var loginTabBtn = CoastalUiFactory.CreateButton("LoginTab", window.transform, sprites.TabActiveButton, font, "LOGIN", 13, CoastalUiPixelArt.SelectIceWhite, () => ApplyMode(false), out var ltRect, out loginTabLabel);
            loginTabImg = loginTabBtn.GetComponent<Image>();
            ltRect.anchorMin = new Vector2(0f, 1f);
            ltRect.anchorMax = new Vector2(0.5f, 1f);
            ltRect.pivot = new Vector2(0.5f, 1f);
            ltRect.anchoredPosition = new Vector2(10f, -64f);
            ltRect.sizeDelta = new Vector2(-28f, 36f);

            var regTabBtn = CoastalUiFactory.CreateButton("RegisterTab", window.transform, sprites.TabInactiveButton, font, "REGISTER", 13, CoastalUiPixelArt.MutedText, () => ApplyMode(true), out var rtRect, out registerTabLabel);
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

            var subtitle = CoastalUiFactory.CreateText(
                "Subtitle", card.transform, font,
                "Sign in to load your saved travelers and join shared coastal zones.",
                12, CoastalUiPixelArt.MutedText, TextAnchor.MiddleLeft, FontStyle.Normal, false, false);
            subtitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            subtitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            subtitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            subtitle.rectTransform.anchoredPosition = new Vector2(0f, -12f);
            subtitle.rectTransform.sizeDelta = new Vector2(-32f, 24f);

            // Username
            string prefUser = session.SaveService != null ? session.SaveService.LoadSessionPreference().RememberedUsername : string.Empty;
            CreateFieldLabel(card.transform, font, "USERNAME", -44f);
            usernameInput = CoastalUiFactory.CreateInputField("UsernameInput", card.transform, sprites.InputFieldBg, font, "Enter username (3-16 chars)...", prefUser ?? string.Empty, 13, 16, out var userRect);
            userRect.anchorMin = new Vector2(0f, 1f);
            userRect.anchorMax = new Vector2(1f, 1f);
            userRect.pivot = new Vector2(0.5f, 1f);
            userRect.anchoredPosition = new Vector2(0f, -64f);
            userRect.sizeDelta = new Vector2(-32f, 36f);

            // Password
            CreateFieldLabel(card.transform, font, "PASSWORD", -108f);
            passwordInput = CoastalUiFactory.CreateInputField("PasswordInput", card.transform, sprites.InputFieldBg, font, "Enter password (min 4 chars)...", string.Empty, 13, 64, out var passRect);
            passwordInput.contentType = InputField.ContentType.Password;
            passRect.anchorMin = new Vector2(0f, 1f);
            passRect.anchorMax = new Vector2(1f, 1f);
            passRect.pivot = new Vector2(0.5f, 1f);
            passRect.anchoredPosition = new Vector2(0f, -128f);
            passRect.sizeDelta = new Vector2(-32f, 36f);

            // Confirm Password row (Register only)
            confirmRow = new GameObject("ConfirmRow");
            confirmRow.transform.SetParent(card.transform, false);
            var cRowRect = confirmRow.AddComponent<RectTransform>();
            cRowRect.anchorMin = new Vector2(0f, 1f);
            cRowRect.anchorMax = new Vector2(1f, 1f);
            cRowRect.pivot = new Vector2(0.5f, 1f);
            cRowRect.anchoredPosition = new Vector2(0f, -172f);
            cRowRect.sizeDelta = new Vector2(0f, 58f);

            CreateFieldLabel(confirmRow.transform, font, "CONFIRM PASSWORD", 0f);
            confirmPasswordInput = CoastalUiFactory.CreateInputField("ConfirmInput", confirmRow.transform, sprites.InputFieldBg, font, "Re-enter password...", string.Empty, 13, 64, out var cpRect);
            confirmPasswordInput.contentType = InputField.ContentType.Password;
            cpRect.anchorMin = new Vector2(0f, 1f);
            cpRect.anchorMax = new Vector2(1f, 1f);
            cpRect.pivot = new Vector2(0.5f, 1f);
            cpRect.anchoredPosition = new Vector2(0f, -20f);
            cpRect.sizeDelta = new Vector2(-32f, 36f);

            // Remember Me row (Login only)
            rememberRow = new GameObject("RememberRow");
            rememberRow.transform.SetParent(card.transform, false);
            var rRowRect = rememberRow.AddComponent<RectTransform>();
            rRowRect.anchorMin = new Vector2(0f, 1f);
            rRowRect.anchorMax = new Vector2(1f, 1f);
            rRowRect.pivot = new Vector2(0.5f, 1f);
            rRowRect.anchoredPosition = new Vector2(0f, -176f);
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

            var remLbl = CoastalUiFactory.CreateText("RememberLabel", rememberRow.transform, font, "Remember account on this device", 12, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleLeft, FontStyle.Normal, false, true);
            remLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            remLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            remLbl.rectTransform.offsetMin = new Vector2(30f, 0f);
            remLbl.rectTransform.offsetMax = Vector2.zero;

            // Feedback text
            feedbackText = CoastalUiFactory.CreateText("Feedback", card.transform, font, string.Empty, 12, CoastalUiPixelArt.CoralLight, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            feedbackText.rectTransform.anchorMin = new Vector2(0f, 0f);
            feedbackText.rectTransform.anchorMax = new Vector2(1f, 0f);
            feedbackText.rectTransform.pivot = new Vector2(0.5f, 0f);
            feedbackText.rectTransform.anchoredPosition = new Vector2(0f, 108f);
            feedbackText.rectTransform.sizeDelta = new Vector2(-32f, 26f);

            // Primary Action Button
            CoastalUiFactory.CreateButton("PrimaryActionBtn", card.transform, sprites.TealButton, font, "SIGN IN", 14, CoastalUiPixelArt.SelectIceWhite, HandlePrimaryAction, out var pBtnRect, out primaryBtnLabel);
            pBtnRect.anchorMin = new Vector2(0f, 0f);
            pBtnRect.anchorMax = new Vector2(1f, 0f);
            pBtnRect.pivot = new Vector2(0.5f, 0f);
            pBtnRect.anchoredPosition = new Vector2(0f, 60f);
            pBtnRect.sizeDelta = new Vector2(-32f, 42f);

            // Play as Guest Button
            CoastalUiFactory.CreateButton("GuestBtn", card.transform, sprites.SlateButton, font, "PLAY AS GUEST (LOCAL PROFILE)", 13, CoastalUiPixelArt.SelectIceWhite, HandleGuestLogin, out var gBtnRect, out _);
            gBtnRect.anchorMin = new Vector2(0f, 0f);
            gBtnRect.anchorMax = new Vector2(1f, 0f);
            gBtnRect.pivot = new Vector2(0.5f, 0f);
            gBtnRect.anchoredPosition = new Vector2(0f, 14f);
            gBtnRect.sizeDelta = new Vector2(-32f, 38f);
        }

        static void CreateFieldLabel(Transform parent, Font font, string text, float yOffset)
        {
            var lbl = CoastalUiFactory.CreateText(text + "Label", parent, font, text, 11, CoastalUiPixelArt.SilverHighlight, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            lbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            lbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            lbl.rectTransform.pivot = new Vector2(0.5f, 1f);
            lbl.rectTransform.anchoredPosition = new Vector2(0f, yOffset);
            lbl.rectTransform.sizeDelta = new Vector2(-32f, 18f);
        }

        void ApplyMode(bool register)
        {
            isRegisterMode = register;
            if (loginTabImg != null) loginTabImg.sprite = register ? sprites.TabInactiveButton : sprites.TabActiveButton;
            if (registerTabImg != null) registerTabImg.sprite = register ? sprites.TabActiveButton : sprites.TabInactiveButton;
            if (loginTabLabel != null) loginTabLabel.color = register ? CoastalUiPixelArt.MutedText : CoastalUiPixelArt.SelectIceWhite;
            if (registerTabLabel != null) registerTabLabel.color = register ? CoastalUiPixelArt.SelectIceWhite : CoastalUiPixelArt.MutedText;
            if (confirmRow != null) confirmRow.SetActive(register);
            if (rememberRow != null) rememberRow.SetActive(!register);
            if (primaryBtnLabel != null) primaryBtnLabel.text = register ? "CREATE ACCOUNT" : "SIGN IN";
            SetFeedback(string.Empty, false);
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

            if (isRegisterMode)
            {
                string confirm = confirmPasswordInput != null ? confirmPasswordInput.text : string.Empty;
                if (!string.Equals(pass, confirm, System.StringComparison.Ordinal))
                {
                    SetFeedback("Passwords do not match.", true);
                    return;
                }

                var reg = session.AuthService.Register(user, pass);
                if (!reg.Success)
                {
                    SetFeedback(reg.Message, true);
                    return;
                }

                SetFeedback(reg.Message, false);
                session.Transitions.LoadSceneSimple(AppSceneNames.Character, "Account created! Opening Character Select...");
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
                session.Transitions.LoadSceneSimple(AppSceneNames.Character, "Loading your travelers...");
            }
        }

        void HandleGuestLogin()
        {
            if (session == null || session.AuthService == null) return;
            var res = session.AuthService.LoginAsGuest(null);
            if (res.Success)
            {
                session.Transitions.LoadSceneSimple(AppSceneNames.Character, "Loading guest profile...");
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
    }
}
