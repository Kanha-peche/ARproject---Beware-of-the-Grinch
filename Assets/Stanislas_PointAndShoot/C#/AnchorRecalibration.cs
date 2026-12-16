using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Étape « Recaler » (dans Unity, avant le build).
///
///  1. Importer : on charge ancres.json (écrit par le Calage sur le téléphone). Les ancres arrivent dans
///     le repère du téléphone ; elles s'affichent en gizmos, à côté de la scène.
///  2. Recaler : on calcule le déplacement (rotation autour de Y + translation) qui amène les ancres le plus
///     près possible des spawns de la scène (GameManager > Ancres > Spawn Point), puis, pour chaque ancre, la
///     pose de son spawn dans le repère local de l'ancre.
///  3. Enregistrer : on écrit le résultat dans Assets/StreamingAssets/ancres.json. Pendant le Jeu, dès qu'une
///     ancre est reconnue, son spawn est replacé grâce à ce décalage : la scène se cale d'elle-même.
///
/// Les boutons sont dans l'Inspector de ce composant (script d'éditeur AnchorRecalibrationEditor).
/// </summary>
public class AnchorRecalibration : MonoBehaviour
{
    [Tooltip("Donne les spawns (cibles du recalage) et les noms d'activités. Auto-détecté si vide.")]
    public GameManager gameManager;

    [Tooltip("Résidu au-delà duquel un avertissement est affiché (mètres) : les ancres posées sur le terrain " +
             "ne correspondent pas assez aux spawns de la scène.")]
    public float warnResidualMeters = 0.5f;

    [Header("Résultat de l'import (ne pas modifier à la main)")]
    public AnchorFile imported = new AnchorFile();

    [Header("Résultat du Recaler")]
    public bool fitted;
    public float fitYawDegrees;
    public Vector3 fitTranslation;
    public List<string> report = new List<string>();

    public Quaternion FitRotation => Quaternion.AngleAxis(fitYawDegrees, Vector3.up);

    /// <summary>Passe un point du repère du téléphone dans celui de la scène (identité tant que non recalé).</summary>
    public Vector3 ToScene(Vector3 phonePoint) =>
        fitted ? FitRotation * phonePoint + fitTranslation : phonePoint;

    public Quaternion ToScene(Quaternion phoneRotation) =>
        fitted ? FitRotation * phoneRotation : phoneRotation;

    public void SetImported(AnchorFile file)
    {
        imported = file ?? new AnchorFile();
        fitted = false;
        fitYawDegrees = 0f;
        fitTranslation = Vector3.zero;
        report.Clear();
        report.Add($"{imported.anchors.Count} ancre(s) importée(s). Appuie sur Recaler.");
    }

    /// <summary>
    /// Calcule la rotation (axe vertical) + translation qui amène les ancres sur leurs spawns, puis écrit dans
    /// chaque enregistrement la pose du spawn dans le repère local de l'ancre. ARCore a toujours l'axe Y
    /// vertical : seule la rotation autour de Y est libre.
    /// </summary>
    public bool Fit(out string error)
    {
        error = null;
        report.Clear();

        if (gameManager == null)
            gameManager = FindFirstObjectByType<GameManager>();
        if (gameManager == null) { error = "GameManager introuvable dans la scène."; return false; }
        if (imported == null || imported.anchors.Count == 0) { error = "Aucune ancre importée."; return false; }

        // Couples (ancre importée, spawn de la scène) appariés par nom d'activité.
        var pairs = new List<(AnchorRecord rec, Transform spawn)>();
        foreach (var slot in gameManager.Anchors)
        {
            AnchorRecord rec = imported.anchors.Find(r => r.label == slot.label);
            if (rec == null || string.IsNullOrWhiteSpace(rec.cloudAnchorId))
            {
                report.Add($"« {slot.label} » : aucune ancre dans le fichier (ignorée).");
                continue;
            }
            if (slot.spawnPoint == null)
            {
                report.Add($"« {slot.label} » : pas de Spawn Point dans le GameManager (ignorée).");
                continue;
            }
            pairs.Add((rec, slot.spawnPoint));
        }
        if (pairs.Count == 0) { error = "Aucune ancre n'a de spawn correspondant (noms d'activités différents ?)."; return false; }

        // Toutes les ancres doivent venir de la même session AR, sinon leurs repères sont indépendants.
        string session = pairs[0].rec.calageSessionId;
        bool sameSession = true;
        foreach (var p in pairs)
            if (string.IsNullOrEmpty(p.rec.calageSessionId) || p.rec.calageSessionId != session)
                sameSession = false;
        if (!sameSession && pairs.Count > 1)
        {
            error = "Les ancres viennent de sessions AR différentes (ou d'un ancien fichier sans pose) : " +
                    "leurs repères ne sont pas comparables. Refais le Calage des ancres en une seule fois, " +
                    "sans fermer l'application.";
            return false;
        }

        // --- ajustement 2D (plan horizontal XZ) : rotation autour de Y + translation, aux moindres carrés
        int n = pairs.Count;
        Vector2 ca = Vector2.zero, cs = Vector2.zero;
        float meanDy = 0f;
        foreach (var p in pairs)
        {
            ca += new Vector2(p.rec.position.x, p.rec.position.z);
            cs += new Vector2(p.spawn.position.x, p.spawn.position.z);
        }
        ca /= n; cs /= n;

        float sumCross = 0f, sumDot = 0f;
        foreach (var p in pairs)
        {
            var a = new Vector2(p.rec.position.x, p.rec.position.z) - ca;
            var s = new Vector2(p.spawn.position.x, p.spawn.position.z) - cs;
            sumCross += a.y * s.x - a.x * s.y;   // composante Y du produit vectoriel 3D (a × s)
            sumDot += a.x * s.x + a.y * s.y;
        }

        float yaw;
        if (n == 1)
        {
            // Un seul point : la position ne donne pas d'orientation, on aligne le cap de l'ancre sur celui du spawn.
            yaw = Mathf.DeltaAngle(pairs[0].rec.rotation.eulerAngles.y, pairs[0].spawn.eulerAngles.y);
            report.Add("Une seule ancre : l'orientation est déduite du cap de l'ancre et du spawn.");
        }
        else
        {
            yaw = Mathf.Atan2(sumCross, sumDot) * Mathf.Rad2Deg;
        }

        Quaternion rot = Quaternion.AngleAxis(yaw, Vector3.up);
        foreach (var p in pairs)
            meanDy += p.spawn.position.y - (rot * p.rec.position).y;
        meanDy /= n;

        Vector3 rotatedCa = rot * new Vector3(ca.x, 0f, ca.y);
        fitYawDegrees = yaw;
        fitTranslation = new Vector3(cs.x - rotatedCa.x, meanDy, cs.y - rotatedCa.z);
        fitted = true;

        // --- décalage de chaque spawn dans le repère local de son ancre recalée
        float worst = 0f;
        foreach (var p in pairs)
        {
            Vector3 anchorPos = ToScene(p.rec.position);
            Quaternion anchorRot = ToScene(p.rec.rotation);
            Quaternion inv = Quaternion.Inverse(anchorRot);

            p.rec.offsetPosition = inv * (p.spawn.position - anchorPos);
            p.rec.offsetRotation = inv * p.spawn.rotation;
            p.rec.hasOffset = true;

            float residual = Vector3.Distance(anchorPos, p.spawn.position);
            worst = Mathf.Max(worst, residual);
            report.Add($"« {p.rec.label} » : écart ancre / spawn = {residual:0.00} m");
        }
        imported.recaled = true;

        report.Add($"Recalage : rotation {yaw:0.0}° autour de Y, {pairs.Count} point(s), écart max {worst:0.00} m.");
        if (n == 2)
            report.Add("Avec 2 ancres seulement, la précision de l'orientation est limitée : 3 ou 4 sont préférables.");
        if (worst > warnResidualMeters)
            report.Add($"Attention : écart max > {warnResidualMeters:0.0} m. Les ancres du terrain ne correspondent pas aux " +
                       "spawns de la scène ; ajuste les spawns (ou refais le Calage) puis relance Recaler.");
        return true;
    }

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        if (imported == null || imported.anchors == null)
            return;

        foreach (var rec in imported.anchors)
        {
            Vector3 pos = ToScene(rec.position);
            Quaternion rot = ToScene(rec.rotation);

            Gizmos.color = fitted ? new Color(0.2f, 1f, 0.4f) : new Color(1f, 0.6f, 0.1f);
            Gizmos.DrawSphere(pos, 0.12f);
            Gizmos.color = Color.red;   Gizmos.DrawRay(pos, rot * Vector3.right * 0.3f);
            Gizmos.color = Color.green; Gizmos.DrawRay(pos, rot * Vector3.up * 0.3f);
            Gizmos.color = Color.blue;  Gizmos.DrawRay(pos, rot * Vector3.forward * 0.3f);
            UnityEditor.Handles.Label(pos + Vector3.up * 0.25f, rec.label);

            if (fitted && gameManager != null)
            {
                var slot = gameManager.Anchors.FirstOrDefaultByLabel(rec.label);
                if (slot != null && slot.spawnPoint != null)
                {
                    Gizmos.color = Color.yellow;
                    Gizmos.DrawLine(pos, slot.spawnPoint.position);
                }
            }
        }
    }
#endif
}

static class AnchorSlotListExtensions
{
    public static GameManager.AnchorSlot FirstOrDefaultByLabel(this IReadOnlyList<GameManager.AnchorSlot> list, string label)
    {
        foreach (var s in list)
            if (s.label == label)
                return s;
        return null;
    }
}
