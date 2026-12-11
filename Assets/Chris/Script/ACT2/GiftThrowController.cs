using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class GiftThrowController : MonoBehaviour
{
    [Header("References")]
    public GiftTossManager manager;
    public GameObject giftPrefab;
    public Camera arCamera; // Leave empty to auto-use Camera.main

    [Header("Held Gift Positioning (Relative to Camera)")]
    public Vector3 holdOffset = new Vector3(0f, -0.22f, 0.7f);
    public float dragVisualShift = 0.08f;
    public float respawnDelay = 0.6f;

    [Header("Swipe Tuning (Screen Height Fractions)")]
    [Range(0.03f, 0.2f)] public float minSwipeFraction = 0.06f;
    [Range(0.2f, 0.7f)] public float maxSwipeFraction = 0.4f;

    [Header("Throw Physics")]
    public float minForwardSpeed = 2.5f;
    public float maxForwardSpeed = 7.5f;
    public float minUpwardSpeed = 2.2f;
    public float maxUpwardSpeed = 5.2f;
    public float horizontalAimStrength = 3.0f;
    public float spinStrength = 6.0f;
    public float missedGiftLifetime = 5.0f;

    private GameObject heldGift;
    private Rigidbody heldRb;
    private bool isDragging;
    private Vector2 dragStartPos;
    private float currentPower;

    private readonly List<GameObject> activeThrownGifts = new List<GameObject>();
    private Coroutine respawnCoroutine;

    void Awake()
    {
        if (arCamera == null)
            arCamera = Camera.main;
    }

    void Update()
    {
        if (arCamera == null)
            arCamera = Camera.main;

        if (manager == null || !manager.IsPlaying || arCamera == null)
        {
            if (isDragging) CancelDrag();
            return;
        }

        UpdateHeldGiftPose();
        HandleSwipeInput();
    }

    public void SpawnNextGiftNow()
    {
        if (respawnCoroutine != null)
        {
            StopCoroutine(respawnCoroutine);
            respawnCoroutine = null;
        }

        if (heldGift != null) Destroy(heldGift);
        if (giftPrefab == null || arCamera == null) return;

        heldGift = Instantiate(giftPrefab, GetHoldWorldPosition(0f), arCamera.transform.rotation);
        heldRb = heldGift.GetComponent<Rigidbody>();
        if (heldRb == null)
            heldRb = heldGift.AddComponent<Rigidbody>();

        heldRb.isKinematic = true;
        heldRb.useGravity = true;
    }

    public void ClearAllGifts()
    {
        CancelDrag();

        if (respawnCoroutine != null)
        {
            StopCoroutine(respawnCoroutine);
            respawnCoroutine = null;
        }

        if (heldGift != null)
        {
            Destroy(heldGift);
            heldGift = null;
            heldRb = null;
        }

        for (int i = activeThrownGifts.Count - 1; i >= 0; i--)
        {
            if (activeThrownGifts[i] != null)
                Destroy(activeThrownGifts[i]);
        }
        activeThrownGifts.Clear();
    }

    private void UpdateHeldGiftPose()
    {
        if (heldGift == null) return;

        heldGift.transform.position = GetHoldWorldPosition(currentPower);
        heldGift.transform.rotation = arCamera.transform.rotation * Quaternion.Euler(currentPower * -20f, 0f, 0f);
    }

    private Vector3 GetHoldWorldPosition(float power)
    {
        Vector3 offset = holdOffset + new Vector3(0f, power * dragVisualShift, 0f);
        return arCamera.transform.TransformPoint(offset);
    }

    private void HandleSwipeInput()
    {
        if (heldGift == null) return;

        if (TryGetPointerEvents(out bool pressed, out bool held, out bool released, out Vector2 pos, out int touchId))
        {
            if (pressed)
            {
                if (IsPointerOverUI(touchId)) return;

                isDragging = true;
                dragStartPos = pos;
                currentPower = 0f;
                manager.SetThrowPowerGauge(0f);
            }
            else if (held && isDragging)
            {
                float deltaY = pos.y - dragStartPos.y;
                float maxPixels = Screen.height * maxSwipeFraction;
                currentPower = Mathf.Clamp01(deltaY / Mathf.Max(1f, maxPixels));
                manager.SetThrowPowerGauge(currentPower);
            }
            else if (released && isDragging)
            {
                Vector2 delta = pos - dragStartPos;
                float minPixels = Screen.height * minSwipeFraction;

                if (delta.y >= minPixels)
                    LaunchHeldGift(delta);
                else
                    CancelDrag();
            }
        }
    }

    private void LaunchHeldGift(Vector2 swipeDelta)
    {
        float maxPixels = Screen.height * maxSwipeFraction;
        float power = Mathf.Clamp01(swipeDelta.y / Mathf.Max(1f, maxPixels));
        float horizontalNorm = Mathf.Clamp(swipeDelta.x / (Screen.width * 0.5f), -1f, 1f);

        float forwardSpeed = Mathf.Lerp(minForwardSpeed, maxForwardSpeed, power);
        float upwardSpeed = Mathf.Lerp(minUpwardSpeed, maxUpwardSpeed, power);
        float sideSpeed = horizontalNorm * horizontalAimStrength;

        // Flatten camera forward slightly and use world Up so the arc feels natural when looking down in AR
        Vector3 launchForward = arCamera.transform.forward;
        Vector3 velocity = (launchForward * forwardSpeed)
                         + (Vector3.up * upwardSpeed)
                         + (arCamera.transform.right * sideSpeed);

        GameObject thrown = heldGift;
        Rigidbody rb = heldRb;
        heldGift = null;
        heldRb = null;

        isDragging = false;
        currentPower = 0f;
        manager.SetThrowPowerGauge(0f);
        manager.NotifyFirstThrow();

        rb.isKinematic = false;
        rb.linearVelocity = velocity;
        rb.angularVelocity = new Vector3(
            Random.Range(-spinStrength, spinStrength),
            Random.Range(-spinStrength, spinStrength),
            Random.Range(-spinStrength, spinStrength)
        );

        activeThrownGifts.Add(thrown);
        Destroy(thrown, missedGiftLifetime);

        respawnCoroutine = StartCoroutine(RespawnAfterDelay());
    }

    private void CancelDrag()
    {
        isDragging = false;
        currentPower = 0f;
        if (manager != null) manager.SetThrowPowerGauge(0f);
    }

    private IEnumerator RespawnAfterDelay()
    {
        yield return new WaitForSeconds(respawnDelay);
        respawnCoroutine = null;

        if (manager != null && manager.IsPlaying)
            SpawnNextGiftNow();
    }

    private bool TryGetPointerEvents(out bool pressed, out bool held, out bool released, out Vector2 pos, out int touchId)
    {
        pressed = held = released = false;
        pos = Vector2.zero;
        touchId = -1;

        var touch = Touchscreen.current;
        if (touch != null)
        {
            var primary = touch.primaryTouch;
            if (primary.press.wasPressedThisFrame || primary.press.isPressed || primary.press.wasReleasedThisFrame)
            {
                pressed = primary.press.wasPressedThisFrame;
                held = primary.press.isPressed;
                released = primary.press.wasReleasedThisFrame;
                pos = primary.position.ReadValue();
                touchId = primary.touchId.ReadValue();
                return true;
            }
        }

        var mouse = Mouse.current;
        if (mouse != null)
        {
            if (mouse.leftButton.wasPressedThisFrame || mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame)
            {
                pressed = mouse.leftButton.wasPressedThisFrame;
                held = mouse.leftButton.isPressed;
                released = mouse.leftButton.wasReleasedThisFrame;
                pos = mouse.position.ReadValue();
                return true;
            }
        }

        return false;
    }

    private bool IsPointerOverUI(int touchId)
    {
        if (EventSystem.current == null) return false;
        return touchId >= 0
            ? EventSystem.current.IsPointerOverGameObject(touchId)
            : EventSystem.current.IsPointerOverGameObject();
    }
}