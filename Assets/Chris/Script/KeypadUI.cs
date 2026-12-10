using UnityEngine;
using TMPro;

public class KeypadUI : MonoBehaviour
{
    public BombController bombController;
    public TMP_Text displayText;
    public string correctCode = "3630";
    public BombTimer bombTimer;

    private string currentInput = "";

    void OnEnable()
    {
        ClearCode();
    }

    public void PressDigit(string digit)
    {
        if (currentInput.Length >= 4) return;
        displayText.color = Color.green; // Reset color back to green after an ERR
        currentInput += digit;
        UpdateDisplay();
    }

    public void ClearCode()
    {
        currentInput = "";
        displayText.color = Color.green;
        UpdateDisplay();
    }

    public void SubmitCode()
    {
        if (currentInput == correctCode)
        {
            displayText.color = Color.green;
            displayText.text = "OK !";
            bombController.OnCodeCompleted();
        }
        else
        {
            displayText.color = Color.red;
            displayText.text = "ERR -15s";
            if (bombTimer != null) bombTimer.ApplyWrongCodePenalty();
            currentInput = "";
        }
    }

    public void ClosePanel()
    {
        gameObject.SetActive(false);
    }

    private void UpdateDisplay()
    {
        displayText.text = currentInput.PadRight(4, '-');
    }
}