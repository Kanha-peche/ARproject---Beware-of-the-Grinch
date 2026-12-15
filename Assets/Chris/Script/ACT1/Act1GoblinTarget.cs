using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(SpriteRenderer))]
public class Act1GoblinTarget : MonoBehaviour
{
    [Header("Sprites (Assign All 7 Slices)")]
    public Sprite[] runFrames;          // Size 4: Top row left-to-right
    public Sprite dodgeSquishSprite;    // Bottom-left pancake pose
    public Sprite dodgeLongLegsSprite;  // Bottom-center stilt legs pose
    public Sprite hitDizzySprite;       // Bottom-right startled pose

    [Header("Run Animation & Movement")]
    public float runFps = 10f;
    public float moveSpeed = 0.65f;
    public bool movingRight = true;
    [Tooltip("Keep facing the AR camera horizontally once inside the 3D wall box.")]
    public bool billboardY = false;

    [Header("Click Reaction Odds")]
    [Range(0f, 1f)]
    [Tooltip("0.6 = 60% chance to dodge on click, 40% chance to get caught immediately.")]
    public float dodgeChance = 0.6f;
    [Tooltip("Caps consecutive dodges so a goblin never feels unkillable (1 = second click always catches).")]
    public int maxDodgesPerGoblin = 1;
    public float dodgeDuration = 0.55f;
    [Tooltip("Cheeky speed multiplier after pulling off a dodge.")]
    public float postDodgeSpeedBoost = 1.25f;

    [Header("Caught Animation & Effects")]
    public float hitPopDuration = 0.45f;
    public float hitHopHeight = 0.18f;
    public ParticleSystem caughtParticles;

    [Header("Standalone Test Mode (Turn OFF When Spawned by Manager)")]
    public bool standaloneTestMode = true;
    public float testPatrolHalfWidth = 1.5f;
    public float testRespawnDelay = 1.0f;

    [Header("Events (For Manager / UI / Audio Later)")]
    public UnityEvent onDodged;
    public UnityEvent onCaught;

    public event Action<Act1GoblinTarget> Caught;

    private SpriteRenderer sr;
    private Collider targetCollider;
    private Vector3 baseScale;
    private Vector3 testOriginLocalPos;

    private int currentRunFrame;
    private float animTimer;
    private int dodgesUsed;
    private float currentSpeed;
    private float destroyBoundaryX;
    private bool useDestroyBoundary;

    private enum State { Running, Dodging, Caught }
    private State state = State.Running;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        targetCollider = GetComponent<Collider>();
        baseScale = transform.localScale;
        testOriginLocalPos = transform.localPosition;
        currentSpeed = moveSpeed;

        ApplyFacing();
        if (runFrames != null && runFrames.Length > 0)
            sr.sprite = runFrames[0];
    }

    /// <summary>
    /// Called later by the Act 1 Spawner to launch a goblin across a lane.
    /// </summary>
    public void SetupForLane(Vector3 localStartPos, float speed, bool runRight, float endLocalX)
    {
        standaloneTestMode = false;
        useDestroyBoundary = true;
        destroyBoundaryX = endLocalX;

        transform.localPosition = localStartPos;
        moveSpeed = speed;
        currentSpeed = speed;
        movingRight = runRight;
        dodgesUsed = 0;
        state = State.Running;

        if (targetCollider != null) targetCollider.enabled = true;
        sr.enabled = true;
        sr.color = Color.white;
        transform.localScale = baseScale;
        ApplyFacing();
    }

    void Update()
    {
        if (billboardY && Camera.main != null)
        {
            Vector3 lookPos = Camera.main.transform.position;
            lookPos.y = transform.position.y;
            transform.LookAt(lookPos);
            transform.Rotate(0f, 180f, 0f);
        }

        // Direct click detection while testing the goblin by itself
        if (standaloneTestMode && state == State.Running && TryGetClickScreenPosition(out Vector2 screenPos))
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                Ray ray = cam.ScreenPointToRay(screenPos);
                if (Physics.Raycast(ray, out RaycastHit hit, 100f) && hit.collider.transform.IsChildOf(transform))
                {
                    TryShoot();
                }
            }
        }

        if (state != State.Running)
            return;

        UpdateRunAnimation();
        UpdateMovement();
    }

    /// <summary>
    /// Call this whenever the player clicks/shoots this goblin.
    /// Returns true if caught, false if it dodged or was already mid-reaction.
    /// </summary>
    public bool TryShoot()
    {
        if (state != State.Running)
            return false;

        bool canDodge = dodgesUsed < maxDodgesPerGoblin
                        && (dodgeSquishSprite != null || dodgeLongLegsSprite != null);

        if (canDodge && UnityEngine.Random.value < dodgeChance)
        {
            dodgesUsed++;
            StartCoroutine(DodgeRoutine());
            return false;
        }

        StartCoroutine(CaughtRoutine());
        return true;
    }

    private void UpdateRunAnimation()
    {
        if (runFrames == null || runFrames.Length == 0) return;

        animTimer += Time.deltaTime;
        float frameTime = 1f / Mathf.Max(1f, runFps);

        if (animTimer >= frameTime)
        {
            animTimer -= frameTime;
            currentRunFrame = (currentRunFrame + 1) % runFrames.Length;
            sr.sprite = runFrames[currentRunFrame];
        }
    }

    private void UpdateMovement()
    {
        float dirX = movingRight ? 1f : -1f;
        transform.localPosition += Vector3.right * (dirX * currentSpeed * Time.deltaTime);

        if (standaloneTestMode)
        {
            float offset = transform.localPosition.x - testOriginLocalPos.x;
            if (movingRight && offset >= testPatrolHalfWidth)
            {
                movingRight = false;
                ApplyFacing();
            }
            else if (!movingRight && offset <= -testPatrolHalfWidth)
            {
                movingRight = true;
                ApplyFacing();
            }
        }
        else if (useDestroyBoundary)
        {
            bool pastEdge = movingRight
                ? transform.localPosition.x >= destroyBoundaryX
                : transform.localPosition.x <= destroyBoundaryX;

            if (pastEdge)
                Destroy(gameObject);
        }
    }

    private IEnumerator DodgeRoutine()
    {
        state = State.Dodging;
        onDodged?.Invoke();

        // Pick 50/50 between Goomba Squish and Long Legs
        bool useSquish;
        if (dodgeSquishSprite != null && dodgeLongLegsSprite != null)
            useSquish = UnityEngine.Random.value < 0.5f;
        else
            useSquish = dodgeSquishSprite != null;

        sr.sprite = useSquish ? dodgeSquishSprite : dodgeLongLegsSprite;
        Debug.Log(useSquish ? "[Goblin] Dodged with GOOMBA SQUISH!" : "[Goblin] Dodged with LONG LEGS!");

        // Quick cartoon snap-in squash/stretch
        Vector3 popScale = useSquish
            ? new Vector3(baseScale.x * 1.18f, baseScale.y * 0.85f, baseScale.z)
            : new Vector3(baseScale.x * 0.9f, baseScale.y * 1.15f, baseScale.z);

        float elapsed = 0f;
        float snapTime = 0.1f;

        while (elapsed < snapTime)
        {
            elapsed += Time.deltaTime;
            transform.localScale = Vector3.Lerp(popScale, baseScale, elapsed / snapTime);
            yield return null;
        }
        transform.localScale = baseScale;

        // Hold the funny dodge pose briefly so the player sees it
        yield return new WaitForSeconds(Mathf.Max(0.1f, dodgeDuration - snapTime));

        // Resume running slightly faster
        currentSpeed *= postDodgeSpeedBoost;
        state = State.Running;
        if (runFrames != null && runFrames.Length > 0)
            sr.sprite = runFrames[currentRunFrame];
    }

    private IEnumerator CaughtRoutine()
    {
        state = State.Caught;
        if (targetCollider != null) targetCollider.enabled = false;

        if (hitDizzySprite != null)
            sr.sprite = hitDizzySprite;

        Debug.Log("[Goblin] CAUGHT!");
        onCaught?.Invoke();
        Caught?.Invoke(this);

        if (caughtParticles != null)
            caughtParticles.Play(true);

        Vector3 startPos = transform.localPosition;
        float elapsed = 0f;

        // Startled hop + wobble + fade out
        while (elapsed < hitPopDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / hitPopDuration);

            float arcY = Mathf.Sin(t * Mathf.PI) * hitHopHeight;
            float wobbleZ = Mathf.Sin(t * 40f) * 10f * (1f - t);

            transform.localPosition = startPos + Vector3.up * arcY;
            transform.localRotation = Quaternion.Euler(0f, 0f, wobbleZ);
            sr.color = new Color(1f, 1f, 1f, 1f - t);
            yield return null;
        }

        transform.localRotation = Quaternion.identity;

        if (standaloneTestMode)
        {
            sr.enabled = false;
            yield return new WaitForSeconds(testRespawnDelay);
            ResetForStandaloneTest();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void ResetForStandaloneTest()
    {
        transform.localPosition = testOriginLocalPos;
        transform.localRotation = Quaternion.identity;
        transform.localScale = baseScale;
        currentSpeed = moveSpeed;
        dodgesUsed = 0;
        sr.color = Color.white;
        sr.enabled = true;
        if (targetCollider != null) targetCollider.enabled = true;

        state = State.Running;
        if (runFrames != null && runFrames.Length > 0)
            sr.sprite = runFrames[0];
    }

    private void ApplyFacing()
    {
        if (sr != null)
            sr.flipX = !movingRight;
    }

    private bool TryGetClickScreenPosition(out Vector2 screenPos)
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