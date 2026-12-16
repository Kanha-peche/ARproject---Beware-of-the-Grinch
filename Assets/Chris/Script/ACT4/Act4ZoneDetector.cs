using UnityEngine;

public class Act4ZoneDetector : MonoBehaviour
{
    [Header("References")]
    public Act4EndUI act4UI;
    public Transform targetGift;       // Drag SM_GiftB here
    public Camera arCamera;            // Leave empty to auto-use Camera.main

    [Header("Interaction Zone (Meters)")]
    [Tooltip("How close the player must be to the gift to unlock the button.")]
    public float enterDistance = 2.0f;
    [Tooltip("Extra buffer distance before leaving the zone to prevent flickering.")]
    public float exitDistanceBuffer = 0.3f;

    [Header("Aim Requirement")]
    [Tooltip("Require the phone to point toward the gift, not just stand near it.")]
    public bool requireAimingAtGift = true;
    [Tooltip("Max angle in degrees from the center of the screen to count as aimed.")]
    public float enterAimAngle = 22f;
    public float exitAimAngleBuffer = 6f;

    private bool currentlyInZone;

    void Awake()
    {
        if (arCamera == null)
            arCamera = Camera.main;
    }

    void Update()
    {
        if (arCamera == null)
            arCamera = Camera.main;

        if (act4UI == null || targetGift == null || arCamera == null)
            return;

        // Do not fight your manual Inspector debug toggle
        if (act4UI.debugForceInZone)
            return;

        // Only evaluate while the scanner HUD is active
        if (act4UI.hudTreeScanner == null || !act4UI.hudTreeScanner.activeInHierarchy)
            return;

        bool shouldBeInZone = EvaluateZone();

        if (shouldBeInZone != currentlyInZone)
        {
            currentlyInZone = shouldBeInZone;
            act4UI.SetInInteractionZone(currentlyInZone);
        }
    }

    private bool EvaluateZone()
    {
        Vector3 toGift = targetGift.position - arCamera.transform.position;
        float distance = toGift.magnitude;

        float maxDist = currentlyInZone ? enterDistance + exitDistanceBuffer : enterDistance;
        if (distance > maxDist)
            return false;

        if (!requireAimingAtGift || distance < 0.001f)
            return true;

        float angle = Vector3.Angle(arCamera.transform.forward, toGift);
        float maxAngle = currentlyInZone ? enterAimAngle + exitAimAngleBuffer : enterAimAngle;

        return angle <= maxAngle;
    }

    // Visualizes the interaction zone in the Scene View
    void OnDrawGizmosSelected()
    {
        if (targetGift == null) return;

        Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.25f);
        Gizmos.DrawSphere(targetGift.position, enterDistance);

        Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.9f);
        Gizmos.DrawWireSphere(targetGift.position, enterDistance);
    }
}