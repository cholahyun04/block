using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(BlockBoardView))]
public sealed class BlockPuzzle : MonoBehaviour
{
    [SerializeField, Min(4)] private int width = 10;
    [SerializeField, Min(4)] private int height = 20;
    [SerializeField, Min(0.01f)] private float fallInterval = 0.65f;
    [SerializeField, Min(0.01f)] private float softDropInterval = 0.06f;
    [SerializeField, Min(0.01f)] private float moveRepeatDelay = 0.16f;
    [SerializeField, Min(0.01f)] private float moveRepeatInterval = 0.065f;

    private BlockBoard board;
    private BlockBoardView boardView;
    private float fallTime;
    private float moveRepeatTime;
    private int moveDirection;

    private void Start()
    {
        board = new BlockBoard(width, height);
        boardView = GetComponent<BlockBoardView>();
        boardView.Initialize(width, height);
        boardView.Draw(board);
    }

    private void Update()
    {
        if (board.GameOver)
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
                return;
            }

            softDrop = keyboard.downArrowKey.isPressed;
            softDropPressed = keyboard.downArrowKey.wasPressedThisFrame;
        }

        fallTime += elapsed;
        float interval = softDrop ? softDropInterval : fallInterval;
        if (softDropPressed || fallTime >= interval)
        {
            board.StepDown();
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
