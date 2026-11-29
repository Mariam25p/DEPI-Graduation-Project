using UnityEngine;

// Put on the menu camera: slowly circles the scene behind the menu.
public class MenuCameraOrbit : MonoBehaviour
{
    public Transform pivot;              // optional: a point in the middle of the mountains
    public float degreesPerSecond = 3f;

    void Update()
    {
        if (pivot)
            transform.RotateAround(pivot.position, Vector3.up, degreesPerSecond * Time.deltaTime);
        else
            transform.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.World);
    }
}
