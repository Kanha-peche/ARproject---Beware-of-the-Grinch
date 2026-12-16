using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(SpriteRenderer))]
public class Act1GoblinTarget : MonoBehaviour
{
    public enum GoblinType { RedThief, Innocent, GoldenThief }

    [Header("Goblin Identity")]
    public GoblinType goblinType = GoblinType.RedThief;

    [Header("Sprites (Assign All Slices)")]
    public Sprite[] runFrames;      // 4 run frames
    public Sprite[] dodgeSprites;   // Red = 2 poses | Golden = 6-8 poses | Innocent = 0
    public Sprite hitDizzySprite;   // Caught / dizzy / crying sprite

    [Header("Run Animation & Movement")]
    public float runFps = 10f;
    public float moveSpeed = 0.65f;
    public bool movingRight = true;
    [Tooltip("Keep facing the AR camera horizontally inside the 3D wall box.")]
    public bool billboardY = false;

    [Header("Dodge Settings")]
    [Range(0f, 1f)]
    [Tooltip("0.6 for Red Thief, 0.88-0.90 for Golden Thief, 0 for Innocent.")]
    public float dodgeChance = 0.6f;
    [Tooltip("1 for Red Thief, 3-4 for Golden Thief.")]
    public int maxDodgesPerGoblin = 1;
    public float dodgeDuration = 0.50f;
    [Tooltip("Speed multiplier applied after each dodge (use ~1.25 for Red, ~1.12 for Golden).")]
    public float postDodgeSpeedBoost = 1.25f;

    [Header("Caught Animation & Effects")]
    public float hitPopDuration = 0.45f;
    public float hitHopHeight = 0.18f;
    public ParticleSystem caughtParticles;

    [Header("Events")]
    public UnityEvent onDodged;
    public UnityEvent onCaught;

    public event Action<Act1GoblinTarget, bool> HitResult; // (target, wasCaught)

    private SpriteRenderer sr;
    private Collider targetCollider;
    private Vector3 baseScale;

    private int currentRunFrame;
    private float animTimer;
    private int dodgesUsed;
    private int lastDodgeIndex = -1;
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
        currentSpeed = moveSpeed;

        ApplyFacing();
        if (runFrames != null && runFrames.Length > 0)
            sr.sprite = runFrames[0];
    }

    public void SetupForLane(Vector3 localStartPos, float speed, bool runRight, float endLocalX)
    {
        useDestroyBoundary = true;
        destroyBoundaryX = endLocalX;

        transform.localPosition = localStartPos;
        transform.localRotation = Quaternion.identity;
        transform.localScale = baseScale;

        moveSpeed = speed;
        currentSpeed = speed;
        movingRight = runRight;
        dodgesUsed = 0;
        lastDodgeIndex = -1;
        state = State.Running;

        if (targetCollider != null) targetCollider.enabled = true;
        sr.enabled = true;
        sr.color = Color.white;
        ApplyFacing();

        if (runFrames != null && runFrames.Length > 0)
            sr.sprite = runFrames[0];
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

        if (state != State.Running)
            return;

        UpdateRunAnimation();
        UpdateMovement();
    }

    /// <summary>
    /// Returns true if the goblin was caught/hit, false if it dodged or was busy.
    /// </summary>
    public bool TryShoot()
    {
        if (state != State.Running)
            return false;

        // Innocents never dodge—they get hit immediately and penalize the player
        if (goblinType == GoblinType.Innocent)
        {
            StartCoroutine(CaughtRoutine());
            HitResult?.Invoke(this, true);
            return true;
        }

        bool canDodge = dodgesUsed < maxDodgesPerGoblin
                        && dodgeSprites != null
                        && dodgeSprites.Length > 0;

        if (canDodge && UnityEngine.Random.value < dodgeChance)
        {
            dodgesUsed++;
            StartCoroutine(DodgeRoutine());
            HitResult?.Invoke(this, false);
            return false;
        }

        StartCoroutine(CaughtRoutine());
        HitResult?.Invoke(this, true);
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

        if (useDestroyBoundary)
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

        // Pick a random dodge pose without repeating the last one
        int index = UnityEngine.Random.Range(0, dodgeSprites.Length);
        if (dodgeSprites.Length > 1 && index == lastDodgeIndex)
            index = (index + 1) % dodgeSprites.Length;
        lastDodgeIndex = index;

        sr.sprite = dodgeSprites[index];

        // Quick cartoon squash-and-stretch snap
        bool stretchWide = (index % 2 == 0);
        Vector3 popScale = stretchWide
            ? new Vector3(baseScale.x * 1.18f, baseScale.y * 0.85f, baseScale.z)
            : new Vector3(baseScale.x * 0.88f, baseScale.y * 1.15f, baseScale.z);

        float elapsed = 0f;
        float snapTime = 0.08f;

        while (elapsed < snapTime)
        {
            elapsed += Time.deltaTime;
            transform.localScale = Vector3.Lerp(popScale, baseScale, elapsed / snapTime);
            yield return null;
        }
        transform.localScale = baseScale;

        yield return new WaitForSeconds(Mathf.Max(0.1f, dodgeDuration - snapTime));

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

        onCaught?.Invoke();

        if (caughtParticles != null)
        {
            caughtParticles.transform.SetParent(null, true);
            caughtParticles.Play(true);
            Destroy(caughtParticles.gameObject, 2f);
        }

        Vector3 startPos = transform.localPosition;
        float elapsed = 0f;

        while (elapsed < hitPopDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / hitPopDuration);

            float arcY = Mathf.Sin(t * Mathf.PI) * hitHopHeight;
            float wobbleZ = Mathf.Sin(t * 35f) * 8f * (1f - t);

            transform.localPosition = startPos + Vector3.up * arcY;
            transform.localRotation = Quaternion.Euler(0f, 0f, wobbleZ);
            sr.color = new Color(1f, 1f, 1f, 1f - t);
            yield return null;
        }

        Destroy(gameObject);
    }

    private void ApplyFacing()
    {
        if (sr != null)
            sr.flipX = !movingRight;
    }
}