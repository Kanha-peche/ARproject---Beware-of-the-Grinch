using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class Act1ShooterManager : MonoBehaviour
{
    [Header("UI References")]
    public Act1UI uiManager;
    [Tooltip("Optional override if you don't use Act1UI's separate Red/Gold text fields.")]
    public TMP_Text scoreDisplay;

    [Header("Goblin Prefabs")]
    public GameObject redThiefPrefab;
    public GameObject innocentPrefab;
    public GameObject goldenThiefPrefab;
    public Transform portalRoot;

    [Header("Spawn Odds & Timing")]
    [Range(0f, 1f)] public float spawnChanceInnocent = 0.25f;
    [Range(0f, 1f)] public float spawnChanceGolden = 0.15f;
    public float spawnIntervalMin = 1.0f;
    public float spawnIntervalMax = 1.9f;

    [Header("Lane Configurations (Local Coordinates)")]
    public float topLaneY = 0.25f;
    public float topLaneZ = 0.35f;
    public float bottomLaneY = -0.32f;
    public float bottomLaneZ = 0.22f;
    public float spawnXDistance = 0.90f;

    [Header("Speed Settings")]
    public float minSpeed = 0.45f;
    public float maxSpeed = 0.75f;
    public float goldenSpeedMultiplier = 1.30f;

    [Header("Win & Lose Rules")]
    public int targetRedGifts = 5;
    public int targetGoldGifts = 1;
    public int maxHearts = 3;
    [Tooltip("Brief pause before showing Victory/Game Over so the last hit animation plays out.")]
    public float endScreenDelay = 0.45f;

    [Header("3-Snowball Ammo System (Anti-Spam)")]
    public int maxAmmo = 3;
    [Tooltip("Seconds required to recharge 1 snowball slot.")]
    public float ammoRechargeSeconds = 0.85f;

    [Header("Aiming & Raycast")]
    public Camera arCamera;
    [Tooltip("Unchecked = shoot where your finger taps. Checked = shoot from screen center crosshair.")]
    public bool shootFromCenterCrosshair = false;
    public LayerMask targetLayer = ~0;

    [Header("Play Mode Testing")]
    [Tooltip("Starts spawning immediately on Play. Uncheck once Panel_Tutorial's JOUER button is wired.")]
    public bool autoStartForTesting = false;

    [Header("Gameplay Events (Audio / Extra VFX)")]
    public UnityEvent onShotFired;
    public UnityEvent onOutOfAmmo;
    public UnityEvent onRedCaught;
    public UnityEvent onGoldenCaught;
    public UnityEvent onInnocentHit;
    public UnityEvent onGoblinDodged;
    public UnityEvent onGameOver;
    public UnityEvent onVictory;

    private int redCollected;
    private int goldCollected;
    private int currentHearts;
    private float currentAmmo;

    private bool gamePlaying;
    private float nextSpawnTime;
    private Coroutine endScreenCoroutine;
    private readonly List<Act1GoblinTarget> activeGoblins = new List<Act1GoblinTarget>();
    private readonly List<RaycastResult> uiRaycastResults = new List<RaycastResult>();

    void Start()
    {
        if (arCamera == null) arCamera = Camera.main;
        ResetGameCounters();
        gamePlaying = false;
        RefreshAllUI();

        if (autoStartForTesting)
        {
            StartGame();
            return;
        }

        if (uiManager != null)
            uiManager.ShowTutorial();
    }

    public void StartGame()
    {
        if (endScreenCoroutine != null)
        {
            StopCoroutine(endScreenCoroutine);
            endScreenCoroutine = null;
        }

        ClearActiveGoblins();
        ResetGameCounters();
        gamePlaying = true;
        nextSpawnTime = Time.time + 0.5f;

        if (uiManager != null)
            uiManager.ShowGameplay();

        RefreshAllUI();
    }

    void Update()
    {
        if (!gamePlaying) return;

        // 1. Recharge snowballs continuously (slot by slot)
        if (currentAmmo < maxAmmo)
        {
            float rechargeRate = 1f / Mathf.Max(0.1f, ammoRechargeSeconds);
            currentAmmo = Mathf.Min(maxAmmo, currentAmmo + Time.deltaTime * rechargeRate);

            if (uiManager != null)
                uiManager.UpdateAmmo(currentAmmo, maxAmmo);
        }

        // 2. Spawn goblins
        if (Time.time >= nextSpawnTime)
        {
            SpawnGoblin();
            nextSpawnTime = Time.time + Random.Range(spawnIntervalMin, spawnIntervalMax);
        }

        // 3. Handle tap / click shooting
        if (TryGetShotScreenPosition(out Vector2 screenPos))
        {
            // Ignore clicks on real UI buttons (like ACCÈS STAFF)
            if (IsPointerOverBlockingUI(screenPos))
                return;

            ProcessShot(screenPos);
        }
    }

    private void SpawnGoblin()
    {
        if (portalRoot == null) return;

        activeGoblins.RemoveAll(g => g == null);

        GameObject chosenPrefab = ChoosePrefabToSpawn();
        if (chosenPrefab == null) return;

        bool isTopLane = Random.value > 0.5f;
        float y = isTopLane ? topLaneY : bottomLaneY;
        float z = isTopLane ? topLaneZ : bottomLaneZ;

        // Top lane: Left -> Right | Bottom lane: Right -> Left
        float startX = isTopLane ? -spawnXDistance : spawnXDistance;
        float endX = isTopLane ? spawnXDistance : -spawnXDistance;
        Vector3 localStartPos = new Vector3(startX, y, z);

        GameObject goblinGO = Instantiate(chosenPrefab, portalRoot);
        goblinGO.transform.localPosition = localStartPos;
        goblinGO.transform.localRotation = Quaternion.identity;

        Act1GoblinTarget goblin = goblinGO.GetComponent<Act1GoblinTarget>();
        if (goblin != null)
        {
            float speed = Random.Range(minSpeed, maxSpeed);
            if (goblin.goblinType == Act1GoblinTarget.GoblinType.GoldenThief)
                speed *= goldenSpeedMultiplier;

            goblin.SetupForLane(localStartPos, speed, isTopLane, endX);
            activeGoblins.Add(goblin);
        }
    }

    private GameObject ChoosePrefabToSpawn()
    {
        bool needGold = goldCollected < targetGoldGifts && goldenThiefPrefab != null;
        bool goldenAlreadyOnScreen = activeGoblins.Exists(
            g => g != null && g.goblinType == Act1GoblinTarget.GoblinType.GoldenThief);

        // Once red gifts are done, boost Golden Thief odds so the player isn't stuck waiting
        float effectiveGoldChance = (redCollected >= targetRedGifts)
            ? Mathf.Max(spawnChanceGolden, 0.45f)
            : spawnChanceGolden;

        float roll = Random.value;

        if (needGold && !goldenAlreadyOnScreen && roll < effectiveGoldChance)
            return goldenThiefPrefab;

        if (innocentPrefab != null && roll < (effectiveGoldChance + spawnChanceInnocent))
            return innocentPrefab;

        return redThiefPrefab;
    }

    private void ProcessShot(Vector2 screenPos)
    {
        // Check snowball ammo first (anti-spam)
        if (currentAmmo < 1f)
        {
            onOutOfAmmo?.Invoke();
            if (uiManager != null)
                uiManager.PlayEmptyAmmoFeedback();
            return;
        }

        // Spend 1 snowball
        currentAmmo = Mathf.Max(0f, currentAmmo - 1f);
        onShotFired?.Invoke();

        if (uiManager != null)
        {
            uiManager.UpdateAmmo(currentAmmo, maxAmmo);
            uiManager.ShowTapCrosshair(screenPos, shootFromCenterCrosshair);
        }

        if (arCamera == null) arCamera = Camera.main;
        if (arCamera == null) return;

        Ray ray = shootFromCenterCrosshair
            ? arCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f))
            : arCamera.ScreenPointToRay(screenPos);

        if (Physics.Raycast(ray, out RaycastHit hit, 25f, targetLayer))
        {
            Act1GoblinTarget goblin = hit.collider.GetComponentInParent<Act1GoblinTarget>();
            if (goblin == null) return;

            if (goblin.TryShoot())
            {
                activeGoblins.Remove(goblin);
                HandleCapture(goblin, screenPos);
            }
            else
            {
                onGoblinDodged?.Invoke();
            }
        }
    }

    private void HandleCapture(Act1GoblinTarget goblin, Vector2 screenPos)
    {
        switch (goblin.goblinType)
        {
            case Act1GoblinTarget.GoblinType.RedThief:
                redCollected = Mathf.Clamp(redCollected + 1, 0, targetRedGifts);
                onRedCaught?.Invoke();
                if (uiManager != null)
                {
                    uiManager.PlayHitBurst(screenPos);
                    uiManager.PlayPlusOnePopup(screenPos);
                }
                break;

            case Act1GoblinTarget.GoblinType.GoldenThief:
                goldCollected = Mathf.Clamp(goldCollected + 1, 0, targetGoldGifts);
                onGoldenCaught?.Invoke();
                if (uiManager != null)
                {
                    uiManager.PlayHitBurst(screenPos);
                    uiManager.PlayPlusOnePopup(screenPos);
                }
                break;

            case Act1GoblinTarget.GoblinType.Innocent:
                currentHearts = Mathf.Max(0, currentHearts - 1);
                onInnocentHit?.Invoke();
                if (uiManager != null)
                {
                    uiManager.UpdateHearts(currentHearts, maxHearts);
                    uiManager.PlayMinusHeartFeedback(screenPos);
                }
                break;
        }

        RefreshObjectivesUI();

        // Check lose condition first
        if (currentHearts <= 0)
        {
            TriggerEndGame(victory: false);
            return;
        }

        // Check win condition
        if (redCollected >= targetRedGifts && goldCollected >= targetGoldGifts)
        {
            TriggerEndGame(victory: true);
        }
    }

    private void RefreshAllUI()
    {
        RefreshObjectivesUI();

        if (uiManager != null)
        {
            uiManager.UpdateHearts(currentHearts, maxHearts);
            uiManager.UpdateAmmo(currentAmmo, maxAmmo);
        }
    }

    private void RefreshObjectivesUI()
    {
        if (uiManager != null)
            uiManager.UpdateObjectives(redCollected, targetRedGifts, goldCollected, targetGoldGifts);

        if (scoreDisplay != null)
            scoreDisplay.text = $"CADEAUX : {redCollected}/{targetRedGifts}  |  OR : {goldCollected}/{targetGoldGifts}";
    }

    private void ResetGameCounters()
    {
        redCollected = 0;
        goldCollected = 0;
        currentHearts = maxHearts;
        currentAmmo = maxAmmo;
    }

    private void TriggerEndGame(bool victory)
    {
        gamePlaying = false;
        if (endScreenCoroutine != null) StopCoroutine(endScreenCoroutine);
        endScreenCoroutine = StartCoroutine(EndGameRoutine(victory));
    }

    private IEnumerator EndGameRoutine(bool victory)
    {
        yield return new WaitForSeconds(endScreenDelay);
        ClearActiveGoblins();

        if (victory)
        {
            onVictory?.Invoke();
            if (uiManager != null)
                uiManager.ShowVictory(currentHearts, maxHearts);
        }
        else
        {
            onGameOver?.Invoke();
            if (uiManager != null)
                uiManager.ShowGameOver();
        }

        endScreenCoroutine = null;
    }

    private void ClearActiveGoblins()
    {
        foreach (Act1GoblinTarget goblin in activeGoblins)
        {
            if (goblin != null) Destroy(goblin.gameObject);
        }
        activeGoblins.Clear();
    }

    private bool IsPointerOverBlockingUI(Vector2 screenPos)
    {
        if (EventSystem.current == null) return false;

        PointerEventData eventData = new PointerEventData(EventSystem.current)
        {
            position = screenPos
        };

        uiRaycastResults.Clear();
        EventSystem.current.RaycastAll(eventData, uiRaycastResults);

        // Only block shooting if the player tapped an interactive UI element (like ACCÈS STAFF)
        for (int i = 0; i < uiRaycastResults.Count; i++)
        {
            if (uiRaycastResults[i].gameObject.GetComponentInParent<UnityEngine.UI.Selectable>() != null)
                return true;
        }

        return false;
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