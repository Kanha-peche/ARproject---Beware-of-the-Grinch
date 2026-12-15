using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class Act4EndUI : MonoBehaviour
{
    [Header("Panels")]
    public GameObject panelEnigma;
    public GameObject hudTreeScanner;
    public GameObject panelKeyReveal;

    [Header("Scanner Banners")]
    [Tooltip("HUD_TopBanner — shown outside the tree zone (APPROCHE-TOI...)")]
    public GameObject hudTopBannerOutOfZone;
    [Tooltip("HUD_TopBanner2 — shown inside the tree zone (CADEAU DÉTECTÉ...)")]
    public GameObject hudTopBannerInZone;

    [Header("Radial 360 Charge Ring")]
    public Image ringFillImage;
    public RectTransform ringTicksTransform;
    public TMP_Text textAnalysis;
    public bool hideAnalysisTextWhenIdle = true;

    [Header("Hold Unlock Button & Touch Glow")]
    public GameObject btnHoldUnlock;
    public RectTransform touchGlowRing;

    [Header("Charge Settings")]
    public float chargeDuration = 2.5f;
    public float decaySpeed = 1.5f;
    public float ticksSpinSpeed = 50f;
    public float revealDelayAfterFullCharge = 0.4f;
    public bool vibrateOnUnlock = true;

    [Header("Play Mode Testing")]
    [Tooltip("Toggle this ON in Play Mode to simulate standing in front of the tree.")]
    public bool debugForceInZone = false;

    [Header("Events for Teammate's AR / QR Scripts")]
    [Tooltip("Sends 0 to 1 while charging — hook this to the 3D gift shake intensity.")]
    public UnityEvent<float> onChargeProgressChanged;
    [Tooltip("Fires at 100% charge (or QR validation) — trigger the 3D gift explosion VFX here.")]
    public UnityEvent onKeyUnlocked;
    public UnityEvent onQRButtonClicked;
    public UnityEvent onContinueClicked;
    public UnityEvent onCloseClicked;

    public event Action<float> ChargeProgressChanged;
    public event Action KeyUnlocked;
    public event Action QRRequested;
    public event Action ContinueRequested;
    public event Action CloseRequested;

    private bool isInZone;
    private bool isHolding;
    private bool isUnlocked;
    private float currentCharge;
    private bool lastDebugForceInZone;
    private Vector3 touchGlowBaseScale = Vector3.one;
    private Coroutine unlockCoroutine;

    void Awake()
    {
        if (touchGlowRing != null)
        {
            touchGlowBaseScale = touchGlowRing.localScale;
            touchGlowRing.gameObject.SetActive(false);
        }

        BindHoldButtonEvents();
    }

    void Start()
    {
        lastDebugForceInZone = debugForceInZone;
        ResetAct4();

        if (UniversalCodeKeypad.ConsumePendingSkipToFinalKey())
        {
            ShowKeyReveal();
            return;
        }

        if (debugForceInZone)
            SetInInteractionZone(true);
    }

    void OnDisable()
    {
        SetHolding(false);
    }

    void Update()
    {
        // Live Play Mode toggle for testing without AR
        if (debugForceInZone != lastDebugForceInZone)
        {
            lastDebugForceInZone = debugForceInZone;
            SetInInteractionZone(debugForceInZone);
        }

        if (isUnlocked || hudTreeScanner == null || !hudTreeScanner.activeInHierarchy)
            return;

        // Animate the touch confirmation ring while finger is held down
        if (isHolding && touchGlowRing != null && touchGlowRing.gameObject.activeSelf)
        {
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 8f) * 0.08f;
            touchGlowRing.localScale = touchGlowBaseScale * pulse;
            touchGlowRing.Rotate(0f, 0f, -60f * Time.deltaTime);
        }

        float previousCharge = currentCharge;

        if (isInZone && isHolding)
        {
            currentCharge = Mathf.Min(1f, currentCharge + Time.deltaTime / Mathf.Max(0.1f, chargeDuration));

            if (ringTicksTransform != null)
            {
                float speed = Mathf.Lerp(ticksSpinSpeed * 0.5f, ticksSpinSpeed * 2.5f, currentCharge);
                ringTicksTransform.Rotate(0f, 0f, -speed * Time.deltaTime);
            }
        }
        else if (currentCharge > 0f)
        {
            currentCharge = Mathf.Max(0f, currentCharge - Time.deltaTime * decaySpeed);
        }

        if (!Mathf.Approximately(previousCharge, currentCharge))
        {
            UpdateChargeVisuals();
            onChargeProgressChanged?.Invoke(currentCharge);
            ChargeProgressChanged?.Invoke(currentCharge);

            if (currentCharge >= 1f)
                TriggerUnlock();
        }
    }

    // ========================
    // PUBLIC API FOR GAMEPLAY / AR / QR SCRIPTS
    // ========================

    public void ResetAct4()
    {
        if (unlockCoroutine != null)
        {
            StopCoroutine(unlockCoroutine);
            unlockCoroutine = null;
        }

        isUnlocked = false;
        isHolding = false;
        currentCharge = 0f;

        SetInInteractionZone(debugForceInZone);
        UpdateChargeVisuals();
        ShowEnigma();
    }

    /// <summary>
    /// Call with true when the player enters the Christmas tree interaction zone,
    /// and false when they walk away.
    /// </summary>
    public void SetInInteractionZone(bool inZone)
    {
        isInZone = inZone;

        if (!isInZone)
            SetHolding(false);

        if (hudTopBannerOutOfZone != null) hudTopBannerOutOfZone.SetActive(!isInZone);
        if (hudTopBannerInZone != null) hudTopBannerInZone.SetActive(isInZone);
        if (btnHoldUnlock != null) btnHoldUnlock.SetActive(isInZone && !isUnlocked);
    }

    /// <summary>
    /// Plan B: Call this once the QR code under the tree is validated.
    /// </summary>
    public void CompleteViaQRCode()
    {
        if (isUnlocked) return;

        currentCharge = 1f;
        UpdateChargeVisuals();
        TriggerUnlock();
    }

    // ========================
    // PANEL STATES
    // ========================

    public void ShowEnigma()
    {
        SetHolding(false);
        SetPanels(enigma: true, scanner: false, keyReveal: false);
    }

    public void ShowScanner()
    {
        SetPanels(enigma: false, scanner: true, keyReveal: false);
        SetInInteractionZone(isInZone);
        UpdateChargeVisuals();
    }

    public void ShowKeyReveal()
    {
        SetHolding(false);
        SetPanels(enigma: false, scanner: false, keyReveal: true);
    }

    public void HideAllPanels()
    {
        SetHolding(false);
        SetPanels(enigma: false, scanner: false, keyReveal: false);
    }

    // ========================
    // BUTTON HOOKS (WIRE IN INSPECTOR OnClick)
    // ========================

    // Wire to C'EST PARTI ! on Panel_Enigma
    public void OnStartScannerPressed()
    {
        ShowScanner();
    }

    // Wire to the ? button on HUD_TreeScanner
    public void OnReopenEnigmaPressed()
    {
        ShowEnigma();
    }

    // Wire to Btn_QRCode on HUD_TreeScanner
    public void OnQRButtonPressed()
    {
        onQRButtonClicked?.Invoke();
        QRRequested?.Invoke();
    }

    // Wire to CONTINUER on Panel_KeyReveal
    public void OnContinuePressed()
    {
        HideAllPanels();
        onContinueClicked?.Invoke();
        ContinueRequested?.Invoke();
    }

    // Wire to the red X button on Panel_Enigma (returns to scanner) or Panel_KeyReveal
    public void OnClosePressed()
    {
        HideAllPanels();
        onCloseClicked?.Invoke();
        CloseRequested?.Invoke();
    }

    // ========================
    // INTERNAL HELPERS
    // ========================

    private void BindHoldButtonEvents()
    {
        if (btnHoldUnlock == null) return;

        EventTrigger trigger = btnHoldUnlock.GetComponent<EventTrigger>();
        if (trigger == null)
            trigger = btnHoldUnlock.AddComponent<EventTrigger>();

        AddTriggerEntry(trigger, EventTriggerType.PointerDown, () => SetHolding(true));
        AddTriggerEntry(trigger, EventTriggerType.PointerUp, () => SetHolding(false));
        AddTriggerEntry(trigger, EventTriggerType.PointerExit, () => SetHolding(false));
    }

    private void AddTriggerEntry(EventTrigger trigger, EventTriggerType type, Action callback)
    {
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(_ => callback());
        trigger.triggers.Add(entry);
    }

    private void SetHolding(bool holding)
    {
        if (holding && (!isInZone || isUnlocked))
            holding = false;

        isHolding = holding;

        if (touchGlowRing != null)
        {
            touchGlowRing.gameObject.SetActive(isHolding);
            if (!isHolding)
                touchGlowRing.localScale = touchGlowBaseScale;
        }
    }

    private void UpdateChargeVisuals()
    {
        if (ringFillImage != null)
            ringFillImage.fillAmount = currentCharge;

        if (textAnalysis != null)
        {
            bool showText = !hideAnalysisTextWhenIdle || currentCharge > 0.005f;
            textAnalysis.gameObject.SetActive(showText);

            int percent = Mathf.RoundToInt(currentCharge * 100f);
            textAnalysis.text = $"ANALYSE...\n{percent}%";
        }
    }

    private void TriggerUnlock()
    {
        if (isUnlocked) return;

        isUnlocked = true;
        SetHolding(false);

        if (btnHoldUnlock != null)
            btnHoldUnlock.SetActive(false);

#if UNITY_ANDROID || UNITY_IOS
        if (vibrateOnUnlock)
            Handheld.Vibrate();
#endif

        onKeyUnlocked?.Invoke();
        KeyUnlocked?.Invoke();

        unlockCoroutine = StartCoroutine(RevealKeyAfterDelay());
    }

    private IEnumerator RevealKeyAfterDelay()
    {
        if (revealDelayAfterFullCharge > 0f)
            yield return new WaitForSeconds(revealDelayAfterFullCharge);

        unlockCoroutine = null;
        ShowKeyReveal();
    }

    private void SetPanels(bool enigma, bool scanner, bool keyReveal)
    {
        if (panelEnigma != null) panelEnigma.SetActive(enigma);
        if (hudTreeScanner != null) hudTreeScanner.SetActive(scanner);
        if (panelKeyReveal != null) panelKeyReveal.SetActive(keyReveal);
    }

    // ========================
    // PLAY MODE TEST SHORTCUTS (Three dots menu on component header)
    // ========================

    [ContextMenu("Test / Enter Interaction Zone")]
    private void TestEnterZone() => SetInInteractionZone(true);

    [ContextMenu("Test / Leave Interaction Zone")]
    private void TestLeaveZone() => SetInInteractionZone(false);

    [ContextMenu("Test / Complete via QR (Plan B)")]
    private void TestQRComplete() => CompleteViaQRCode();

    [ContextMenu("Test / Reset Act 4")]
    private void TestReset() => ResetAct4();
}