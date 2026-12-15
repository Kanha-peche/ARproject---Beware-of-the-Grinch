using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Act1ShooterManager : MonoBehaviour
{
    [Header("UI Reference")]
    public Act1UI uiManager;

    [Header("Alien Spawning")]
    public GameObject alienPrefab;
    public Transform portalRoot; // Center of the 1.5m x 1.2m portal box
    public float spawnIntervalMin = 1.2f;
    public float spawnIntervalMax = 2.2f;

    [Header("Lane Configurations (Local Coordinates)")]
    [Tooltip("Y-height, Z-depth, start X, end X, move direction")]
    public float topLaneY = 0.25f;
    public float topLaneZ = 0.35f;
    public float bottomLaneY = -0.32f;
    public float bottomLaneZ = 0.22f;
    public float spawnXDistance = 0.85f; // Just beyond 1.5m window edge (0.75m)

    [Header("Speed Settings")]
    public float minSpeed = 0.45f;
    public float maxSpeed = 0.75f;

    [Header("Game Rules")]
    public int targetHits = 5;
    public Camera arCamera;
    public LayerMask alienLayer;

    private int currentHits;
    private bool gamePlaying;
    private float nextSpawnTime;
    private List<Act1AlienMover> activeAliens = new List<Act1AlienMover>();

    void Start()
    {
        if (arCamera == null) arCamera = Camera.main;
        currentHits = 0;
        gamePlaying = false;

        if (uiManager != null)
        {
            uiManager.ShowTutorial();
            uiManager.UpdateScore(0, targetHits);
        }
    }

    public void StartGame()
    {
        currentHits = 0;
        gamePlaying = true;
        activeAliens.Clear();
        nextSpawnTime = Time.time + 1f;

        if (uiManager != null)
        {
            uiManager.ShowGameplay();
            uiManager.UpdateScore(0, targetHits);
        }
    }

    void Update()
    {
        if (!gamePlaying) return;

        // Handle Spawning
        if (Time.time >= nextSpawnTime)
        {
            SpawnAlien();
            nextSpawnTime = Time.time + Random.Range(spawnIntervalMin, spawnIntervalMax);
        }

        // Handle Shooting (Touch or Mouse click)
        if (Input.GetMouseButtonDown(0))
        {
            ProcessShot();
        }
    }

    private void SpawnAlien()
    {
        if (alienPrefab == null || portalRoot == null) return;

        bool isTopLane = Random.value > 0.5f;
        float y = isTopLane ? topLaneY : bottomLaneY;
        float z = isTopLane ? topLaneZ : bottomLaneZ;

        // Top goes Left -> Right; Bottom goes Right -> Left
        float startX = isTopLane ? -spawnXDistance : spawnXDistance;
        float endX = isTopLane ? spawnXDistance : -spawnXDistance;
        Vector3 moveDir = isTopLane ? Vector3.right : Vector3.left;

        Vector3 localStartPos = new Vector3(startX, y, z);
        GameObject alienGO = Instantiate(alienPrefab, portalRoot);
        alienGO.transform.localPosition = localStartPos;
        alienGO.transform.localRotation = Quaternion.LookRotation(portalRoot.TransformDirection(moveDir));

        Act1AlienMover mover = alienGO.GetComponent<Act1AlienMover>();
        if (mover != null)
        {
            float speed = Random.Range(minSpeed, maxSpeed);
            mover.Setup(localStartPos, speed, moveDir, endX);
            activeAliens.Add(mover);
        }
    }

    private void ProcessShot()
    {
        // Raycast straight from screen center (or touch point) through targeting crosshair
        Ray ray = arCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, 15f, alienLayer))
        {
            Act1AlienMover alien = hit.collider.GetComponentInParent<Act1AlienMover>();
            if (alien != null)
            {
                alien.OnShot();
                activeAliens.Remove(alien);

                currentHits++;
                if (uiManager != null)
                {
                    uiManager.UpdateScore(currentHits, targetHits);
                    uiManager.PlayPlusOnePopup();
                }

                if (currentHits >= targetHits)
                {
                    EndGame(victory: true);
                }
            }
        }
    }

    private void EndGame(bool victory)
    {
        gamePlaying = false;

        // Clear remaining aliens
        foreach (var alien in activeAliens)
        {
            if (alien != null) Destroy(alien.gameObject);
        }
        activeAliens.Clear();

        if (victory && uiManager != null)
        {
            uiManager.ShowVictory();
        }
    }
}