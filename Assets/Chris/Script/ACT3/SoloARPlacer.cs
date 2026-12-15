using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

[RequireComponent(typeof(ARRaycastManager))]
public class SoloARPlacer : MonoBehaviour
{
    public GameObject bombPrefab; // Drag Act3_Bomb_Root prefab here

    private ARRaycastManager raycastManager;
    private ARPlaneManager planeManager;
    private readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();
    private bool isPlaced = false;

    void Awake()
    {
        raycastManager = GetComponent<ARRaycastManager>();
        planeManager = GetComponent<ARPlaneManager>();
    }

    void Update()
    {
        if (isPlaced || bombPrefab == null) return;
        if (Touchscreen.current == null || !Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            return;

        Vector2 touchPos = Touchscreen.current.primaryTouch.position.ReadValue();

        if (raycastManager.Raycast(touchPos, hits, TrackableType.PlaneWithinPolygon))
        {
            Pose hitPose = hits[0].pose;

            // Face the bomb horizontally toward the player
            Quaternion spawnRot = hitPose.rotation;
            if (Camera.main != null)
            {
                Vector3 lookDir = Camera.main.transform.position - hitPose.position;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.001f)
                    spawnRot = Quaternion.LookRotation(lookDir);
            }

            GameObject bomb = Instantiate(bombPrefab, hitPose.position, spawnRot);

            // remonte l'ensemble pour que la piece la plus basse touche le sol
            float bottom = float.MaxValue;
            foreach (MeshRenderer r in bomb.GetComponentsInChildren<MeshRenderer>())
                bottom = Mathf.Min(bottom, r.bounds.min.y);

            if (bottom < float.MaxValue)
                bomb.transform.position += Vector3.up * (hitPose.position.y - bottom);

            isPlaced = true;

            // Hide detected planes so they don't clutter the scene or block visuals
            if (planeManager != null)
            {
                foreach (ARPlane plane in planeManager.trackables)
                    plane.gameObject.SetActive(false);

                planeManager.enabled = false;
            }

            enabled = false;
        }
    }
}