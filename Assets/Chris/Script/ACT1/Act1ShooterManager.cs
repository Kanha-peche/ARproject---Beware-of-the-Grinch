using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class Act1ShooterManager : MonoBehaviour
{
    [Header("UI Reference")]
    public Act1UI uiManager;

    [Header("Goblin Spawning")]
    public GameObject goblinPrefab;
    public Transform portalRoot; // Center of the 1.5m x 1.2m portal box
    public float spawnIntervalMin = 1.2f;
    public float spawnIntervalMax = 2.2f;

    [Header("Lane Configurations (Local Coordinates)")]
    public float topLaneY = 0.25f;
    public float topLaneZ = 0.35f;
    public float bottomLaneY = -0.32f;
    public float bottomLaneZ = 0.22f;
    public float spawnXDistance = 0.85f; // Just outside the 1.5m window edge (0.75m)

    [Header("Speed Settings")]
    public float minSpeed = 0.45f;
    public float maxSpeed = 0.75f;

    [Header("Game Rules & Aiming")]
    public int targetHits = 5;
    public Camera arCamera;
    [Tooltip("Unchecked = tap directly on the goblin. Checked = shoot from the center crosshair.")]
    public bool shootFromCenterCrosshair = false;
    public LayerMask targetLayer = ~0;

    [Header("Play Mode Testing")]
    public bool autoStartForTesting = true; // Uncheck once Act1_Panel Play button is wired

    private int currentHits;
    private bool gamePlaying;
    private float nextSpawnTime;
    private readonly List<Act1GoblinTarget> activeGoblins = new List<Act1GoblinTarget>();

    void Start()
    {
        if (arCamera == null) arCamera = Camera.main;
        currentHits = 0;
        gamePlaying = false;

        if (autoStartForTesting)
        {
            StartGame();
            return;
        }

        if (uiManager != null)
        {
            uiManager.ShowTutorial();
            uiManager.UpdateScore(0, targetHits);
        }
    }

    public void StartGame()
    {
        ClearActiveGoblins();
        currentHits = 0;
        gamePlaying = true;
        nextSpawnTime = Time.time + 0.6f;

        if (uiManager != null)
        {
            uiManager.ShowGameplay();
            uiManager.UpdateScore(0, targetHits);
        }
    }

    void Update()
    {
        if (!gamePlaying) return;

        if (Time.time >= nextSpawnTime)
        {
            SpawnGoblin();
            nextSpawnTime = Time.time + Random.Range(spawnIntervalMin, spawnIntervalMax);
        }

        if (TryGetShotScreenPosition(out Vector2 screenPos))
        {
            ProcessShot(screenPos);
        }
    }

    private void SpawnGoblin()
    {
        if (goblinPrefab == null || portalRoot == null) return;

        bool isTopLane = Random.value > 0.5f;
        float y = isTopLane ? topLaneY : bottomLaneY;
        float z = isTopLane ? topLaneZ : bottomLaneZ;

        // Top lane: Left to Right | Bottom lane: Right to Left
        float startX = isTopLane ? -spawnXDistance : spawnXDistance;
        float endX = isTopLane ? spawnXDistance : -spawnXDistance;
        Vector3 localStartPos = new Vector3(startX, y, z);

        GameObject goblinGO = Instantiate(goblinPrefab, portalRoot);
        goblinGO.transform.localPosition = localStartPos;
        goblinGO.transform.localRotation = Quaternion.identity;

        Act1GoblinTarget goblin = goblinGO.GetComponent<Act1GoblinTarget>();
        if (goblin != null)
        {
            float speed = Random.Range(minSpeed, maxSpeed);
            goblin.SetupForLane(localStartPos, speed, isTopLane, endX);
            activeGoblins.Add(goblin);
        }
    }

    private void ProcessShot(Vector2 screenPos)
    {
        if (arCamera == null) arCamera = Camera.main;
        if (arCamera == null) return;

        Ray ray = shootFromCenterCrosshair
            ? arCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f))
            : arCamera.ScreenPointToRay(screenPos);

        if (Physics.Raycast(ray, out RaycastHit hit, 25f, targetLayer))
        {
            Act1GoblinTarget goblin = hit.collider.GetComponentInParent<Act1GoblinTarget>();
            if (goblin != null && goblin.TryShoot())
            {
                activeGoblins.Remove(goblin);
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
        ClearActiveGoblins();

        if (victory && uiManager != null)
        {
            uiManager.ShowVictory();
        }
    }

    private void ClearActiveGoblins()
    {
        foreach (Act1GoblinTarget goblin in activeGoblins)
        {
            if (goblin != null) Destroy(goblin.gameObject);
        }
        activeGoblins.Clear();
    }

    private bool TryGetShotScreenPosition(out Vector2 screenPos)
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