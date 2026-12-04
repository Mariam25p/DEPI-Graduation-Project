using UnityEngine;
using UnityEngine.UI;

public class CardView : MonoBehaviour
{
    [Header("العناصر البصرية")]
    [SerializeField] private Image faceImage;      // صورة الوش (الشكل)
    [SerializeField] private GameObject backObject; // غطاء الكارت (اللي بيظهر وهو مقفول)

    private Button button;
    private int shapeId;        // رقم الشكل
    private bool isGroupA;      // هل الكارت في المجموعة أ؟
    private int slotIndex;      // رقمه في مجموعته
    private System.Action<CardView> onClickCallback; // دالة المدير اللي بتتنادى عند الضغط

    // ===== التهيئة =====
    public void Init(int shape, bool groupA, int slot, Sprite faceSprite, System.Action<CardView> callback)
    {
        shapeId = shape;
        isGroupA = groupA;
        slotIndex = slot;
        onClickCallback = callback;

        if (faceImage != null && faceSprite != null)
            faceImage.sprite = faceSprite;

        button = GetComponent<Button>();
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(HandleClick);

        SetFaceUp(false);   // يبدأ مقفول
        SetMatched(false);  // يبدأ غير متطابق
    }

    // ===== لما اللاعب يضغط =====
    private void HandleClick()
    {
        onClickCallback?.Invoke(this); // بلّغ المدير بس، ومتنفذش أي قرار
    }

    // ===== القلب (إظهار/إخفاء الوش) =====
    public void SetFaceUp(bool up)
    {
        if (faceImage != null) faceImage.enabled = up;
        if (backObject != null) backObject.SetActive(!up);
    }

    // ===== التطابق (تعطيل الزر وتلوينه) =====
    public void SetMatched(bool matched)
    {
        if (button != null) button.interactable = !matched;

        if (matched)
        {
            // لون أخضر خفيف يدل على التطابق
            var img = GetComponent<Image>();
            if (img != null) img.color = new Color(0.6f, 1f, 0.6f);
        }
    }

    // ===== خصائص للقراءة من المدير =====
    public int ShapeId => shapeId;
    public bool IsGroupA => isGroupA;
    public int SlotIndex => slotIndex;
}