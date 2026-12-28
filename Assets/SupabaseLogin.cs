using System;
using System.Net.Mail;
using UnityEngine;
using UnityEngine.UIElements;

[RequireComponent(typeof(SupabaseConnection))]
public sealed class SupabaseLogin : MonoBehaviour
{
    [SerializeField] private BlockPuzzle puzzle;

    private SupabaseConnection connection;
    private PanelSettings panelSettings;
    private UIDocument document;
    private Font koreanFont;
    private VisualElement controls;
    private TextField emailField;
    private TextField passwordField;
    private TextField nicknameField;
    private Label status;

    private void Start()
    {
        connection = GetComponent<SupabaseConnection>();
        koreanFont = Resources.Load<Font>("S02/NotoSansKR-VF");
        panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        panelSettings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("S02/LoginTheme");
        panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        panelSettings.screenMatchMode = PanelScreenMatchMode.Expand;
        panelSettings.referenceResolution = new Vector2Int(800, 600);

        document = gameObject.AddComponent<UIDocument>();
        document.panelSettings = panelSettings;
        VisualElement root = document.rootVisualElement;
        root.style.flexGrow = 1;
        root.styleSheets.Add(Resources.Load<StyleSheet>("S02/LoginStyle"));
        Resources.Load<VisualTreeAsset>("S02/LoginLayout").CloneTree(root);

        FontDefinition font = FontDefinition.FromFont(koreanFont);
        root.style.unityFontDefinition = font;
        root.Query<TextElement>().ForEach(element => element.style.unityFontDefinition = font);

        controls = root.Q("controls");
        emailField = root.Q<TextField>("email");
        passwordField = root.Q<TextField>("password");
        passwordField.isPasswordField = true;
        nicknameField = root.Q<TextField>("nickname");
        status = root.Q<Label>("status");
        root.Q<Button>("sign-up").clicked += SignUp;
        root.Q<Button>("sign-in").clicked += SignIn;
    }

    private void SignUp()
    {
        if (!TryReadCredentials(out string email, out string password))
            return;

        string nickname = nicknameField.value?.Trim();
        if (string.IsNullOrWhiteSpace(nickname))
        {
            ShowStatus("회원가입에 사용할 닉네임을 입력해 주세요.", true);
            return;
        }

        controls.SetEnabled(false);
        ShowStatus("회원가입을 요청하는 중입니다.", false);
        StartCoroutine(connection.SignUp(email, password, nickname, problem =>
        {
            controls.SetEnabled(true);
            ShowStatus(problem ?? "회원가입 요청을 받았습니다. 확인 메일이 오면 인증한 뒤 로그인해 주세요.", problem != null);
        }));
    }

    private void SignIn()
    {
        if (!TryReadCredentials(out string email, out string password))
            return;

        controls.SetEnabled(false);
        ShowStatus("로그인하는 중입니다.", false);
        StartCoroutine(connection.SignIn(email, password, (nickname, problem) =>
        {
            if (problem != null)
            {
                controls.SetEnabled(true);
                ShowStatus(problem, true);
                return;
            }

            passwordField.value = string.Empty;
            document.enabled = false;
            puzzle.BeginSession(nickname, koreanFont, connection);
        }));
    }

    private bool TryReadCredentials(out string email, out string password)
    {
        email = emailField.value?.Trim();
        password = passwordField.value;
        if (!IsValidEmail(email))
        {
            ShowStatus("올바른 이메일 주소를 입력해 주세요.", true);
            return false;
        }

        if (string.IsNullOrEmpty(password))
        {
            ShowStatus("비밀번호를 입력해 주세요.", true);
            return false;
        }

        return true;
    }

    private static bool IsValidEmail(string email)
    {
        if (string.IsNullOrEmpty(email))
            return false;

        try
        {
            return string.Equals(email, new MailAddress(email).Address, StringComparison.OrdinalIgnoreCase);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private void ShowStatus(string message, bool failed)
    {
        status.text = message;
        status.EnableInClassList("status--error", failed);
    }

    private void OnDestroy()
    {
        if (panelSettings != null)
            Destroy(panelSettings);
    }
}
