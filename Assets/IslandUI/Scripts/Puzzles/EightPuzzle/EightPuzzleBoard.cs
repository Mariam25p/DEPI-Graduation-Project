// 8-Puzzle logic by our teammate (from the "Mystery Island" project, Scripts/Puzzles/EightPuzzle).
// Copied unchanged. Used by CaveRockPuzzle to seal the cave entrance in Level 2.
#nullable enable

using System;

namespace MysteryIsland.Puzzles.EightPuzzle
{
    /// <summary>
    /// Pure logic core for the classic 3x3 8-Puzzle mini-game.
    /// Handles grid state, movement validation, inversion-based solvability checking,
    /// randomized solvable board generation, and solved state detection.
    /// </summary>
    public class EightPuzzleBoard
    {
        public const int GridSize = 3;
        public const int TotalTiles = GridSize * GridSize; // 9
        public const int EmptyTile = 0;

        private readonly int[] tiles = new int[TotalTiles];
        private static readonly int[] SolvedLayout = { 1, 2, 3, 4, 5, 6, 7, 8, 0 };

        public int MoveCount { get; private set; }
        public bool IsSolved => CheckIfSolved();

        public event Action? OnBoardChanged;
        public event Action<int, int>? OnTileMoved; // (movedTileValue, newMoveCount)
        public event Action? OnPuzzleSolved;

        /// <summary>
        /// Creates an 8-Puzzle board. If autoShuffle is true, generates a randomized solvable puzzle.
        /// </summary>
        public EightPuzzleBoard(bool autoShuffle = false, Random? rng = null)
        {
            ResetToSolved();
            if (autoShuffle)
            {
                Shuffle(rng);
            }
        }

        /// <summary>
        /// Creates an 8-Puzzle board with a specific layout.
        /// </summary>
        public EightPuzzleBoard(int[] initialLayout)
        {
            if (initialLayout == null || initialLayout.Length != TotalTiles)
            {
                throw new ArgumentException($"Layout must contain exactly {TotalTiles} elements.", nameof(initialLayout));
            }

            if (!IsValidBoard(initialLayout))
            {
                throw new ArgumentException("Layout must contain numbers 0 through 8 with no duplicates.", nameof(initialLayout));
            }

            Array.Copy(initialLayout, tiles, TotalTiles);
            MoveCount = 0;
        }

        public int GetTile(int index)
        {
            if (index < 0 || index >= TotalTiles)
            {
                throw new IndexOutOfRangeException($"Index {index} is out of range for 3x3 grid.");
            }
            return tiles[index];
        }

        public int GetTile(int row, int col)
        {
            if (row < 0 || row >= GridSize || col < 0 || col >= GridSize)
            {
                throw new IndexOutOfRangeException($"Grid position ({row}, {col}) is out of bounds.");
            }
            return tiles[row * GridSize + col];
        }

        public int[] GetTiles()
        {
            int[] copy = new int[TotalTiles];
            Array.Copy(tiles, copy, TotalTiles);
            return copy;
        }

        public int GetEmptyIndex()
        {
            for (int i = 0; i < TotalTiles; i++)
            {
                if (tiles[i] == EmptyTile) return i;
            }
            return -1;
        }

        public int GetTileIndex(int tileValue)
        {
            for (int i = 0; i < TotalTiles; i++)
            {
                if (tiles[i] == tileValue) return i;
            }
            return -1;
        }

        public bool CanMove(int index)
        {
            if (index < 0 || index >= TotalTiles) return false;
            if (tiles[index] == EmptyTile) return false;

            int emptyIndex = GetEmptyIndex();
            if (emptyIndex < 0) return false;

            int row = index / GridSize;
            int col = index % GridSize;
            int emptyRow = emptyIndex / GridSize;
            int emptyCol = emptyIndex % GridSize;

            int dRow = Math.Abs(row - emptyRow);
            int dCol = Math.Abs(col - emptyCol);

            // Directly adjacent horizontally or vertically (Manhattan distance == 1), no diagonals
            return (dRow == 1 && dCol == 0) || (dRow == 0 && dCol == 1);
        }

        public bool CanMove(int row, int col)
        {
            if (row < 0 || row >= GridSize || col < 0 || col >= GridSize) return false;
            return CanMove(row * GridSize + col);
        }

        public bool CanMoveTile(int tileValue)
        {
            int index = GetTileIndex(tileValue);
            return index >= 0 && CanMove(index);
        }

        public bool TryMove(int index)
        {
            if (!CanMove(index)) return false;

            int emptyIndex = GetEmptyIndex();
            int movedValue = tiles[index];

            // Swap tile with empty slot
            tiles[emptyIndex] = movedValue;
            tiles[index] = EmptyTile;
            MoveCount++;

            OnTileMoved?.Invoke(movedValue, MoveCount);
            OnBoardChanged?.Invoke();

            if (IsSolved)
            {
                OnPuzzleSolved?.Invoke();
            }

            return true;
        }

        public bool TryMove(int row, int col)
        {
            if (row < 0 || row >= GridSize || col < 0 || col >= GridSize) return false;
            return TryMove(row * GridSize + col);
        }

        public bool TryMoveTile(int tileValue)
        {
            int index = GetTileIndex(tileValue);
            if (index < 0) return false;
            return TryMove(index);
        }

        public void ResetToSolved()
        {
            Array.Copy(SolvedLayout, tiles, TotalTiles);
            MoveCount = 0;
            OnBoardChanged?.Invoke();
        }

        /// <summary>
        /// Randomizes the board into a valid, solvable, not-already-solved state.
        /// </summary>
        public void Shuffle(Random? rng = null)
        {
            rng ??= new Random();

            int[] numbers = new int[TotalTiles];
            for (int i = 0; i < TotalTiles; i++) numbers[i] = i;

            do
            {
                // Fisher-Yates shuffle
                for (int i = TotalTiles - 1; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    (numbers[i], numbers[j]) = (numbers[j], numbers[i]);
                }

                // Ensure solvable by parity of inversions
                if (!IsSolvable(numbers))
                {
                    // Swap two non-empty tiles to invert permutation parity
                    int firstNonEmpty = -1;
                    int secondNonEmpty = -1;
                    for (int i = 0; i < TotalTiles; i++)
                    {
                        if (numbers[i] != EmptyTile)
                        {
                            if (firstNonEmpty == -1) firstNonEmpty = i;
                            else if (secondNonEmpty == -1)
                            {
                                secondNonEmpty = i;
                                break;
                            }
                        }
                    }

                    if (firstNonEmpty != -1 && secondNonEmpty != -1)
                    {
                        (numbers[firstNonEmpty], numbers[secondNonEmpty]) = (numbers[secondNonEmpty], numbers[firstNonEmpty]);
                    }
                }
            } while (CheckIfSolved(numbers)); // Avoid starting in already-solved state

            Array.Copy(numbers, tiles, TotalTiles);
            MoveCount = 0;
            OnBoardChanged?.Invoke();
        }

        public void SetLayout(int[] newLayout)
        {
            if (newLayout == null || newLayout.Length != TotalTiles || !IsValidBoard(newLayout))
            {
                throw new ArgumentException("Invalid layout provided.");
            }

            Array.Copy(newLayout, tiles, TotalTiles);
            MoveCount = 0;
            OnBoardChanged?.Invoke();

            if (IsSolved)
            {
                OnPuzzleSolved?.Invoke();
            }
        }

        private bool CheckIfSolved()
        {
            return CheckIfSolved(tiles);
        }

        public static bool CheckIfSolved(int[] layout)
        {
            if (layout == null || layout.Length != TotalTiles) return false;
            for (int i = 0; i < TotalTiles; i++)
            {
                if (layout[i] != SolvedLayout[i]) return false;
            }
            return true;
        }

        public static bool IsValidBoard(int[] layout)
        {
            if (layout == null || layout.Length != TotalTiles) return false;
            bool[] seen = new bool[TotalTiles];
            for (int i = 0; i < TotalTiles; i++)
            {
                int val = layout[i];
                if (val < 0 || val >= TotalTiles || seen[val]) return false;
                seen[val] = true;
            }
            return true;
        }

        /// <summary>
        /// Counts inversions among non-empty tiles (1..8).
        /// </summary>
        public static int CountInversions(int[] layout)
        {
            if (layout == null) return 0;
            int inversions = 0;
            for (int i = 0; i < layout.Length; i++)
            {
                int a = layout[i];
                if (a == EmptyTile) continue;

                for (int j = i + 1; j < layout.Length; j++)
                {
                    int b = layout[j];
                    if (b == EmptyTile) continue;

                    if (a > b)
                    {
                        inversions++;
                    }
                }
            }
            return inversions;
        }

        /// <summary>
        /// In 3x3 8-Puzzle, a layout is solvable if and only if the number of inversions is even.
        /// </summary>
        public static bool IsSolvable(int[] layout)
        {
            if (!IsValidBoard(layout)) return false;
            return CountInversions(layout) % 2 == 0;
        }
    }
}
