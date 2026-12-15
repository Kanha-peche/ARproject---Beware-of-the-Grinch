using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

public class UniversalCodeKeypad : MonoBehaviour
{
    [Serializable]
    public class CodeEntry
    {
        public string label = "Act 1";
        public string code = "0001";

        [Tooltip("Optional: leave empty if all acts live in the same scene.")]
        public string sceneToLoad = "";

        [Tooltip("Enable on 0005 if Act 4 is in another scene so it jumps straight to Panel_KeyReveal on load.")]
        public bool skipToAct4FinalKey = false;

        [Tooltip("Actions to trigger when this code is validated (toggle Act roots, call ShowKeyReveal, etc.).")]
        public UnityEvent onCodeMatched;
    }

    // Checked by Act4EndUI if 0005 was entered from a different scene
    public static bool PendingSkipToFinalKey { get; private set; }

    [Header("Panel & Display")]
    public GameObject keypadPanelRoot; // The panel to show/hide (defaults to this GameObject)
    public TMP_Text displayText;
    public int maxDigits = 4;
    public string emptyDisplay = "----";

    [Header("Display Colors & Feedback")]
    public Color normalColor = new Color(0.25f, 0.95f, 0.25f);
    public Color errorColor = new Color(1f, 0.25f, 0.25f);
    public string errorMessage = "ERR";
    public float feedbackDelay = 0.5f;

    [Header("Code Table (0001 - 0005)")]
    public List<CodeEntry> codeEntries = new List<CodeEntry>
    {
        new CodeEntry { label = "Act 1", code = "0001" },
        new CodeEntry { label = "Act 2", code = "0002" },
        new CodeEntry { label = "Act 3", code = "0003" },
        new CodeEntry { label = "Act 4 - Start", code = "0004" },
        new CodeEntry { label = "Act 4 - Final Key I", code = "0005", skipToAct4FinalKey = true }
    };

    private string currentInput = "";
    private bool isLocked;
    private Vector2 displayBasePos;
    private Coroutine feedbackCoroutine;

    void Awake()
    {
        if (keypadPanelRoot == null)
            keypadPanelRoot = gameObject;

        if (displayText != null)
            displayBasePos = displayText.rectTransform.anchoredPosition;

        ClearInput();
    }

    // ========================
    // OPEN / CLOSE PANEL
    // ========================

    // Wire to Btn_QRCode (or any Plan B button on each Act's HUD)
    public void OpenKeypad()
    {
        keypadPanelRoot.SetActive(true);
        isLocked = false;
        ClearInput();
    }

    // Wire to the red X button on the keypad
    public void CloseKeypad()
    {
        StopFeedback();
        isLocked = false;
        ClearInput();
        keypadPanelRoot.SetActive(false);
    }

    // ========================
    // KEYPAD BUTTONS (WIRE IN INSPECTOR OnClick)
    // ========================

    // Wire buttons 0-9 -> UniversalCodeKeypad.PressDigit(string) and type "0".."9"
    public void PressDigit(string digit)
    {
        if (isLocked || currentInput.Length >= maxDigits) return;

        currentInput += digit;
        RefreshDisplay();
    }

    // Wire red C button -> UniversalCodeKeypad.ClearInput()
    public void ClearInput()
    {
        if (isLocked) return;

        currentInput = "";
        RefreshDisplay();
    }

    // Wire green OK button -> UniversalCodeKeypad.SubmitCode()
    public void SubmitCode()
    {
        if (isLocked || string.IsNullOrEmpty(currentInput)) return;

        foreach (CodeEntry entry in codeEntries)
        {
            if (string.Equals(currentInput, entry.code.Trim(), StringComparison.Ordinal))
            {
                ExecuteMatch(entry);
                return;
            }
        }

        // No match -> flash red + shake
        StopFeedback();
        feedbackCoroutine = StartCoroutine(WrongCodeRoutine());
    }

    public static bool ConsumePendingSkipToFinalKey()
    {
        if (!PendingSkipToFinalKey) return false;
        PendingSkipToFinalKey = false;
        return true;
    }

    // ========================
    // INTERNAL HELPERS
    // ========================

    private void ExecuteMatch(CodeEntry entry)
    {
        PendingSkipToFinalKey = entry.skipToAct4FinalKey;

        CloseKeypad();
        entry.onCodeMatched?.Invoke();

        if (!string.IsNullOrEmpty(entry.sceneToLoad))
            SceneManager.LoadScene(entry.sceneToLoad);
    }

    private void RefreshDisplay()
    {
        if (displayText == null) return;

        displayText.color = normalColor;
        displayText.text = string.IsNullOrEmpty(currentInput) ? emptyDisplay : currentInput;
    }

    private void StopFeedback()
    {
        if (feedbackCoroutine != null)
        {
            StopCoroutine(feedbackCoroutine);
            feedbackCoroutine = null;
        }

        if (displayText != null)
            displayText.rectTransform.anchoredPosition = displayBasePos;
    }

    private IEnumerator WrongCodeRoutine()
    {
        isLocked = true;

        if (displayText != null)
        {
            displayText.color = errorColor;
            displayText.text = errorMessage;
        }

        float elapsed = 0f;
        while (elapsed < feedbackDelay)
        {
            elapsed += Time.unscaledDeltaTime;
            if (displayText != null)
            {
                float shake = Mathf.Sin(elapsed * 60f) * 10f * (1f - elapsed / feedbackDelay);
                displayText.rectTransform.anchoredPosition = displayBasePos + new Vector2(shake, 0f);
            }
            yield return null;
        }

        if (displayText != null)
            displayText.rectTransform.anchoredPosition = displayBasePos;

        isLocked = false;
        ClearInput();
        feedbackCoroutine = null;
    }
}