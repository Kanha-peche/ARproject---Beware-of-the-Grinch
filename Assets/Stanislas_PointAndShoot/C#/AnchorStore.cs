using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>Une ancre Cloud enregistrée par la phase Calage.</summary>
[Serializable]
public class AnchorRecord
{
    public string label;
    public string cloudAnchorId;
    public string hostedAtUtc;
    public int ttlDays;
}

/// <summary>Contenu du fichier cloud_anchors.json.</summary>
[Serializable]
public class AnchorFile
{
    public string savedAtUtc;
    public List<AnchorRecord> anchors = new List<AnchorRecord>();
}

/// <summary>
/// Lecture / écriture du JSON des Cloud Anchor IDs.
///
/// - Écriture : persistentDataPath (téléphone). Dans l'éditeur, copie aussi dans
///   Assets/StreamingAssets pour pouvoir le commiter et le partager entre téléphones.
/// - Lecture : le plus récent (savedAtUtc) entre persistentDataPath et StreamingAssets.
/// </summary>
public static class AnchorStore
{
    public const string FileName = "cloud_anchors.json";

    public static string PersistentPath => Path.Combine(Application.persistentDataPath, FileName);
    public static string StreamingPath => Path.Combine(Application.streamingAssetsPath, FileName);

    public static void Save(AnchorFile file)
    {
        file.savedAtUtc = DateTime.UtcNow.ToString("o");
        string json = JsonUtility.ToJson(file, true);
        File.WriteAllText(PersistentPath, json);

#if UNITY_EDITOR
        Directory.CreateDirectory(Application.streamingAssetsPath);
        File.WriteAllText(StreamingPath, json);
        UnityEditor.AssetDatabase.Refresh();
#endif
        Debug.Log("[AnchorStore] JSON enregistré : " + PersistentPath);
    }

    /// <summary>Charge le fichier le plus récent. Le callback reçoit null s'il n'y en a aucun.</summary>
    public static IEnumerator Load(Action<AnchorFile> done)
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

        done(Newest(persistent, streaming));
    }

    static AnchorFile Newest(AnchorFile a, AnchorFile b)
    {
        if (a == null) return b;
        if (b == null) return a;
        return string.CompareOrdinal(a.savedAtUtc, b.savedAtUtc) >= 0 ? a : b;
    }

    static AnchorFile Parse(string json)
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
}
