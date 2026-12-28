using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public sealed class BlockPuzzleHud : MonoBehaviour
{
    private const float SidebarWidth = 256f;
    private const float SidebarHeight = 360f;
    internal const float SidebarHeightPerWidth = SidebarHeight / SidebarWidth;
    private const float PreviewCellSize = 32f;
    private static readonly Color PanelColor = new Color32(25, 35, 53, 255);
    private static readonly Color InsetColor = new Color32(15, 23, 38, 255);
    private static readonly Color LabelColor = new Color32(183, 200, 226, 255);
    private static readonly Color AccentColor = new Color32(93, 221, 233, 255);

    private readonly Image[] previewCells = new Image[BlockBoard.BlockSize];
    private RectTransform sidebar;
    private RectTransform resultCard;
    private Image resultBackdrop;
    private Text scoreValue;
    private Text linesValue;
    private Text finalScoreValue;
    private Text recordStatus;
    private Font font;

    internal void Initialize(UnityAction restart, string nickname, Font nicknameFont)
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        RectTransform canvasRoot = CreateRect("Puzzle HUD", transform, Vector2.zero, Vector2.zero);
        Canvas canvas = canvasRoot.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasRoot.gameObject.AddComponent<GraphicRaycaster>();

        if (EventSystem.current == null)
        {
            var eventSystem = new GameObject("Puzzle Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystem.transform.SetParent(transform, false);
        }

        Text playerName = CreateLabel(nickname, canvasRoot, 20, 12, 290, 34, 22, Color.white);
        playerName.font = nicknameFont;
        playerName.supportRichText = false;
        playerName.rectTransform.anchorMin = new Vector2(0f, 1f);
        playerName.rectTransform.anchorMax = new Vector2(0.47f, 1f);
        playerName.rectTransform.sizeDelta = new Vector2(-32f, 34f);

        BuildSidebar(canvasRoot);
        BuildResultScreen(canvasRoot, restart, nicknameFont);
    }

    internal void Layout(Vector2 sidebarTopLeft, float sidebarViewportWidth)
    {
        sidebar.anchorMin = sidebar.anchorMax = sidebarTopLeft;
        float sidebarScale = Screen.width * sidebarViewportWidth / SidebarWidth;
        sidebar.localScale = new Vector3(sidebarScale, sidebarScale, 1f);

        float resultScale = Mathf.Min(1.6f, Mathf.Min(Screen.width / 420f, Screen.height / 380f));
        resultCard.localScale = new Vector3(resultScale, resultScale, 1f);
    }

    internal void SetRecordStatus(string message, bool failed = false)
    {
        recordStatus.text = message;
        recordStatus.color = failed ? new Color32(255, 168, 163, 255) : LabelColor;
    }

    internal void Refresh(BlockBoard board)
    {
        scoreValue.text = board.Score.ToString("N0");
        linesValue.text = board.ClearedLines.ToString("N0");
        DrawPreview(board);
        if (board.GameOver)
            finalScoreValue.text = scoreValue.text;

        resultBackdrop.gameObject.SetActive(board.GameOver);
    }

    private void BuildSidebar(RectTransform canvasRoot)
    {
        sidebar = CreateImage("Sidebar", canvasRoot, 0, 0, SidebarWidth, SidebarHeight, PanelColor).rectTransform;
        CreateImage("Top Accent", sidebar, 0, 0, SidebarWidth, 4, AccentColor);
        CreateLabel("SCORE", sidebar, 22, 20, 212, 24, 20, LabelColor);
        scoreValue = CreateLabel("0", sidebar, 22, 45, 212, 50, 42, Color.white);
        CreateImage("Divider", sidebar, 22, 109, 212, 1, LabelColor);
        CreateLabel("LINES CLEARED", sidebar, 22, 126, 212, 25, 20, LabelColor);
        linesValue = CreateLabel("0", sidebar, 22, 155, 212, 40, 34, Color.white);
        CreateLabel("NEXT BLOCK", sidebar, 22, 213, 212, 25, 20, LabelColor);
        RectTransform preview = CreateImage("Preview", sidebar, 22, 248, 212, 90, InsetColor).rectTransform;

        for (int index = 0; index < previewCells.Length; index++)
        {
            Image cell = CreateImage("Preview Cell", preview, 0, 0, PreviewCellSize - 3, PreviewCellSize - 3, Color.white);
            cell.rectTransform.anchorMin = cell.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            cell.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            previewCells[index] = cell;
        }
    }

    private void DrawPreview(BlockBoard board)
    {
        Vector2Int min = board.GetNextCell(0);
        Vector2Int max = min;
        for (int index = 1; index < previewCells.Length; index++)
        {
            Vector2Int cell = board.GetNextCell(index);
            min = Vector2Int.Min(min, cell);
            max = Vector2Int.Max(max, cell);
        }

        Vector2 center = ((Vector2)min + max) / 2f;
        Color color = BlockBoardView.GetPieceColor(board.NextColor);
        for (int index = 0; index < previewCells.Length; index++)
        {
            previewCells[index].rectTransform.anchoredPosition = ((Vector2)board.GetNextCell(index) - center) * PreviewCellSize;
            previewCells[index].color = color;
        }
    }

    private void BuildResultScreen(RectTransform canvasRoot, UnityAction restart, Font koreanFont)
    {
        resultBackdrop = CreateImage("Result Backdrop", canvasRoot, 0, 0, 0, 0, new Color32(7, 12, 22, 218));
        resultBackdrop.raycastTarget = true;
        resultBackdrop.rectTransform.anchorMin = Vector2.zero;
        resultBackdrop.rectTransform.anchorMax = Vector2.one;
        resultBackdrop.rectTransform.offsetMin = resultBackdrop.rectTransform.offsetMax = Vector2.zero;

        resultCard = CreateImage("Result Card", resultBackdrop.rectTransform, 0, 0, 372, 320, PanelColor).rectTransform;
        resultCard.anchorMin = resultCard.anchorMax = new Vector2(0.5f, 0.5f);
        resultCard.pivot = new Vector2(0.5f, 0.5f);
        resultCard.anchoredPosition = Vector2.zero;
        CreateImage("Top Accent", resultCard, 0, 0, 372, 5, AccentColor);
        CreateLabel("GAME OVER", resultCard, 24, 25, 324, 46, 34, Color.white, true);
        CreateLabel("FINAL SCORE", resultCard, 24, 90, 324, 24, 20, LabelColor, true);
        finalScoreValue = CreateLabel("0", resultCard, 24, 118, 324, 60, 48, Color.white, true);
        recordStatus = CreateLabel(string.Empty, resultCard, 24, 180, 324, 58, 17, LabelColor, true);
        recordStatus.gameObject.name = "Record Status";
        recordStatus.font = koreanFont;
        recordStatus.fontStyle = FontStyle.Normal;

        Image buttonImage = CreateImage("Restart Button", resultCard, 26, 244, 320, 52, AccentColor);
        buttonImage.raycastTarget = true;
        Button button = buttonImage.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        button.onClick.AddListener(restart);
        CreateLabel("RESTART", buttonImage.rectTransform, 0, 0, 320, 52, 23, InsetColor, true);
        resultBackdrop.gameObject.SetActive(false);
    }

    private Text CreateLabel(string content, RectTransform parent, float x, float y, float width, float height,
        int fontSize, Color color, bool centered = false)
    {
        RectTransform rect = CreateRect(content, parent, new Vector2(x, -y), new Vector2(width, height));
        Text label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = fontSize;
        label.fontStyle = FontStyle.Bold;
        label.text = content;
        label.color = color;
        label.alignment = centered ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
        label.raycastTarget = false;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 12;
        label.resizeTextMaxSize = fontSize;
        return label;
    }

    private static Image CreateImage(string name, RectTransform parent, float x, float y, float width, float height, Color color)
    {
        RectTransform rect = CreateRect(name, parent, new Vector2(x, -y), new Vector2(width, height));
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform CreateRect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }
}
