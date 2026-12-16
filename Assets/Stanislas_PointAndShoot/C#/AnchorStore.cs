using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>Une ancre Cloud enregistrée par la phase Calage (et complétée par le Recaler dans Unity).</summary>
[Serializable]
public class AnchorRecord
{
    public string label;
    public string cloudAnchorId;
    public string hostedAtUtc;
    public int ttlDays;

    [Header("Posée au Calage (repère de la session AR du téléphone)")]
    // Identifie la session AR du Calage : deux ancres de sessions différentes n'ont pas de repère commun
    // et ne peuvent pas être recalées ensemble dans Unity.
    public string calageSessionId;
    public Vector3 position;
    public Quaternion rotation = Quaternion.identity;

    [Header("Écrit par le Recaler (Unity) : pose du spawn dans le repère local de l'ancre")]
    public bool hasOffset;
    public Vector3 offsetPosition;
    public Quaternion offsetRotation = Quaternion.identity;
}

/// <summary>Contenu du fichier ancres.json.</summary>
[Serializable]
public class AnchorFile
{
    public string savedAtUtc;
    /// <summary>Vrai une fois le Recaler fait dans Unity (les décalages des spawns sont renseignés).</summary>
    public bool recaled;
    public List<AnchorRecord> anchors = new List<AnchorRecord>();
}

/// <summary>
/// Lecture / écriture de ancres.json.
///
/// - Calage (téléphone) : écrit dans persistentDataPath/_json/. À récupérer sur le PC (adb pull, ou le bouton
///   « Importer depuis le téléphone » de AnchorRecalibration dans Unity).
/// - Unity : le Recaler écrit le fichier complété dans Assets/StreamingAssets, qui part dans le build.
/// - Jeu : lit le plus récent (savedAtUtc) entre persistentDataPath et StreamingAssets.
/// </summary>
public static class AnchorStore
{
    public const string FileName = "ancres.json";
    /// <summary>Dossier du fichier sur le téléphone : &lt;persistentDataPath&gt;/_json/ancres.json.</summary>
    public const string FolderName = "_json";

    public static string PersistentFolder => Path.Combine(Application.persistentDataPath, FolderName);
    public static string PersistentPath => Path.Combine(PersistentFolder, FileName);
    public static string StreamingPath => Path.Combine(Application.streamingAssetsPath, FileName);

    public static string ToJson(AnchorFile file) => JsonUtility.ToJson(file, true);

    /// <summary>Écriture sur le téléphone (fin de chaque ancre validée au Calage).</summary>
    public static void Save(AnchorFile file)
    {
        file.savedAtUtc = DateTime.UtcNow.ToString("o");
        Directory.CreateDirectory(PersistentFolder);
        File.WriteAllText(PersistentPath, ToJson(file));
        Debug.Log("[AnchorStore] ancres.json enregistré : " + PersistentPath);
    }

    /// <summary>Charge le fichier le plus récent. Le callback reçoit null s'il n'y en a aucun.</summary>
    /// <param name="preferShipped">Jeu : le fichier livré dans StreamingAssets et recalé dans Unity est prioritaire, même si un fichier plus récent traîne sur le téléphone (ex. un Calage sans recalage).</param>
    public static IEnumerator Load(Action<AnchorFile> done, bool preferShipped = false)
    {
        AnchorFile persistent = null;
        if (File.Exists(PersistentPath))
            persistent = Parse(File.ReadAllText(PersistentPath));

        AnchorFile streaming = null;
        string url = StreamingPath;
#if UNITY_ANDROID && !UNITY_EDITOR
        // StreamingAssets est dans l'APK (jar:file://) : lecture via UnityWebRequest.
        using (var req = UnityWebRequest.Get(url))
        {
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
                streaming = Parse(req.downloadHandler.text);
        }
#else
        if (File.Exists(url))
            streaming = Parse(File.ReadAllText(url));
        yield return null;
#endif

        if (preferShipped && streaming != null && streaming.recaled)
            done(streaming);
        else
            done(Newest(persistent, streaming));
    }

    public static AnchorFile Parse(string json)
    {
        try
        {
            var f = JsonUtility.FromJson<AnchorFile>(json);
            return f != null && f.anchors != null ? f : null;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[AnchorStore] JSON illisible : " + e.Message);
            return null;
        }
    }

    static AnchorFile Newest(AnchorFile a, AnchorFile b)
    {
        if (a == null) return b;
        if (b == null) return a;
        return string.CompareOrdinal(a.savedAtUtc, b.savedAtUtc) >= 0 ? a : b;
    }
}
