using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;

public class BombController : MonoBehaviour
{
    [Header("3D Hitboxes & VFX")]
    public Collider fuseCollider;          // Drag SM_GiftFuse
    public Collider frontScreenCollider;   // Drag SM_GiftScreen
    public Collider backWiresCollider;     // Drag SM_GiftWires
    public ParticleSystem fuseSparks;      // Drag VFX_FuseSparks

    [Header("Victory Visuals")]
    public Renderer frontScreenRenderer;   // Drag SM_GiftScreen
    public Material defusedGreenMaterial;  // Drag a green Material
    public TMP_Text headerText;            // Drag Text_Header from HUD_Objectives

    [Header("UI Panels")]
    public GameObject panelKeypad;
    public GameObject panelWires;

    [Header("HUD Checkboxes")]
    public GameObject checkObj1Empty;      // Drag Check_Obj1
    public GameObject checkObj1Checked;    // Drag Check_Obj1_c
    public GameObject checkObj2Empty;      // Drag Check_Ob2
    public GameObject checkObj2Checked;    // Drag Check_Ob2_c

    [Header("Editor Testing")]
    public bool enableKeyboardTest = true;

    [Header("AR Integration Event")]
    public UnityEvent onBombDefused;

    private bool wiresSolved = false;
    private bool codeSolved = false;
    private bool isDefused = false;

    void Start()
    {
        if (panelKeypad != null) panelKeypad.SetActive(false);
        if (panelWires != null) panelWires.SetActive(false);

        SetCheckbox(checkObj1Empty, checkObj1Checked, false);
        SetCheckbox(checkObj2Empty, checkObj2Checked, false);
    }

    void Update()
    {
        if (isDefused) return;

        if (enableKeyboardTest && Keyboard.current != null)
        {
            if ((Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame) && !wiresSolved)
            {
                if (panelKeypad != null) panelKeypad.SetActive(false);
                if (panelWires != null) panelWires.SetActive(!panelWires.activeSelf);
            }
            if ((Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.numpad2Key.wasPressedThisFrame) && !codeSolved)
            {
                if (panelWires != null) panelWires.SetActive(false);
                if (panelKeypad != null) panelKeypad.SetActive(!panelKeypad.activeSelf);
            }
            if (Keyboard.current.digit3Key.wasPressedThisFrame || Keyboard.current.numpad3Key.wasPressedThisFrame)
            {
                Debug.Log("Shortcut 3 pressed: Secret fuse defusal!");
                SecretInstantDefusal();
            }
        }

        if (TryGetTapPosition(out Vector2 screenPos))
        {
            if (IsPointerOverUI(screenPos))
                return;

            Camera cam = Camera.main;
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, 100f))
            {
                if (hit.collider == fuseCollider)
                {
                    SecretInstantDefusal();
                }
                else if (hit.collider == backWiresCollider && !wiresSolved)
                {
                    panelKeypad.SetActive(false);
                    panelWires.SetActive(true);
                }
                else if (hit.collider == frontScreenCollider && !codeSolved)
                {
                    panelWires.SetActive(false);
                    panelKeypad.SetActive(true);
                }
            }
        }
    }

    private bool TryGetTapPosition(out Vector2 screenPosition)
    {
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            screenPosition = Touchscreen.current.primaryTouch.position.ReadValue();
            return true;
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            screenPosition = Mouse.current.position.ReadValue();
            return true;
        }

        screenPosition = Vector2.zero;
        return false;
    }

    private bool IsPointerOverUI(Vector2 screenPosition)
    {
        if (EventSystem.current == null) return false;

        PointerEventData eventData = new PointerEventData(EventSystem.current)
        {
            position = screenPosition
        };

        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(eventData, results);
        return results.Count > 0;
    }

    public void OnWiresCompleted()
    {
        wiresSolved = true;
        SetCheckbox(checkObj1Empty, checkObj1Checked, true);
        panelWires.SetActive(false);
        CheckVictory();
    }

    public void OnCodeCompleted()
    {
        codeSolved = true;
        SetCheckbox(checkObj2Empty, checkObj2Checked, true);
        panelKeypad.SetActive(false);
        CheckVictory();
    }

    private void SecretInstantDefusal()
    {
        wiresSolved = true;
        codeSolved = true;
        SetCheckbox(checkObj1Empty, checkObj1Checked, true);
        SetCheckbox(checkObj2Empty, checkObj2Checked, true);
        panelKeypad.SetActive(false);
        panelWires.SetActive(false);
        CheckVictory();
    }

    private void SetCheckbox(GameObject emptyBox, GameObject checkedBox, bool isDone)
    {
        if (emptyBox != null) emptyBox.SetActive(!isDone);
        if (checkedBox != null) checkedBox.SetActive(isDone);
    }

    private void CheckVictory()
    {
        if (wiresSolved && codeSolved && !isDefused)
        {
            isDefused = true;

            if (fuseSparks != null)
                fuseSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);

            if (frontScreenRenderer != null && defusedGreenMaterial != null)
                frontScreenRenderer.material = defusedGreenMaterial;

            if (headerText != null)
            {
                headerText.text = "BOMBE DÉSAMORCÉE !";
                headerText.color = Color.green;
            }

            Debug.Log("BOMBE DÉSAMORCÉE !");
            onBombDefused?.Invoke();
        }
    }
    public void ResetBomb()
    {
        wiresSolved = false;
        codeSolved = false;
        isDefused = false;

        if (panelKeypad != null) panelKeypad.SetActive(false);
        if (panelWires != null) panelWires.SetActive(false);

        SetCheckbox(checkObj1Empty, checkObj1Checked, false);
        SetCheckbox(checkObj2Empty, checkObj2Checked, false);

        if (fuseSparks != null)
            fuseSparks.Play();
    }
}