using UnityEngine;
using UnityEngine.Events;

public class Act1ChuteDoor : MonoBehaviour
{
    [Header("Visuals (Use Sprites OR Textures)")]
    [Tooltip("Assign if your chute uses a SpriteRenderer (also works as fallback for Quads).")]
    public Sprite closedSprite;
    public Sprite openSprite;

    [Tooltip("Assign if your chute is a 3D Quad with a MeshRenderer.")]
    public Texture closedTexture;
    public Texture openTexture;

    [Header("Goblin Detection")]
    [Tooltip("Radius in meters around the chute that triggers the curtain to open.")]
    public float detectRadius = 0.28f;
    [Tooltip("Optional offset in meters if the chute pivot isn't aligned with the track.")]
    public Vector3 detectionOffset = Vector3.zero;
    [Tooltip("How long the curtain stays open after the goblin passes through.")]
    public float closeDelay = 0.18f;
    public LayerMask detectionLayer = ~0;

    [Header("Curtain Pop Juice")]
    [Tooltip("Subtle scale bump when the curtain flips open/closed (1.0 = disabled).")]
    public float curtainPopScale = 1.04f;
    public float bounceDuration = 0.10f;

    [Header("Events (Optional Sound Effects)")]
    public UnityEvent onChuteOpened;
    public UnityEvent onChuteClosed;

    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

    private SpriteRenderer sr;
    private MeshRenderer mr;
    private MaterialPropertyBlock propBlock;
    private readonly Collider[] hitBuffer = new Collider[12];

    private Vector3 baseScale;
    private bool isOpen;
    private float closeTimer;
    private float bounceTimer;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        mr = GetComponent<MeshRenderer>();
        if (mr != null)
            propBlock = new MaterialPropertyBlock();

        baseScale = transform.localScale;
        ApplyVisual(false);
    }

    void Update()
    {
        bool goblinNear = IsGoblinNearby();

        if (goblinNear)
        {
            closeTimer = closeDelay;
            if (!isOpen)
                SetOpen(true);
        }
        else if (isOpen)
        {
            closeTimer -= Time.deltaTime;
            if (closeTimer <= 0f)
                SetOpen(false);
        }

        UpdateBounce();
    }

    private bool IsGoblinNearby()
    {
        Vector3 checkCenter = transform.position + transform.rotation * detectionOffset;
        int count = Physics.OverlapSphereNonAlloc(checkCenter, detectRadius, hitBuffer, detectionLayer);

        for (int i = 0; i < count; i++)
        {
            if (hitBuffer[i] != null && hitBuffer[i].GetComponentInParent<Act1GoblinTarget>() != null)
                return true;
        }

        return false;
    }

    private void SetOpen(bool open)
    {
        isOpen = open;
        ApplyVisual(open);

        if (curtainPopScale > 1.001f && bounceDuration > 0f)
            bounceTimer = bounceDuration;

        if (open)
            onChuteOpened?.Invoke();
        else
            onChuteClosed?.Invoke();
    }

    private void ApplyVisual(bool open)
    {
        if (sr != null)
        {
            Sprite targetSprite = open ? openSprite : closedSprite;
            if (targetSprite != null)
                sr.sprite = targetSprite;
            return;
        }

        if (mr != null)
        {
            Texture targetTex = open
                ? (openTexture != null ? openTexture : (openSprite != null ? openSprite.texture : null))
                : (closedTexture != null ? closedTexture : (closedSprite != null ? closedSprite.texture : null));

            if (targetTex != null)
            {
                mr.GetPropertyBlock(propBlock);
                propBlock.SetTexture(MainTexId, targetTex);
                mr.SetPropertyBlock(propBlock);
            }
        }
    }

    private void UpdateBounce()
    {
        if (bounceTimer <= 0f) return;

        bounceTimer -= Time.deltaTime;
        if (bounceTimer <= 0f)
        {
            transform.localScale = baseScale;
            return;
        }

        float t = Mathf.Clamp01(bounceTimer / bounceDuration);
        float scaleFactor = 1f + Mathf.Sin(t * Mathf.PI) * (curtainPopScale - 1f);
        transform.localScale = baseScale * scaleFactor;
    }

    // Shows the exact detection zone in the Scene View when the chute is selected
    void OnDrawGizmosSelected()
    {
        Vector3 checkCenter = transform.position + transform.rotation * detectionOffset;
        Gizmos.color = isOpen
            ? new Color(0.2f, 1f, 0.3f, 0.35f)
            : new Color(0.2f, 0.8f, 1f, 0.35f);
        Gizmos.DrawWireSphere(checkCenter, detectRadius);
    }
}