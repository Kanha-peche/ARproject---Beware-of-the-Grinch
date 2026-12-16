using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class Act4GiftARPlace : MonoBehaviour
{
    [Header("Références")]
    [Tooltip("Glisse ici l'objet SM_GiftB présent dans la scène")]
    public Transform targetGift;
    public Act4EndUI act4UI;
    public Act4ZoneDetector zoneDetector;

    [Header("Placement AR")]
    [Tooltip("Coché = pose le cadeau automatiquement. Décoché = touche la grille au sol pour le poser.")]
    public bool autoPlaceOnSurface = false;
    public float minDistance = 0.4f;
    public float maxDistance = 3.5f;

    [Tooltip("Ajustement d'angle si besoin (ex: X = -90 pour le mettre debout)")]
    public Vector3 rotationOffset = Vector3.zero;

    private ARRaycastManager raycastManager;
    private ARPlaneManager planeManager;
    private Act4GiftTremble giftTremble;
    private Quaternion initialGiftRotation;
    private bool isPlaced;
    private static readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();

    void Awake()
    {
        raycastManager = GetComponent<ARRaycastManager>();
        if (raycastManager == null) raycastManager = FindFirstObjectByType<ARRaycastManager>();

        planeManager = GetComponent<ARPlaneManager>();
        if (planeManager == null) planeManager = FindFirstObjectByType<ARPlaneManager>();
    }

    void Start()
    {
        if (zoneDetector != null)
            zoneDetector.enabled = false;

        if (targetGift != null)
        {
            initialGiftRotation = targetGift.rotation;
            giftTremble = targetGift.GetComponent<Act4GiftTremble>();
            targetGift.gameObject.SetActive(false);
        }
    }

    void Update()
    {
        if (isPlaced || targetGift == null || raycastManager == null) return;

        if (act4UI != null && act4UI.hudTreeScanner != null && !act4UI.hudTreeScanner.activeInHierarchy)
            return;

        Camera cam = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
        if (cam == null) return;

        Vector2 screenPoint;
        if (autoPlaceOnSurface)
        {
            screenPoint = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        }
        else if (!TryGetTapPosition(out screenPoint))
        {
            return;
        }

        if (raycastManager.Raycast(screenPoint, hits, TrackableType.PlaneWithinPolygon))
        {
            Pose hitPose = hits[0].pose;
            float distance = Vector3.Distance(cam.transform.position, hitPose.position);
            if (distance < minDistance || distance > maxDistance) return;

            PlaceGiftAt(hitPose, cam.transform.position);
        }
    }

    private bool TryGetTapPosition(out Vector2 position)
    {
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            position = Touchscreen.current.primaryTouch.position.ReadValue();
            return true;
        }

        if (Pointer.current != null && Pointer.current.press.wasPressedThisFrame)
        {
            position = Pointer.current.position.ReadValue();
            return true;
        }

        position = Vector2.zero;
        return false;
    }

    private void PlaceGiftAt(Pose hitPose, Vector3 cameraPosition)
    {
        isPlaced = true;

        targetGift.SetParent(null, true);
        targetGift.position = hitPose.position;

        Vector3 lookDir = cameraPosition - hitPose.position;
        lookDir.y = 0f;
        Quaternion baseRot = lookDir != Vector3.zero
            ? Quaternion.LookRotation(lookDir) * initialGiftRotation
            : initialGiftRotation;

        targetGift.rotation = baseRot * Quaternion.Euler(rotationOffset);

        // Réactive obligatoirement le cadeau et tous ses renderers
        targetGift.gameObject.SetActive(true);
        foreach (Renderer r in targetGift.GetComponentsInChildren<Renderer>(true))
        {
            r.enabled = true;
        }

        if (giftTremble != null)
            giftTremble.CacheBasePose();

        if (zoneDetector != null)
            zoneDetector.enabled = true;

        if (planeManager != null)
        {
            planeManager.enabled = false;
            foreach (var plane in planeManager.trackables)
            {
                plane.gameObject.SetActive(false);
            }
        }
    }
}