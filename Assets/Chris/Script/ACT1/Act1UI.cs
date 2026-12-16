using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class Act1UI : MonoBehaviour
{
    [Serializable]
    public class AmmoSlotUI
    {
        [Tooltip("The snowball Image sitting inside this crate hole.")]
        public Image snowballImage;
        [Tooltip("The curved icy Image set to Image Type = Filled (Horizontal, Left).")]
        public Image curvedFillBar;
    }

    [Header("Panels (4 Screens)")]
    public GameObject panelTutorial;
    public GameObject hudGameplay;
    public GameObject panelGameOver;
    public GameObject panelVictory;

    [Header("Objective Texts")]
    [Tooltip("Text inside the Red Gift wooden plaque (e.g., CADEAUX : 0/5).")]
    public TMP_Text redGiftsText;
    [Tooltip("Text inside the Golden Trophy wooden plaque (e.g., OR : 0/1).")]
    public TMP_Text goldGiftsText;
    [Tooltip("Optional single combined text fallback if you only use one TMP_Text.")]
    public TMP_Text scoreText;

    [Header("Health (3 Christmas Hearts)")]
    [Tooltip("Assign the 3 heart Images inside the HUD heart tray (left to right).")]
    public Image[] hudHeartIcons;
    [Tooltip("Optional: Assign 3 heart Images on Panel_Victory if you want remaining hearts shown there.")]
    public Image[] victoryHeartIcons;
    public Sprite fullHeartSprite;
    public Sprite brokenHeartSprite;
    [Tooltip("Optional tray RectTransform that shakes when you lose a heart.")]
    public RectTransform heartTrayRect;

    [Header("Curved 3-Snowball Ammo Bar")]
    public AmmoSlotUI[] ammoSlots;
    public Sprite readySnowballSprite;
    public Sprite rechargingSnowballSprite;
    [Tooltip("Optional snowball crate RectTransform that shakes if you tap with 0 ammo.")]
    public RectTransform ammoTrayRect;

    [Header("Crosshair & Hit Feedback")]
    [Tooltip("Golden crosshair RectTransform (make sure Raycast Target is OFF).")]
    public RectTransform crosshairRect;
    [Tooltip("Keep crosshair visible at last tap, or fade/hide after tapCrosshairDuration.")]
    public bool hideCrosshairAfterTap = false;
    public float tapCrosshairDuration = 0.35f;
    [Tooltip("Starburst Image that briefly pops when you hit a thief (Raycast Target OFF).")]
    public RectTransform hitBurstRect;
    public float hitBurstDuration = 0.22f;

    [Header("Floating Popups")]
    public RectTransform feedbackPlusOne;
    [Tooltip("Optional '-1 Heart' tag RectTransform shown when hitting an innocent.")]
    public RectTransform feedbackMinusHeart;
    public float popupDuration = 0.65f;
    public float popupRisePixels = 75f;

    [Header("Button Events (Optional)")]
    public UnityEvent onPlayClicked;
    public UnityEvent onRetryClicked;
    public UnityEvent onContinueClicked;

    private Vector2 plusOneDefaultPos;
    private Vector2 minusHeartDefaultPos;
    private Vector2 heartTrayDefaultPos;
    private Vector2 ammoTrayDefaultPos;
    private Vector3 crosshairBaseScale = Vector3.one;
    private Vector3 hitBurstBaseScale = Vector3.one;

    private Coroutine plusOneCoroutine;
    private Coroutine minusHeartCoroutine;
    private Coroutine crosshairCoroutine;
    private Coroutine hitBurstCoroutine;
    private Coroutine heartShakeCoroutine;
    private Coroutine ammoShakeCoroutine;

    void Awake()
    {
        if (feedbackPlusOne != null)
        {
            plusOneDefaultPos = feedbackPlusOne.anchoredPosition;
            feedbackPlusOne.gameObject.SetActive(false);
        }

        if (feedbackMinusHeart != null)
        {
            minusHeartDefaultPos = feedbackMinusHeart.anchoredPosition;
            feedbackMinusHeart.gameObject.SetActive(false);
        }

        if (heartTrayRect != null)
            heartTrayDefaultPos = heartTrayRect.anchoredPosition;

        if (ammoTrayRect != null)
            ammoTrayDefaultPos = ammoTrayRect.anchoredPosition;

        if (crosshairRect != null)
        {
            crosshairBaseScale = crosshairRect.localScale;
            if (hideCrosshairAfterTap)
                crosshairRect.gameObject.SetActive(false);
        }

        if (hitBurstRect != null)
        {
            hitBurstBaseScale = hitBurstRect.localScale;
            hitBurstRect.gameObject.SetActive(false);
        }
    }

    // --- Panel Switching ---

    public void ShowTutorial() => SetPanels(tutorial: true, hud: false, gameOver: false, victory: false);
    public void ShowGameplay() => SetPanels(tutorial: false, hud: true, gameOver: false, victory: false);
    public void ShowGameOver() => SetPanels(tutorial: false, hud: false, gameOver: true, victory: false);
    public void ShowVictory() => SetPanels(tutorial: false, hud: false, gameOver: false, victory: true);

    public void ShowVictory(int remainingHearts, int maxHearts)
    {
        ApplyHeartRow(victoryHeartIcons, remainingHearts, maxHearts);
        ShowVictory();
    }

    private void SetPanels(bool tutorial, bool hud, bool gameOver, bool victory)
    {
        if (panelTutorial != null) panelTutorial.SetActive(tutorial);
        if (hudGameplay != null) hudGameplay.SetActive(hud);
        if (panelGameOver != null) panelGameOver.SetActive(gameOver);
        if (panelVictory != null) panelVictory.SetActive(victory);
    }

    // --- HUD Updates ---

    public void UpdateObjectives(int redCurrent, int redTarget, int goldCurrent, int goldTarget)
    {
        if (redGiftsText != null)
            redGiftsText.text = $"CADEAUX : {redCurrent}/{redTarget}";

        if (goldGiftsText != null)
            goldGiftsText.text = $"OR : {goldCurrent}/{goldTarget}";

        if (scoreText != null)
            scoreText.text = $"CADEAUX : {redCurrent}/{redTarget}  |  OR : {goldCurrent}/{goldTarget}";
    }

    // Kept for backwards compatibility
    public void UpdateScore(int current, int target)
    {
        if (scoreText != null)
            scoreText.text = $"{current}/{target}";
    }

    public void UpdateHearts(int currentHearts, int maxHearts)
    {
        ApplyHeartRow(hudHeartIcons, currentHearts, maxHearts);
    }

    private void ApplyHeartRow(Image[] row, int currentHearts, int maxHearts)
    {
        if (row == null) return;

        for (int i = 0; i < row.Length; i++)
        {
            if (row[i] == null) continue;

            bool isActiveSlot = i < maxHearts;
            row[i].gameObject.SetActive(isActiveSlot);
            if (!isActiveSlot) continue;

            bool isFull = i < currentHearts;
            if (isFull && fullHeartSprite != null)
            {
                row[i].sprite = fullHeartSprite;
                row[i].color = Color.white;
            }
            else if (!isFull && brokenHeartSprite != null)
            {
                row[i].sprite = brokenHeartSprite;
                row[i].color = new Color(0.85f, 0.85f, 0.85f, 0.9f);
            }
        }
    }

    /// <summary>
    /// Updates each snowball icon and curved icy fill bar from continuous ammo (0 to maxAmmo).
    /// </summary>
    public void UpdateAmmo(float currentAmmo, int maxAmmo)
    {
        if (ammoSlots == null) return;

        for (int i = 0; i < ammoSlots.Length; i++)
        {
            AmmoSlotUI slot = ammoSlots[i];
            if (slot == null) continue;

            // Slot 0 fills between 0..1, Slot 1 between 1..2, Slot 2 between 2..3
            float fill = Mathf.Clamp01(currentAmmo - i);
            bool isReady = fill >= 0.999f;

            if (slot.curvedFillBar != null)
            {
                slot.curvedFillBar.fillAmount = fill;
                slot.curvedFillBar.color = isReady
                    ? Color.white
                    : new Color(0.75f, 0.92f, 1f, 0.9f);
            }

            if (slot.snowballImage != null)
            {
                if (isReady)
                {
                    if (readySnowballSprite != null)
                        slot.snowballImage.sprite = readySnowballSprite;
                    slot.snowballImage.color = Color.white;
                    slot.snowballImage.rectTransform.localScale = Vector3.one;
                }
                else
                {
                    if (rechargingSnowballSprite != null)
                        slot.snowballImage.sprite = rechargingSnowballSprite;
                    else if (readySnowballSprite != null)
                        slot.snowballImage.sprite = readySnowballSprite;

                    // Subtle frost/grow-in effect while snowball reforms
                    float alpha = Mathf.Lerp(0.28f, 0.80f, fill);
                    float scale = Mathf.Lerp(0.65f, 0.95f, fill);
                    slot.snowballImage.color = new Color(0.85f, 0.95f, 1f, alpha);
                    slot.snowballImage.rectTransform.localScale = Vector3.one * scale;
                }
            }
        }
    }

    // --- Crosshair, Hit Burst & Popups ---

    public void ShowTapCrosshair(Vector2 screenPos, bool lockToCenter)
    {
        if (crosshairRect == null) return;

        if (!lockToCenter)
            MoveRectToScreenPos(crosshairRect, screenPos);

        if (crosshairCoroutine != null) StopCoroutine(crosshairCoroutine);
        crosshairCoroutine = StartCoroutine(CrosshairPulseRoutine());
    }

    public void PlayHitBurst(Vector2 screenPos)
    {
        if (hitBurstRect == null) return;

        MoveRectToScreenPos(hitBurstRect, screenPos);

        if (hitBurstCoroutine != null) StopCoroutine(hitBurstCoroutine);
        hitBurstCoroutine = StartCoroutine(HitBurstRoutine());
    }

    public void PlayPlusOnePopup() => PlayPlusOnePopup(null);

    public void PlayPlusOnePopup(Vector2? screenPos)
    {
        if (feedbackPlusOne == null) return;
        if (plusOneCoroutine != null) StopCoroutine(plusOneCoroutine);
        plusOneCoroutine = StartCoroutine(FloatingPopupRoutine(feedbackPlusOne, plusOneDefaultPos, screenPos));
    }

    public void PlayMinusHeartFeedback(Vector2? screenPos = null)
    {
        if (heartTrayRect != null)
        {
            if (heartShakeCoroutine != null) StopCoroutine(heartShakeCoroutine);
            heartShakeCoroutine = StartCoroutine(ShakeRoutine(heartTrayRect, heartTrayDefaultPos, 12f, 0.30f));
        }

        if (feedbackMinusHeart != null)
        {
            if (minusHeartCoroutine != null) StopCoroutine(minusHeartCoroutine);
            minusHeartCoroutine = StartCoroutine(FloatingPopupRoutine(feedbackMinusHeart, minusHeartDefaultPos, screenPos));
        }
    }

    public void PlayEmptyAmmoFeedback()
    {
        if (ammoTrayRect == null) return;
        if (ammoShakeCoroutine != null) StopCoroutine(ammoShakeCoroutine);
        ammoShakeCoroutine = StartCoroutine(ShakeRoutine(ammoTrayRect, ammoTrayDefaultPos, 10f, 0.22f));
    }

    // --- Animation Coroutines ---

    private IEnumerator CrosshairPulseRoutine()
    {
        crosshairRect.gameObject.SetActive(true);
        Vector3 popScale = crosshairBaseScale * 1.25f;

        float elapsed = 0f;
        float snapTime = 0.10f;
        while (elapsed < snapTime)
        {
            elapsed += Time.deltaTime;
            crosshairRect.localScale = Vector3.Lerp(popScale, crosshairBaseScale, elapsed / snapTime);
            yield return null;
        }
        crosshairRect.localScale = crosshairBaseScale;

        if (hideCrosshairAfterTap)
        {
            yield return new WaitForSeconds(Mathf.Max(0.05f, tapCrosshairDuration - snapTime));
            crosshairRect.gameObject.SetActive(false);
        }

        crosshairCoroutine = null;
    }

    private IEnumerator HitBurstRoutine()
    {
        hitBurstRect.gameObject.SetActive(true);
        hitBurstRect.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-25f, 25f));

        float elapsed = 0f;
        while (elapsed < hitBurstDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / hitBurstDuration);
            float scale = Mathf.Lerp(0.5f, 1.35f, Mathf.Sin(t * Mathf.PI * 0.5f));
            hitBurstRect.localScale = hitBurstBaseScale * scale;
            yield return null;
        }

        hitBurstRect.gameObject.SetActive(false);
        hitBurstRect.localScale = hitBurstBaseScale;
        hitBurstCoroutine = null;
    }

    private IEnumerator FloatingPopupRoutine(RectTransform target, Vector2 defaultPos, Vector2? screenPos)
    {
        if (screenPos.HasValue)
            MoveRectToScreenPos(target, screenPos.Value);
        else
            target.anchoredPosition = defaultPos;

        Vector2 startPos = target.anchoredPosition;
        target.gameObject.SetActive(true);

        CanvasGroup cg = target.GetComponent<CanvasGroup>();
        if (cg != null) cg.alpha = 1f;

        float elapsed = 0f;
        while (elapsed < popupDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / popupDuration);
            target.anchoredPosition = startPos + Vector2.up * (popupRisePixels * t);
            if (cg != null) cg.alpha = 1f - t;
            yield return null;
        }

        target.gameObject.SetActive(false);
    }

    private IEnumerator ShakeRoutine(RectTransform target, Vector2 basePos, float strength, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float damper = 1f - Mathf.Clamp01(elapsed / duration);
            float offsetX = Mathf.Sin(elapsed * 55f) * strength * damper;
            target.anchoredPosition = basePos + new Vector2(offsetX, 0f);
            yield return null;
        }

        target.anchoredPosition = basePos;
    }

    private void MoveRectToScreenPos(RectTransform rect, Vector2 screenPos)
    {
        RectTransform parentRect = rect.parent as RectTransform;
        if (parentRect == null) return;

        Canvas rootCanvas = rect.GetComponentInParent<Canvas>();
        Camera uiCam = (rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? rootCanvas.worldCamera
            : null;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screenPos, uiCam, out Vector2 localPoint))
        {
            rect.anchoredPosition = localPoint;
        }
    }

    // --- Button Callbacks ---

    public void OnPlayButtonPressed() => onPlayClicked?.Invoke();
    public void OnRetryButtonPressed() => onRetryClicked?.Invoke();
    public void OnContinueButtonPressed() => onContinueClicked?.Invoke();
}