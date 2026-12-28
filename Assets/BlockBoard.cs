using System;
using UnityEngine;

internal sealed class BlockBoard
{
    private static readonly Vector2Int[][] Shapes =
    {
        new[] { new Vector2Int(-1, 0), new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0) },
        new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1) },
        new[] { new Vector2Int(-1, 0), new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1) },
        new[] { new Vector2Int(-1, 0), new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(1, 1) },
        new[] { new Vector2Int(-1, 1), new Vector2Int(0, 1), new Vector2Int(0, 0), new Vector2Int(1, 0) },
        new[] { new Vector2Int(-1, 1), new Vector2Int(-1, 0), new Vector2Int(0, 0), new Vector2Int(1, 0) },
        new[] { new Vector2Int(-1, 0), new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(1, 1) }
    };

    private static readonly Vector2Int[] RotationOffsets =
    {
        Vector2Int.zero, Vector2Int.left, Vector2Int.right,
        Vector2Int.left * 2, Vector2Int.right * 2, Vector2Int.up
    };

    private readonly int[,] cells;
    private readonly int[] lineScores;
    private readonly int[] bag = new int[Shapes.Length];
    private Vector2Int origin;
    private int rotation;
    private int nextShape;

    public int Width { get; }
    public int Height { get; }
    public int ActiveColor { get; private set; }
    public int NextColor { get; private set; }
    public int Score { get; private set; }
    public int ClearedLines { get; private set; }
    public bool GameOver { get; private set; }
    public const int BlockSize = 4;

    public BlockBoard(int width, int height, int[] lineScores)
    {
        Width = width;
        Height = height;
        cells = new int[height, width];
        this.lineScores = lineScores;
        for (int index = 0; index < bag.Length; index++)
            bag[index] = index + 1;

        nextShape = bag.Length;
        NextColor = TakeNextColor();
        Spawn();
    }

    public int GetColor(int x, int y) => cells[y, x];

    public Vector2Int GetActiveCell(int index) => origin + GetOffset(index, rotation);

    public Vector2Int GetNextCell(int index) => Shapes[NextColor - 1][index];

    public float GetFallInterval(float startInterval, float minimumInterval, int linesPerIncrease, float multiplier)
    {
        int speedIncreases = ClearedLines / linesPerIncrease;
        float fastestInterval = Mathf.Min(startInterval, minimumInterval);
        return fastestInterval + (startInterval - fastestInterval) * Mathf.Pow(multiplier, speedIncreases);
    }

    public bool TryMove(Vector2Int direction)
    {
        Vector2Int nextOrigin = origin + direction;
        if (!CanPlace(nextOrigin, rotation))
            return false;

        origin = nextOrigin;
        return true;
    }

    public bool TryRotate()
    {
        if (ActiveColor == 2)
            return false;

        int nextRotation = (rotation + 1) % 4;
        foreach (Vector2Int offset in RotationOffsets)
        {
            Vector2Int nextOrigin = origin + offset;
            if (!CanPlace(nextOrigin, nextRotation))
                continue;

            origin = nextOrigin;
            rotation = nextRotation;
            return true;
        }

        return false;
    }

    public bool StepDown()
    {
        if (TryMove(Vector2Int.down))
            return false;

        LockAndSpawn();
        return true;
    }

    public void HardDrop()
    {
        while (TryMove(Vector2Int.down))
        {
        }

        LockAndSpawn();
    }

    private bool CanPlace(Vector2Int nextOrigin, int nextRotation)
    {
        for (int index = 0; index < BlockSize; index++)
        {
            Vector2Int cell = nextOrigin + GetOffset(index, nextRotation);
            if (cell.x < 0 || cell.x >= Width || cell.y < 0 || cell.y >= Height ||
                cells[cell.y, cell.x] != 0)
                return false;
        }

        return true;
    }

    private Vector2Int GetOffset(int index, int turns)
    {
        Vector2Int offset = Shapes[ActiveColor - 1][index];
        return turns switch
        {
            1 => new Vector2Int(offset.y, -offset.x),
            2 => -offset,
            3 => new Vector2Int(-offset.y, offset.x),
            _ => offset
        };
    }

    private void LockAndSpawn()
    {
        for (int index = 0; index < BlockSize; index++)
        {
            Vector2Int cell = GetActiveCell(index);
            cells[cell.y, cell.x] = ActiveColor;
        }

        int cleared = ClearFullRows();
        ClearedLines += cleared;
        if (cleared > 0)
            Score += lineScores[cleared - 1];

        Spawn();
    }

    private int ClearFullRows()
    {
        int writeRow = 0;
        for (int readRow = 0; readRow < Height; readRow++)
        {
            int column = 0;
            while (column < Width && cells[readRow, column] != 0)
                column++;

            if (column == Width)
                continue;

            // 남은 줄을 아래에서부터 채워 여러 줄이 동시에 지워져도 순서를 유지한다.
            if (writeRow != readRow)
                Array.Copy(cells, readRow * Width, cells, writeRow * Width, Width);

            writeRow++;
        }

        Array.Clear(cells, writeRow * Width, (Height - writeRow) * Width);
        return Height - writeRow;
    }

    private void Spawn()
    {
        ActiveColor = NextColor;
        NextColor = TakeNextColor();
        origin = new Vector2Int(Width / 2 - 1, Height - 2);
        rotation = 0;
        GameOver = !CanPlace(origin, rotation);
    }

    private int TakeNextColor()
    {
        // 일곱 종류를 한 번씩 섞어서 같은 종류가 오래 나오지 않는 경우를 줄인다.
        if (nextShape == bag.Length)
        {
            for (int index = bag.Length - 1; index > 0; index--)
            {
                int other = UnityEngine.Random.Range(0, index + 1);
                (bag[index], bag[other]) = (bag[other], bag[index]);
            }

            nextShape = 0;
        }

        return bag[nextShape++];
    }
}
