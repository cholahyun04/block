using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(BlockBoardView), typeof(BlockPuzzleHud))]
public sealed class BlockPuzzle : MonoBehaviour
{
    [SerializeField, Min(4)] private int width = 10;
    [SerializeField, Min(4)] private int height = 20;
    [SerializeField, Min(0.01f)] private float fallInterval = 0.65f;
    [SerializeField, Min(0.01f)] private float softDropInterval = 0.06f;
    [SerializeField, Min(0.01f)] private float moveRepeatDelay = 0.16f;
    [SerializeField, Min(0.01f)] private float moveRepeatInterval = 0.065f;
    [SerializeField, Min(0)] private int singleLineScore = 100;
    [SerializeField, Min(0)] private int doubleLineScore = 300;
    [SerializeField, Min(0)] private int tripleLineScore = 500;
    [SerializeField, Min(0)] private int fourLineScore = 800;
    [SerializeField, Min(1)] private int linesPerSpeedIncrease = 10;
    [SerializeField, Range(0.1f, 1f)] private float fallIntervalMultiplier = 0.85f;
    [SerializeField, Min(0.01f)] private float minimumFallInterval = 0.10f;

    private BlockBoard board;
    private BlockBoardView boardView;
    private BlockPuzzleHud hud;
    private float fallTime;
    private float moveRepeatTime;
    private int moveDirection;

    internal void BeginSession(string nickname, Font nicknameFont)
    {
        if (board != null)
            return;

        boardView = GetComponent<BlockBoardView>();
        boardView.Initialize(width, height);
        hud = GetComponent<BlockPuzzleHud>();
        hud.Initialize(StartRound, nickname, nicknameFont);
        StartRound();
    }

    private void StartRound()
    {
        board = new BlockBoard(width, height, new[] { singleLineScore, doubleLineScore, tripleLineScore, fourLineScore });
        fallTime = 0f;
        moveRepeatTime = 0f;
        moveDirection = 0;
        boardView.Draw(board);
        hud.Refresh(board);
    }

    private void LateUpdate()
    {
        if (board == null)
            return;

        boardView.FitCamera();
        hud.Layout(boardView.GetHudTopLeftInViewport(), boardView.GetHudViewportWidth());
    }

    private void Update()
    {
        if (board == null || board.GameOver)
            return;

        Keyboard keyboard = Keyboard.current;
        float elapsed = Time.deltaTime;
        bool changed = false;
        bool softDrop = false;
        bool softDropPressed = false;
        if (keyboard != null)
        {
            changed = MoveHorizontally(keyboard, elapsed);
            if (keyboard.upArrowKey.wasPressedThisFrame)
                changed |= board.TryRotate();

            if (keyboard.spaceKey.wasPressedThisFrame)
            {
                board.HardDrop();
                fallTime = 0f;
                boardView.Draw(board);
                hud.Refresh(board);
                return;
            }

            softDrop = keyboard.downArrowKey.isPressed;
            softDropPressed = keyboard.downArrowKey.wasPressedThisFrame;
        }

        fallTime += elapsed;
        float automaticInterval = board.GetFallInterval(fallInterval, minimumFallInterval, linesPerSpeedIncrease, fallIntervalMultiplier);
        float interval = softDrop ? Mathf.Min(softDropInterval, automaticInterval) : automaticInterval;
        if (softDropPressed || fallTime >= interval)
        {
            if (board.StepDown())
                hud.Refresh(board);
            fallTime = 0f;
            changed = true;
        }

        if (changed)
            boardView.Draw(board);
    }

    private bool MoveHorizontally(Keyboard keyboard, float elapsed)
    {
        int direction = 0;
        if (keyboard.leftArrowKey.isPressed)
            direction--;
        if (keyboard.rightArrowKey.isPressed)
            direction++;

        if (direction == 0)
        {
            moveDirection = 0;
            return false;
        }

        if (direction != moveDirection)
        {
            moveDirection = direction;
            moveRepeatTime = moveRepeatDelay;
        }
        else
        {
            moveRepeatTime -= elapsed;
            if (moveRepeatTime > 0f)
                return false;

            moveRepeatTime = moveRepeatInterval;
        }

        return board.TryMove(new Vector2Int(direction, 0));
    }
}
