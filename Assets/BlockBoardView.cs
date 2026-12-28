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

    private MeshRenderer[,] cellRenderers;
    private Material quadMaterial;
    private MaterialPropertyBlock colorProperties;
    private GUIStyle gameOverStyle;
    private bool gameOver;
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

        gameOver = board.GameOver;
        if (gameOver)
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

    private void LateUpdate()
    {
        if (cellRenderers != null)
            FitCamera();
    }

    private void FitCamera()
    {
        float margin = frameThickness + cameraMargin;
        float halfWidth = boardWidth / 2f + margin;
        float halfHeight = boardHeight / 2f + margin;
        boardCamera.orthographicSize = Mathf.Max(halfHeight, halfWidth / boardCamera.aspect);
    }

    private void OnGUI()
    {
        if (!gameOver || Event.current.type != EventType.Repaint)
            return;

        gameOverStyle ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white }
        };

        float width = Mathf.Min(280f, Screen.width * 0.84f);
        var panel = new Rect((Screen.width - width) / 2f, Screen.height / 2f - 34f, width, 68f);
        gameOverStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(width / 10f), 12, 28);
        GUI.DrawTexture(panel, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f,
            new Color32(14, 21, 35, 245), 0f, 8f);
        GUI.Label(panel, "GAME OVER", gameOverStyle);
    }

    private void OnDestroy()
    {
        if (quadMaterial != null)
            Destroy(quadMaterial);
    }
}
