using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class Act1PortalWallPlacer : MonoBehaviour
{
    [Header("Références Acte 1")]
    [Tooltip("Glisse ici l'objet Portal présent dans la scène")]
    public Transform portalRoot;
    public Act1ShooterManager shooterManager;
    public Act1UI uiManager;

    [Header("Réglages du Portail sur le Mur")]
    [Tooltip("Coche si le portail apparaît dos à toi lors du test")]
    public bool flipFacing180 = false;
    public float minDistance = 0.5f;
    public float maxDistance = 4.0f;

    private ARRaycastManager raycastManager;
    private ARPlaneManager planeManager;
    private bool canPlacePortal;
    private bool isPortalPlaced;

    private static readonly List<ARRaycastHit> arHits = new List<ARRaycastHit>();
    private readonly List<RaycastResult> uiResults = new List<RaycastResult>();

    void Awake()
    {
        raycastManager = GetComponent<ARRaycastManager>();
        if (raycastManager == null) raycastManager = FindFirstObjectByType<ARRaycastManager>();

        planeManager = GetComponent<ARPlaneManager>();
        if (planeManager == null) planeManager = FindFirstObjectByType<ARPlaneManager>();

        if (planeManager != null)
            planeManager.requestedDetectionMode = PlaneDetectionMode.Vertical;
    }

    void Start()
    {
        // Détache le portail de Act1_Shooter_Root et le cache au lancement
        if (portalRoot != null)
        {
            portalRoot.SetParent(null, true);
            portalRoot.gameObject.SetActive(false);
        }

        // Si le tutoriel est déjà fermé au démarrage, autorise directement le scan du mur
        canPlacePortal = (uiManager == null || uiManager.panelTutorial == null || !uiManager.panelTutorial.activeInHierarchy);
    }

    /// <summary>
    /// À relier au bouton JOUER de Panel_Tutorial pour fermer l'intro et scanner un mur.
    /// </summary>
    public void BeginWallScan()
    {
        if (uiManager != null && uiManager.panelTutorial != null)
            uiManager.panelTutorial.SetActive(false);

        canPlacePortal = true;
    }

    void Update()
    {
        if (isPortalPlaced || portalRoot == null || raycastManager == null) return;

        // Attend que Panel_Tutorial soit fermé avant d'accepter un appui sur le mur
        if (!canPlacePortal)
        {
            if (uiManager != null && uiManager.panelTutorial != null && !uiManager.panelTutorial.activeInHierarchy)
                canPlacePortal = true;
            else
                return;
        }

        if (!TryGetTapPosition(out Vector2 screenPos)) return;
        if (IsPointerOverUI(screenPos)) return;

        if (raycastManager.Raycast(screenPos, arHits, TrackableType.PlaneWithinPolygon))
        {
            ARRaycastHit hit = arHits[0];

            // Vérifie que la surface touchée est bien un mur vertical
            if (planeManager != null)
            {
                ARPlane plane = planeManager.GetPlane(hit.trackableId);
                if (plane != null && plane.alignment != PlaneAlignment.Vertical)
                    return;
            }

            Camera cam = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
            if (cam != null)
            {
                float dist = Vector3.Distance(cam.transform.position, hit.pose.position);
                if (dist < minDistance || dist > maxDistance) return;
            }

            PlacePortalAndLaunchActivity(hit.pose);
        }
    }

    private void PlacePortalAndLaunchActivity(Pose hitPose)
    {
        isPortalPlaced = true;

        // Normale horizontale sortant du mur vers le joueur
        Vector3 wallNormal = hitPose.up;
        wallNormal.y = 0f;
        if (wallNormal.sqrMagnitude < 0.001f)
            wallNormal = Vector3.forward;
        wallNormal.Normalize();

        // L'ouverture du portail (-Z) fait face au joueur, la profondeur (+Z) entre dans le mur
        Vector3 forwardIntoWall = flipFacing180 ? wallNormal : -wallNormal;

        portalRoot.position = hitPose.position;
        portalRoot.rotation = Quaternion.LookRotation(forwardIntoWall, Vector3.up);
        portalRoot.gameObject.SetActive(true);

        // Cache la grille AR une fois le portail posé
        if (planeManager != null)
        {
            planeManager.enabled = false;
            foreach (ARPlane plane in planeManager.trackables)
            {
                plane.gameObject.SetActive(false);
            }
        }

        // Lance l'activité (HUD + apparition des gobelins)
        if (shooterManager != null)
            shooterManager.StartGame();
    }

    private bool IsPointerOverUI(Vector2 screenPos)
    {
        if (EventSystem.current == null) return false;

        PointerEventData eventData = new PointerEventData(EventSystem.current) { position = screenPos };
        uiResults.Clear();
        EventSystem.current.RaycastAll(eventData, uiResults);

        for (int i = 0; i < uiResults.Count; i++)
        {
            if (uiResults[i].gameObject.GetComponentInParent<UnityEngine.UI.Selectable>() != null)
                return true;
        }
        return false;
    }

    private bool TryGetTapPosition(out Vector2 screenPos)
    {
#if ENABLE_INPUT_SYSTEM
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            screenPos = Touchscreen.current.primaryTouch.position.ReadValue();
            return true;
        }
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            screenPos = Mouse.current.position.ReadValue();
            return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetMouseButtonDown(0))
        {
            screenPos = Input.mousePosition;
            return true;
        }
#endif
        screenPos = Vector2.zero;
        return false;
    }
}