using UnityEngine;
using UnityEngine.SceneManagement;

public class OpenPuzzleScene : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        // نتأكد إن اللي خبط في البوكس هو اللاعب
        if (other.CompareTag("Player"))
        {
            Debug.Log("hit");

            // نفتح السين
            SceneManager.LoadScene("gradProject");
        }
    }
}
