using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class BagAnchor : MonoBehaviour // le nom doit etre identique au nom du fichier
{
    [Header("Références")]
    public GameObject bagTargetGroupPrefab;
    public GiftThrower giftThrower;
    public GiftTossUI ui; // menus de activite 2

    [Header("Zone autorisée")]
    public float minPlaneArea = 0.05f;
    public float minDistance = 0.4f;
    public float maxDistance = 2.5f;
    public bool autoPlaceWhenInRange = false;

    private ARRaycastManager raycastManager;
    private ARPlaneManager planeManager;
    private GameObject spawnedBag;
    private static readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();

    void Awake()
    {
        raycastManager = GetComponent<ARRaycastManager>();
        planeManager = GetComponent<ARPlaneManager>();

        Debug.Log("[BagAnchor] Script actif sur " + gameObject.name);
        if (raycastManager == null) Debug.LogError("[BagAnchor] Pas de ARRaycastManager sur cet objet (mets le script sur XR Origin)");
        if (bagTargetGroupPrefab == null) Debug.LogError("[BagAnchor] Prefab du sac non assigné");
        if (giftThrower == null) Debug.LogError("[BagAnchor] GiftThrower non assigné");
    }

    void Update()
    {
        if (spawnedBag != null || raycastManager == null) return;

        Camera cam = Camera.main;
        if (cam == null)
        {
            Refus("aucune caméra avec le tag MainCamera");
            return;
        }

        Vector2 screenPoint;
        if (autoPlaceWhenInRange)
        {
            screenPoint = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        }
        else
        {
            if (Pointer.current == null || !Pointer.current.press.wasPressedThisFrame) return;
            screenPoint = Pointer.current.position.ReadValue();
            if (UITouch.IsOverButton(screenPoint)) return; // appui sur un bouton
            Debug.Log("[BagAnchor] Appui détecté " + screenPoint);
        }

        if (!raycastManager.Raycast(screenPoint, hits, TrackableType.PlaneWithinPolygon))
        {
            Refus("aucune surface détectée sous le doigt");
            return;
        }

        ARRaycastHit hit = hits[0];
        float distance = Vector3.Distance(cam.transform.position, hit.pose.position);
        if (distance < minDistance || distance > maxDistance)
        {
            Refus("distance hors limites : " + distance.ToString("F2") + " m");
            return;
        }

        ARPlane plane = planeManager != null ? planeManager.GetPlane(hit.trackableId) : null;
        if (plane != null)
        {
            if (plane.alignment != PlaneAlignment.HorizontalUp)
            {
                Refus("la surface n'est pas horizontale");
                return;
            }
            float area = plane.size.x * plane.size.y;
            if (area < minPlaneArea)
            {
                Refus("surface trop petite : " + area.ToString("F3") + " m2");
                return;
            }
        }

        StartActivityAt(hit.pose, cam.transform.position);
    }

    private void Refus(string raison)
    {
        // pas de message en mode auto, sinon il s'affiche a chaque image
        if (!autoPlaceWhenInRange) Debug.Log("[BagAnchor] Refus : " + raison);
    }

    private void StartActivityAt(Pose hitPose, Vector3 cameraPosition)
    {
        if (bagTargetGroupPrefab == null) return;

        Vector3 lookDirection = cameraPosition - hitPose.position;
        lookDirection.y = 0f;
        Quaternion rotation = lookDirection != Vector3.zero
            ? Quaternion.LookRotation(lookDirection)
            : hitPose.rotation;

        spawnedBag = Instantiate(bagTargetGroupPrefab, hitPose.position, rotation);
        Debug.Log("[BagAnchor] Sac placé à " + hitPose.position);

        if (planeManager != null)
        {
            planeManager.enabled = false;
            foreach (var plane in planeManager.trackables)
            {
                plane.gameObject.SetActive(false);
            }
        }

        if (ui != null)
        {
            ui.ShowTutorial(); // la partie demarre quand le joueur clique sur JOUER
        }
        else if (giftThrower != null)
        {
            giftThrower.Invoke(nameof(GiftThrower.SpawnGift), 0.1f);
        }
    }
}
