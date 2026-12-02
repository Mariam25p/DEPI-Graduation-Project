using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Stones that wait under the water and rise one by one when the puzzle is solved.
public class RisingStones : MonoBehaviour
{
    public Transform[] stones;
    public float sinkDepth = 1.6f;
    public float riseTime = 0.9f;
    public float delayBetween = 0.3f;
    public AudioClip riseSound;
    [Range(0f, 1f)] public float riseVolume = 0.8f;

    readonly List<Vector3> targets = new List<Vector3>();

    void Awake()
    {
        foreach (var s in stones)
        {
            targets.Add(s.position);
            s.position -= Vector3.up * sinkDepth;
        }
    }

    public void Rise()
    {
        AudioFX.Play(riseSound, riseVolume);
        StartCoroutine(RiseRoutine());
    }

    IEnumerator RiseRoutine()
    {
        for (int i = 0; i < stones.Length; i++)
        {
            StartCoroutine(Move(stones[i], targets[i]));
            yield return new WaitForSeconds(delayBetween);
        }
    }

    IEnumerator Move(Transform t, Vector3 to)
    {
        Vector3 from = t.position;
        for (float k = 0; k < 1f; k += Time.deltaTime / riseTime)
        {
            float e = 1f - (1f - k) * (1f - k);
            t.position = Vector3.Lerp(from, to, e);
            yield return null;
        }
        t.position = to;
    }
}
