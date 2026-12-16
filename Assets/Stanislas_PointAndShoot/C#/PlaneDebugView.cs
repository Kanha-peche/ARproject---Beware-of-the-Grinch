using System;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

/// <summary>
/// Option de debug : affiche en jaune translucide les plans détectés par ARCore
/// (le prefab jaune est assigné à l'ARPlaneManager). Peut être activé / coupé depuis l'application.
/// Les plans masqués restent suivis par ARCore : poser des ancres fonctionne dans les deux cas.
/// </summary>
public class PlaneDebugView : MonoBehaviour
{
    [SerializeField] ARPlaneManager planeManager;
    [Tooltip("Plans visibles au lancement de l'application.")]
    [SerializeField] bool visible = true;

    public bool Visible => visible;

    /// <summary>Levé quand la visibilité change (pour mettre à jour le libellé du bouton).</summary>
    public event Action<bool> VisibilityChanged;

    void OnEnable()
    {
        if (planeManager == null)
            planeManager = FindFirstObjectByType<ARPlaneManager>();
        if (planeManager == null)
            return;

        planeManager.trackablesChanged.AddListener(OnPlanesChanged);
        planeManager.SetTrackablesActive(visible);
    }

    void OnDisable()
    {
        if (planeManager != null)
            planeManager.trackablesChanged.RemoveListener(OnPlanesChanged);
    }

    public void Toggle() => SetVisible(!visible);

    public void SetVisible(bool value)
    {
        visible = value;
        if (planeManager != null)
            planeManager.SetTrackablesActive(visible);
        VisibilityChanged?.Invoke(visible);
    }

    // Un plan créé alors que l'affichage est coupé doit naître masqué.
    void OnPlanesChanged(ARTrackablesChangedEventArgs<ARPlane> args)
    {
        if (visible)
            return;
        foreach (ARPlane plane in args.added)
            plane.gameObject.SetActive(false);
    }
}
