using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MemoryGameManager : MonoBehaviour
{
    [Header("الكارت والمجموعات")]
    [SerializeField] private CardView cardPrefab;
    [SerializeField] private Transform groupAContainer;
    [SerializeField] private Transform groupBContainer;

    [Header("المحتوى")]
    [SerializeField] private Sprite[] shapeSprites;
    [SerializeField] private int numberOfPairs = 8;

    [Header("التوقيت والصعوبة")]
    [SerializeField] private float mismatchDelay = 0.6f;
    [SerializeField] private float matchDelay = 0.25f;
    [SerializeField] private float startPeekDuration = 3f; // الكروت هتظهر كام ثانية في الأول
    [SerializeField] private float gameTimeLimit = 60f;    // الوقت المسموح للعب (ثواني)

    // ===== الحالة =====
    private CardView firstPick;
    private bool locked;
    private int moves;
    private int matches;
    private int totalPairs;
    private float timeRemaining;
    private bool isGameActive;

    // ===== الأحداث للواجهة (UI) =====
    public event Action OnGameWin;
    public event Action OnGameLose;
    public event Action<int, int> OnStatsChanged; // (Moves, Matches)
    public event Action<float> OnTimeChanged;     // (Time Remaining)

    private readonly Dictionary<int, List<CardView>> shapeToCards = new Dictionary<int, List<CardView>>();

    private void Start()
    {
        // فك قفل الماوس عشان نلعب البازل
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        StartGame();
    }

    private void Update()
    {
        // تحديث العداد طالما اللعبة شغالة
        if (isGameActive)
        {
            timeRemaining -= Time.deltaTime;
            OnTimeChanged?.Invoke(timeRemaining);

            if (timeRemaining <= 0)
            {
                timeRemaining = 0;
                isGameActive = false;
                locked = true; // نقفل اللوحة
                StopAllCoroutines(); // نلغي أي أنيميشن شغال
                OnGameLose?.Invoke();
            }
        }
    }

    public void StartGame()
    {
        StopAllCoroutines();
        ClearContainer(groupAContainer);
        ClearContainer(groupBContainer);
        shapeToCards.Clear();

        firstPick = null;
        locked = true; // نقفلها مؤقتاً عشان عرض البداية
        moves = 0;
        matches = 0;
        isGameActive = false;
        timeRemaining = gameTimeLimit;

        totalPairs = Mathf.Min(numberOfPairs, shapeSprites.Length);

        List<int> chosen = new List<int>();
        for (int i = 0; i < shapeSprites.Length; i++) chosen.Add(i);
        Shuffle(chosen);
        chosen = chosen.GetRange(0, totalPairs);

        List<int> aShapes = new List<int>(chosen);
        List<int> bShapes = new List<int>(chosen);
        Shuffle(aShapes);
        Shuffle(bShapes);

        for (int i = 0; i < aShapes.Count; i++)
            CreateCard(aShapes[i], groupAContainer, i, true);

        for (int i = 0; i < bShapes.Count; i++)
            CreateCard(bShapes[i], groupBContainer, i, false);

        OnStatsChanged?.Invoke(moves, matches);
        OnTimeChanged?.Invoke(timeRemaining);

        // نبدأ بعرض الكروت
        StartCoroutine(InitialPeek());
    }

    private IEnumerator InitialPeek()
    {
        // 1. نعرض كل الكروت
        foreach (var list in shapeToCards.Values)
        {
            foreach (var card in list) card.SetFaceUp(true);
        }

        // 2. نستنى المدة المحددة
        yield return new WaitForSeconds(startPeekDuration);

        // 3. نقفل الكروت
        foreach (var list in shapeToCards.Values)
        {
            foreach (var card in list) card.SetFaceUp(false);
        }

        // 4. نبدأ اللعبة
        locked = false;
        isGameActive = true;
    }

    private CardView CreateCard(int shapeId, Transform parent, int slot, bool isGroupA)
    {
        CardView card = Instantiate(cardPrefab, parent);
        card.Init(shapeId, isGroupA, slot, shapeSprites[shapeId], OnCardClicked);

        if (!shapeToCards.ContainsKey(shapeId))
            shapeToCards[shapeId] = new List<CardView>();
        shapeToCards[shapeId].Add(card);

        return card;
    }

    private void OnCardClicked(CardView card)
    {
        if (locked || !isGameActive) return;
        if (card == firstPick) return;

        card.SetFaceUp(true);

        if (firstPick == null)
        {
            firstPick = card;
            return;
        }

        locked = true;
        moves++;
        OnStatsChanged?.Invoke(moves, matches);

        if (IsMatch(firstPick, card))
        {
            StartCoroutine(HandleMatch(firstPick, card));
        }
        else
        {
            StartCoroutine(HandleMismatch(firstPick, card));
        }
    }

    private bool IsMatch(CardView a, CardView b)
    {
        return a.ShapeId == b.ShapeId && a.IsGroupA != b.IsGroupA;
    }

    private IEnumerator HandleMatch(CardView a, CardView b)
    {
        a.SetMatched(true);
        b.SetMatched(true);
        RemoveFromDictionary(a);
        RemoveFromDictionary(b);

        yield return new WaitForSeconds(matchDelay);

        Destroy(a.gameObject);
        Destroy(b.gameObject);

        matches++;
        OnStatsChanged?.Invoke(moves, matches);

        firstPick = null;
        locked = false;

        if (matches >= totalPairs)
        {
            isGameActive = false;
            OnGameWin?.Invoke();
        }
    }

    private IEnumerator HandleMismatch(CardView a, CardView b)
    {
        yield return new WaitForSeconds(mismatchDelay);

        a.SetFaceUp(false);
        b.SetFaceUp(false);

        firstPick = null;
        locked = false;
    }

    private void RemoveFromDictionary(CardView card)
    {
        if (shapeToCards.TryGetValue(card.ShapeId, out var list))
        {
            list.Remove(card);
            if (list.Count == 0) shapeToCards.Remove(card.ShapeId);
        }
    }

    private void ClearContainer(Transform t)
    {
        for (int i = t.childCount - 1; i >= 0; i--)
            Destroy(t.GetChild(i).gameObject);
    }

    private void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}