using UnityEngine;
using UnityEngine.EventSystems;

// Small hover "pop" + optional hover/click sounds for menu buttons.
public class UIButtonFX : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public float hoverScale = 1.06f;
    public float speed = 12f;
    public AudioClip hoverSound;
    public AudioClip clickSound;
    [Range(0f, 1f)] public float soundVolume = 0.8f;

    Vector3 baseScale, target;

    void Awake()
    {
        baseScale = transform.localScale;
        target = baseScale;
    }

    void OnDisable()
    {
        transform.localScale = baseScale;
        target = baseScale;
    }

    void Update()
    {
        transform.localScale = Vector3.Lerp(transform.localScale, target, Time.unscaledDeltaTime * speed);
    }

    public void OnPointerEnter(PointerEventData e) { target = baseScale * hoverScale; PlaySound(hoverSound); }
    public void OnPointerExit(PointerEventData e)  { target = baseScale; }
    public void OnPointerClick(PointerEventData e) { PlaySound(clickSound); }

    void PlaySound(AudioClip clip) => AudioFX.Play(clip, soundVolume);
}
