using UnityEngine;
using UnityEngine.InputSystem;

public class TestOrbitCamera : MonoBehaviour
{
    public Transform target;          // Drag Act3_Bomb_Root here
    public float distance = 1.2f;     // Adjust in Inspector if bomb looks too big/small
    public float heightOffset = 0.2f;
    public float mouseSpeed = 0.4f;
    public float keySpeed = 90f;

    private float currentAngle = 0f;

    void LateUpdate()
    {
        if (target == null) return;

        // Orbit with Right Mouse Button drag
        if (Mouse.current != null && Mouse.current.rightButton.isPressed)
        {
            currentAngle += Mouse.current.delta.x.ReadValue() * mouseSpeed;
        }

        // Zoom with Scroll Wheel
        if (Mouse.current != null)
        {
            float scroll = Mouse.current.scroll.y.ReadValue();
            if (Mathf.Abs(scroll) > 0.01f)
            {
                distance = Mathf.Clamp(distance - scroll * 0.001f, 0.4f, 5f);
            }
        }

        // Backup orbit with Left / Right Arrow keys
        if (Keyboard.current != null)
        {
            if (Keyboard.current.leftArrowKey.isPressed) currentAngle -= keySpeed * Time.deltaTime;
            if (Keyboard.current.rightArrowKey.isPressed) currentAngle += keySpeed * Time.deltaTime;
        }

        Vector3 center = target.position + Vector3.up * heightOffset;
        Quaternion rotation = Quaternion.Euler(20f, currentAngle, 0f);
        transform.position = center + rotation * (Vector3.back * distance);
        transform.LookAt(center);
    }
}