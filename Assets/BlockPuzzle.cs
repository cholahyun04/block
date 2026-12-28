using System.Collections;
using System.Collections.Generic;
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
    private SupabaseConnection connection;
    private string nickname;
    private readonly Queue<(int Score, int ClearedLines)> pendingCloudRounds = new();
    private bool syncingCloudSave;
    private float fallTime;
    private float moveRepeatTime;
    private int moveDirection;

    internal void BeginSession(string nickname, Font nicknameFont, SupabaseConnection connection)
    {
        if (board != null)
            return;

        this.nickname = nickname;
        this.connection = connection;
        boardView = GetComponent<BlockBoardView>();
        boardView.Initialize(width, height);
        hud = GetComponent<BlockPuzzleHud>();
        hud.Initialize(StartRound, RefreshRanking, nickname, nicknameFont);
        StartRound();
        StartCoroutine(SyncCloudSave(loadSavedRecord: true));
    }

    private void StartRound()
    {
        board = new BlockBoard(width, height, new[] { singleLineScore, doubleLineScore, tripleLineScore, fourLineScore });
        fallTime = 0f;
        moveRepeatTime = 0f;
        moveDirection = 0;
        boardView.Draw(board);
        hud.Refresh(board);
        hud.SetRecordStatus(string.Empty);
    }

    private void LateUpdate()
    {
        if (board == null)
            return;

        boardView.FitCamera(hud.ProfileBounds);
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
                RefreshAfterLock();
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
                RefreshAfterLock();
            fallTime = 0f;
            changed = true;
        }

        if (changed)
            boardView.Draw(board);
    }

    private void RefreshAfterLock()
    {
        hud.Refresh(board);
        if (!board.GameOver)
            return;

        pendingCloudRounds.Enqueue((board.Score, board.ClearedLines));
        if (!syncingCloudSave)
            StartCoroutine(SyncCloudSave(loadSavedRecord: false));

        if (board.Score <= 0)
        {
            hud.SetRecordStatus("1점부터 기록을 저장합니다.");
            RefreshRanking();
            return;
        }

        BlockBoard finishedBoard = board;
        hud.SetRecordStatus("기록 저장 중…");
        hud.SetRankingLoading();
        StartCoroutine(connection.UploadScore(nickname, finishedBoard.Score, problem =>
        {
            // 새 판을 시작한 뒤에는 이전 판의 저장 응답을 화면에 표시하지 않는다.
            if (board != finishedBoard)
                return;

            hud.SetRecordStatus(problem == null ? "기록 저장 완료" : $"기록 저장 실패\n{problem}", problem != null);
            RefreshRanking();
        }));
    }

    private IEnumerator SyncCloudSave(bool loadSavedRecord)
    {
        syncingCloudSave = true;
        if (loadSavedRecord)
        {
            hud.SetCloudSaveStatus("내 기록 불러오는 중…");
            yield return connection.LoadSave(ShowCloudSave);
        }

        while (pendingCloudRounds.Count > 0)
        {
            var round = pendingCloudRounds.Dequeue();
            hud.SetCloudSaveStatus("내 기록 저장 중…");
            yield return connection.UpdateSave(nickname, round.Score, round.ClearedLines, ShowCloudSave);
        }

        syncingCloudSave = false;
    }

    private void ShowCloudSave(SupabaseConnection.CloudSave save, string problem)
    {
        if (problem != null)
        {
            hud.SetCloudSaveStatus(problem, failed: true);
            return;
        }

        hud.SetCloudSave(save);
        hud.SetCloudSaveStatus(string.Empty);
    }

    private void RefreshRanking()
    {
        if (board == null || !board.GameOver)
            return;

        BlockBoard finishedBoard = board;
        hud.SetRankingLoading();
        StartCoroutine(connection.LoadRanking((ranking, problem) =>
        {
            if (board == finishedBoard)
                hud.SetRankingResult(ranking, problem);
        }));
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
