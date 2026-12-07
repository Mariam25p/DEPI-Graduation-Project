using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Loads a scene behind a black "Loading..." screen and keeps it up for a few frames after the
// new scene is ready, so the player never sees the first heavy frames (freeze / blue flash).
// Use: SceneFader.Load("Level1");
public class SceneFader : MonoBehaviour
{
    public static bool Busy { get; private set; }

    Image black;
    Text label;

    public static void Load(string scene, float fadeIn = 0.35f)
    {
        if (Busy) return;
        var go = new GameObject("SceneFader");
        DontDestroyOnLoad(go);
        go.AddComponent<SceneFader>().StartCoroutine(go.GetComponent<SceneFader>().Run(scene, fadeIn));
    }

    IEnumerator Run(string scene, float fadeIn)
    {
        Busy = true;
        Build();

        for (float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime) { SetAlpha(t / fadeIn); yield return null; }
        SetAlpha(1f);
        label.enabled = true;
        yield return null;

        Time.timeScale = 1f;
        var op = SceneManager.LoadSceneAsync(scene);
        while (op != null && !op.isDone) yield return null;

        // Let the new scene start, build its UI and warm up its shaders behind the black screen.
        for (int i = 0; i < 12; i++) yield return null;
        yield return new WaitForSecondsRealtime(0.4f);

        label.enabled = false;
        for (float t = 0f; t < 0.7f; t += Time.unscaledDeltaTime) { SetAlpha(1f - t / 0.7f); yield return null; }
        Busy = false;
        Destroy(gameObject);
    }

    void SetAlpha(float a) => black.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a));

    void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        black = new GameObject("Black", typeof(RectTransform)).AddComponent<Image>();
        black.transform.SetParent(transform, false);
        var r = black.rectTransform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        black.raycastTarget = true;          // no clicks reach the old/new scene while loading
        SetAlpha(0f);

        label = new GameObject("Loading", typeof(RectTransform)).AddComponent<Text>();
        label.transform.SetParent(transform, false);
        var lr = label.rectTransform;
        lr.anchorMin = lr.anchorMax = lr.pivot = new Vector2(1f, 0f);
        lr.anchoredPosition = new Vector2(-60f, 50f);
        lr.sizeDelta = new Vector2(400f, 60f);
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 34;
        label.alignment = TextAnchor.MiddleRight;
        label.color = new Color(0.95f, 0.82f, 0.45f);
        label.text = "Loading...";
        label.enabled = false;
    }
}
