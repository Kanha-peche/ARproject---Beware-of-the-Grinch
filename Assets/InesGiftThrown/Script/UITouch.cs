using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public static class UITouch // dit si un appui tombe sur un bouton du menu
{
    private static readonly List<RaycastResult> results = new List<RaycastResult>();

    public static bool IsOverButton(Vector2 screenPos)
    {
        if (EventSystem.current == null) return false;

        PointerEventData data = new PointerEventData(EventSystem.current) { position = screenPos };
        results.Clear();
        EventSystem.current.RaycastAll(data, results);

        foreach (RaycastResult r in results)
            if (r.gameObject.GetComponentInParent<Selectable>() != null) return true; // bouton, slider...

        return false;
    }
}
