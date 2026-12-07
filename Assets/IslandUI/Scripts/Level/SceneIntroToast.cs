using System.Collections;
using UnityEngine;

// Shows one or two messages a moment after the level starts.
public class SceneIntroToast : MonoBehaviour
{
    public float delay = 1.5f;
    [TextArea] public string first = "Fresh air at last! You made it out of the cave.";
    [TextArea] public string second = "";
    public float gap = 3.5f;

    IEnumerator Start()
    {
        yield return new WaitForSeconds(delay);
        if (!string.IsNullOrEmpty(first)) LevelHUD.Toast(first);
        if (string.IsNullOrEmpty(second)) yield break;
        yield return new WaitForSeconds(gap);
        LevelHUD.Toast(second);
    }
}
