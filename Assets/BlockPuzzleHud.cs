using System.Collections.Generic;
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
    private const float ResultWidth = 372f;
    private const float ResultHeight = 320f;
    private const float RankingWidth = 420f;
    private const float RankingHeight = 456f;
    private const float CardGap = 16f;
    private const float ProfileLeft = 20f;
    private const float ProfileWidth = 330f;
    private const float ProfileBottom = 88f;
    private static readonly Color PanelColor = new Color32(25, 35, 53, 255);
    private static readonly Color InsetColor = new Color32(15, 23, 38, 255);
    private static readonly Color LabelColor = new Color32(183, 200, 226, 255);
    private static readonly Color AccentColor = new Color32(93, 221, 233, 255);
    private static readonly Color OwnRankColor = new Color32(255, 210, 86, 255);
    private static readonly Color ErrorColor = new Color32(255, 168, 163, 255);

    private readonly Image[] previewCells = new Image[BlockBoard.BlockSize];
    private readonly RankingRow[] rankingRows = new RankingRow[SupabaseConnection.RankingLimit];
    private RectTransform sidebar;
    private RectTransform resultGroup;
    private RectTransform resultCard;
    private RectTransform rankingCard;
    private Image resultBackdrop;
    private Text scoreValue;
    private Text linesValue;
    private Text finalScoreValue;
    private Text recordStatus;
    private Text rankingStatus;
    private Button refreshRankingButton;
    private Text cloudSaveValues;
    private Text cloudSaveStatus;
    private Font font;

    internal Vector2 ProfileBounds => new Vector2(Mathf.Min(ProfileLeft + ProfileWidth, Screen.width - 16f), ProfileBottom);

    private sealed class RankingRow
    {
        public GameObject Container;
        public Text Rank;
        public Text Nickname;
        public Text Score;
    }

    internal void Initialize(UnityAction restart, UnityAction refreshRanking, string nickname, Font nicknameFont)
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

        cloudSaveValues = CreateLabel(string.Empty, canvasRoot, ProfileLeft, 44, ProfileWidth, 23, 16, LabelColor);
        cloudSaveValues.font = nicknameFont;
        cloudSaveStatus = CreateLabel(string.Empty, canvasRoot, ProfileLeft, 66, ProfileWidth, 21, 14, LabelColor);
        cloudSaveStatus.font = nicknameFont;
        SetCloudSave(null);

        BuildSidebar(canvasRoot);
        BuildResultScreen(canvasRoot, restart, refreshRanking, nicknameFont);
    }

    internal void Layout(Vector2 sidebarTopLeft, float sidebarViewportWidth)
    {
        float profileWidth = Mathf.Max(1f, ProfileBounds.x - ProfileLeft);
        cloudSaveValues.rectTransform.sizeDelta = new Vector2(profileWidth, 23f);
        cloudSaveStatus.rectTransform.sizeDelta = new Vector2(profileWidth, 21f);
        sidebar.anchorMin = sidebar.anchorMax = sidebarTopLeft;
        float sidebarScale = Screen.width * sidebarViewportWidth / SidebarWidth;
        sidebar.localScale = new Vector3(sidebarScale, sidebarScale, 1f);

        bool stacked = Screen.height > Screen.width;
        float groupWidth = stacked ? RankingWidth : ResultWidth + CardGap + RankingWidth;
        float groupHeight = stacked ? ResultHeight + CardGap + RankingHeight : RankingHeight;
        resultGroup.sizeDelta = new Vector2(groupWidth, groupHeight);
        resultCard.anchoredPosition = stacked
            ? new Vector2((RankingWidth - ResultWidth) / 2f, 0)
            : new Vector2(0, (ResultHeight - groupHeight) / 2f);
        rankingCard.anchoredPosition = stacked
            ? new Vector2(0, -ResultHeight - CardGap)
            : new Vector2(ResultWidth + CardGap, 0);
        float resultScale = Mathf.Min(1.6f, Mathf.Min(Screen.width / (groupWidth + 48f), Screen.height / (groupHeight + 40f)));
        resultGroup.localScale = new Vector3(resultScale, resultScale, 1f);
    }

    internal void SetCloudSave(SupabaseConnection.CloudSave save)
    {
        int bestScore = save?.best_score ?? 0;
        int playCount = save?.play_count ?? 0;
        int totalLines = save?.total_lines ?? 0;
        cloudSaveValues.text = $"최고 점수 {bestScore:N0}  ·  판 수 {playCount:N0}  ·  지운 줄 수 {totalLines:N0}";
    }

    internal void SetCloudSaveStatus(string message, bool failed = false)
    {
        cloudSaveStatus.text = message;
        cloudSaveStatus.color = failed ? ErrorColor : LabelColor;
    }

    internal void SetRecordStatus(string message, bool failed = false)
    {
        recordStatus.text = message;
        recordStatus.color = failed ? ErrorColor : LabelColor;
    }

    internal void SetRankingLoading()
    {
        foreach (RankingRow row in rankingRows)
            row.Container.SetActive(false);

        rankingStatus.color = LabelColor;
        rankingStatus.text = "랭킹 불러오는 중…";
        refreshRankingButton.interactable = false;
    }

    internal void SetRankingResult(IReadOnlyList<SupabaseConnection.RankingEntry> ranking, string problem)
    {
        int count = ranking?.Count ?? 0;
        for (int index = 0; index < rankingRows.Length; index++)
        {
            RankingRow row = rankingRows[index];
            row.Container.SetActive(index < count);
            if (index >= count)
                continue;

            SupabaseConnection.RankingEntry entry = ranking[index];
            row.Nickname.text = string.IsNullOrWhiteSpace(entry.nickname) ? "플레이어" : entry.nickname;
            row.Score.text = entry.score.ToString("N0");
            row.Rank.color = row.Nickname.color = row.Score.color = entry.IsOwn ? OwnRankColor : Color.white;
        }

        rankingStatus.color = problem == null ? LabelColor : ErrorColor;
        rankingStatus.text = problem != null
            ? $"랭킹을 불러오지 못했습니다.\n{problem}"
            : count == 0 ? "등록된 기록이 없습니다." : string.Empty;
        refreshRankingButton.interactable = true;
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

    private void BuildResultScreen(RectTransform canvasRoot, UnityAction restart, UnityAction refreshRanking, Font koreanFont)
    {
        resultBackdrop = CreateImage("Result Backdrop", canvasRoot, 0, 0, 0, 0, new Color32(7, 12, 22, 218));
        resultBackdrop.raycastTarget = true;
        resultBackdrop.rectTransform.anchorMin = Vector2.zero;
        resultBackdrop.rectTransform.anchorMax = Vector2.one;
        resultBackdrop.rectTransform.offsetMin = resultBackdrop.rectTransform.offsetMax = Vector2.zero;

        resultGroup = CreateRect("Result Layout", resultBackdrop.rectTransform, Vector2.zero, Vector2.zero);
        resultGroup.anchorMin = resultGroup.anchorMax = resultGroup.pivot = new Vector2(0.5f, 0.5f);
        resultCard = CreateImage("Result Card", resultGroup, 0, 0, ResultWidth, ResultHeight, PanelColor).rectTransform;
        CreateImage("Top Accent", resultCard, 0, 0, ResultWidth, 5, AccentColor);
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
        BuildRankingCard(refreshRanking, koreanFont);
        resultBackdrop.gameObject.SetActive(false);
    }

    private void BuildRankingCard(UnityAction refreshRanking, Font koreanFont)
    {
        rankingCard = CreateImage("Ranking Card", resultGroup, 0, 0, RankingWidth, RankingHeight, PanelColor).rectTransform;
        CreateImage("Top Accent", rankingCard, 0, 0, RankingWidth, 5, AccentColor);
        CreateRankingLabel("랭킹 TOP 10", rankingCard, 22, 16, 240, 42, 26, Color.white, koreanFont);

        Image refreshImage = CreateImage("Refresh Ranking", rankingCard, 289, 19, 109, 36, AccentColor);
        refreshImage.raycastTarget = true;
        refreshRankingButton = refreshImage.gameObject.AddComponent<Button>();
        refreshRankingButton.targetGraphic = refreshImage;
        refreshRankingButton.onClick.AddListener(refreshRanking);
        Text refreshLabel = CreateRankingLabel("새로고침", refreshImage.rectTransform, 0, 0, 109, 36, 16, InsetColor, koreanFont);
        refreshLabel.alignment = TextAnchor.MiddleCenter;

        CreateRankingLabel("순위", rankingCard, 22, 68, 52, 27, 16, LabelColor, koreanFont);
        CreateRankingLabel("닉네임", rankingCard, 79, 68, 215, 27, 16, LabelColor, koreanFont);
        Text scoreHeader = CreateRankingLabel("점수", rankingCard, 299, 68, 99, 27, 16, LabelColor, koreanFont);
        scoreHeader.alignment = TextAnchor.MiddleRight;
        CreateImage("Ranking Divider", rankingCard, 22, 98, 376, 1, LabelColor);

        for (int index = 0; index < rankingRows.Length; index++)
        {
            RectTransform row = CreateRect($"Rank {index + 1}", rankingCard, new Vector2(0, -105 - index * 28), new Vector2(RankingWidth, 28));
            var labels = new RankingRow
            {
                Container = row.gameObject,
                Rank = CreateRankingLabel((index + 1).ToString(), row, 22, 0, 52, 28, 17, Color.white, koreanFont),
                Nickname = CreateRankingLabel(string.Empty, row, 79, 0, 215, 28, 17, Color.white, koreanFont),
                Score = CreateRankingLabel(string.Empty, row, 299, 0, 99, 28, 17, Color.white, koreanFont)
            };
            labels.Score.alignment = TextAnchor.MiddleRight;
            labels.Container.SetActive(false);
            rankingRows[index] = labels;
        }

        rankingStatus = CreateRankingLabel(string.Empty, rankingCard, 22, 392, 376, 51, 16, LabelColor, koreanFont);
    }

    private Text CreateRankingLabel(string text, RectTransform parent, float x, float y, float width, float height,
        int fontSize, Color color, Font koreanFont)
    {
        Text label = CreateLabel(text, parent, x, y, width, height, fontSize, color);
        label.font = koreanFont;
        label.supportRichText = false;
        return label;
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
