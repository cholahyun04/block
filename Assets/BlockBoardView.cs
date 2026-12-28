using UnityEngine;
using UnityEngine.Rendering;

public sealed class BlockBoardView : MonoBehaviour
{
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    private static readonly Color32[] PieceColors =
    {
        new Color32(25, 35, 53, 255),
        new Color32(66, 214, 230, 255),
        new Color32(255, 210, 86, 255),
        new Color32(178, 122, 255, 255),
        new Color32(99, 221, 145, 255),
        new Color32(255, 100, 126, 255),
        new Color32(99, 151, 255, 255),
        new Color32(255, 154, 77, 255)
    };

    [SerializeField] private Camera boardCamera;
    [SerializeField] private Shader quadShader;
    [SerializeField, Range(0f, 0.3f)] private float cellGap = 0.055f;
    [SerializeField, Min(0.01f)] private float frameThickness = 0.12f;
    [SerializeField, Min(0.1f)] private float cameraMargin = 1.05f;
    [SerializeField] private Color frameColor = new Color32(121, 151, 192, 255);
    [SerializeField, Min(0.1f)] private float hudGap = 0.75f;
    [SerializeField, Min(1f)] private float hudWidth = 6f;

    private MeshRenderer[,] cellRenderers;
    private Material quadMaterial;
    private MaterialPropertyBlock colorProperties;
    private float boardWidth;
    private float boardHeight;

    internal void Initialize(int width, int height)
    {
        boardWidth = width;
        boardHeight = height;
        quadMaterial = new Material(quadShader);
        colorProperties = new MaterialPropertyBlock();
        cellRenderers = new MeshRenderer[width, height];
        float cellSize = 1f - cellGap;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var position = new Vector2(x + 0.5f - width / 2f, y + 0.5f - height / 2f);
                cellRenderers[x, y] = CreateQuad($"Cell {x}, {y}", position, new Vector2(cellSize, cellSize));
            }
        }

        float edgeX = (width + frameThickness) / 2f;
        float edgeY = (height + frameThickness) / 2f;
        var horizontal = new Vector2(width + 2f * frameThickness, frameThickness);
        var vertical = new Vector2(frameThickness, height);
        SetColor(CreateQuad("Top Border", new Vector2(0, edgeY), horizontal), frameColor);
        SetColor(CreateQuad("Bottom Border", new Vector2(0, -edgeY), horizontal), frameColor);
        SetColor(CreateQuad("Left Border", new Vector2(-edgeX, 0), vertical), frameColor);
        SetColor(CreateQuad("Right Border", new Vector2(edgeX, 0), vertical), frameColor);
        FitCamera();
    }

    internal void Draw(BlockBoard board)
    {
        for (int y = 0; y < board.Height; y++)
        {
            for (int x = 0; x < board.Width; x++)
                SetColor(cellRenderers[x, y], PieceColors[board.GetColor(x, y)]);
        }

        if (board.GameOver)
            return;

        for (int index = 0; index < BlockBoard.BlockSize; index++)
        {
            Vector2Int cell = board.GetActiveCell(index);
            SetColor(cellRenderers[cell.x, cell.y], PieceColors[board.ActiveColor]);
        }
    }

    private MeshRenderer CreateQuad(string quadName, Vector2 position, Vector2 size)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = quadName;
        quad.transform.SetParent(transform, false);
        quad.transform.localPosition = position;
        quad.transform.localScale = new Vector3(size.x, size.y, 1f);
        Destroy(quad.GetComponent<MeshCollider>());

        MeshRenderer quadRenderer = quad.GetComponent<MeshRenderer>();
        quadRenderer.sharedMaterial = quadMaterial;
        quadRenderer.shadowCastingMode = ShadowCastingMode.Off;
        quadRenderer.receiveShadows = false;
        return quadRenderer;
    }

    private void SetColor(MeshRenderer quadRenderer, Color color)
    {
        colorProperties.SetColor(BaseColor, color);
        quadRenderer.SetPropertyBlock(colorProperties);
    }

    internal static Color GetPieceColor(int colorIndex) => PieceColors[colorIndex];

    internal void FitCamera(Vector2 profileBounds = default)
    {
        float margin = frameThickness + cameraMargin;
        float hudSpace = hudGap + hudWidth;
        float halfWidth = (boardWidth + hudSpace) / 2f + margin;
        float top = boardHeight / 2f + frameThickness;
        float hudHeight = hudWidth * BlockPuzzleHud.SidebarHeightPerWidth;
        float halfHeight = Mathf.Max(top, hudHeight - top) + cameraMargin;
        Vector3 cameraPosition = boardCamera.transform.position;
        cameraPosition.x = transform.position.x + hudSpace / 2f;
        cameraPosition.y = transform.position.y;
        float size = Mathf.Max(halfHeight, halfWidth / boardCamera.aspect);
        if (boardCamera.pixelHeight > 0)
        {
            float boardLeft = boardCamera.pixelWidth * (0.5f - (halfWidth - cameraMargin) / (2f * size * boardCamera.aspect));
            float boardTop = boardCamera.pixelHeight * (0.5f - top / (2f * size));
            if (boardLeft < profileBounds.x && boardTop < profileBounds.y)
            {
                // 기록 영역과 판이 겹칠 때만 위쪽 표시 공간을 확보한다.
                float reserved = Mathf.Clamp(profileBounds.y / boardCamera.pixelHeight, 0f, 0.35f);
                size = Mathf.Max(size, halfHeight / (1f - reserved));
                cameraPosition.y += size * reserved;
            }
        }

        boardCamera.transform.position = cameraPosition;
        boardCamera.orthographicSize = size;
    }

    internal Vector2 GetHudTopLeftInViewport()
    {
        Vector3 topLeft = transform.position + new Vector3(boardWidth / 2f + frameThickness + hudGap, boardHeight / 2f + frameThickness);
        return boardCamera.WorldToViewportPoint(topLeft);
    }

    internal float GetHudViewportWidth() => hudWidth / (2f * boardCamera.orthographicSize * boardCamera.aspect);

    private void OnDestroy()
    {
        if (quadMaterial != null)
            Destroy(quadMaterial);
    }
}
