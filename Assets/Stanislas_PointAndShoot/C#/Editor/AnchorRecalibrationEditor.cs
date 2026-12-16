using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>Boutons Importer / Recaler / Enregistrer de AnchorRecalibration.</summary>
[CustomEditor(typeof(AnchorRecalibration))]
public class AnchorRecalibrationEditor : Editor
{
    string lastMessage;
    MessageType lastType = MessageType.None;

    public override void OnInspectorGUI()
    {
        var tool = (AnchorRecalibration)target;

        EditorGUILayout.HelpBox(
            "1. Importer ancres.json (écrit par le Calage sur le téléphone).\n" +
            "2. Recaler : les ancres sont amenées sur les spawns de la scène.\n" +
            "3. Enregistrer : écrit Assets/StreamingAssets/ancres.json (inclus dans le build).",
            MessageType.Info);

        DrawDefaultInspector();
        EditorGUILayout.Space();

        EditorGUILayout.LabelField("1. Importer", EditorStyles.boldLabel);
        if (GUILayout.Button("Importer depuis le téléphone (adb pull)"))
            ImportFromPhone(tool);
        if (GUILayout.Button("Importer un fichier ancres.json..."))
            ImportFromFile(tool);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("2. Recaler", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(tool.imported == null || tool.imported.anchors.Count == 0))
        {
            if (GUILayout.Button("Recaler les ancres sur les spawns"))
            {
                Undo.RecordObject(tool, "Recaler les ancres");
                bool ok = tool.Fit(out string error);
                EditorUtility.SetDirty(tool);
                SceneView.RepaintAll();
                Show(ok ? string.Join("\n", tool.report) : error, ok ? MessageType.Info : MessageType.Error);
            }
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("3. Enregistrer", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(!tool.fitted))
        {
            if (GUILayout.Button("Enregistrer dans Assets/StreamingAssets/ancres.json"))
                Save(tool);
        }

        if (tool.report != null && tool.report.Count > 0 && string.IsNullOrEmpty(lastMessage))
            EditorGUILayout.HelpBox(string.Join("\n", tool.report), MessageType.None);
        if (!string.IsNullOrEmpty(lastMessage))
            EditorGUILayout.HelpBox(lastMessage, lastType);
    }

    void Show(string message, MessageType type)
    {
        lastMessage = message;
        lastType = type;
        if (type == MessageType.Error) Debug.LogError("[AnchorRecalibration] " + message);
        else Debug.Log("[AnchorRecalibration] " + message);
    }

    // ------------------------------------------------------------------ import

    void ImportFromPhone(AnchorRecalibration tool)
    {
        string adb = FindAdb();
        if (adb == null)
        {
            Show("adb introuvable dans l'installation d'Unity (module Android). Utilise « Importer un fichier ».", MessageType.Error);
            return;
        }

        string package = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
        string remote = $"/sdcard/Android/data/{package}/files/{AnchorStore.FolderName}/{AnchorStore.FileName}";
        string temp = Path.Combine(Path.GetTempPath(), "ancres_import_" + Guid.NewGuid().ToString("N") + ".json");

        string output = RunAdb(adb, $"pull \"{remote}\" \"{temp}\"", out bool ok);
        if (!ok || !File.Exists(temp))
        {
            Show("adb pull a échoué. Vérifie que le téléphone est branché (débogage USB) et que le Calage a " +
                 $"enregistré au moins une ancre.\nFichier visé : {remote}\n{output}", MessageType.Error);
            return;
        }

        ImportText(tool, File.ReadAllText(temp), "téléphone");
        File.Delete(temp);
    }

    void ImportFromFile(AnchorRecalibration tool)
    {
        string path = EditorUtility.OpenFilePanel("Choisir ancres.json", "", "json");
        if (string.IsNullOrEmpty(path))
            return;
        ImportText(tool, File.ReadAllText(path), path);
    }

    void ImportText(AnchorRecalibration tool, string json, string source)
    {
        AnchorFile file = AnchorStore.Parse(json);
        if (file == null || file.anchors.Count == 0)
        {
            Show($"Fichier illisible ou sans ancre ({source}).", MessageType.Error);
            return;
        }

        Undo.RecordObject(tool, "Importer ancres.json");
        tool.SetImported(file);
        EditorUtility.SetDirty(tool);
        SceneView.RepaintAll();
        Show($"{file.anchors.Count} ancre(s) importée(s) depuis {source}. Elles s'affichent en orange dans la " +
             "vue Scene (repère du téléphone). Appuie sur Recaler.", MessageType.Info);
    }

    // ------------------------------------------------------------------ enregistrement

    void Save(AnchorRecalibration tool)
    {
        tool.imported.recaled = true;
        tool.imported.savedAtUtc = DateTime.UtcNow.ToString("o");

        Directory.CreateDirectory(Application.streamingAssetsPath);
        File.WriteAllText(AnchorStore.StreamingPath, AnchorStore.ToJson(tool.imported));
        AssetDatabase.Refresh();
        EditorUtility.SetDirty(tool);

        Show($"Enregistré : {AnchorStore.StreamingPath}\nRefais un build pour l'embarquer dans l'application.",
             MessageType.Info);
    }

    // ------------------------------------------------------------------ adb

    static string FindAdb()
    {
        string root = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "AndroidPlayer",
            "SDK", "platform-tools");
        foreach (string name in new[] { "adb.exe", "adb" })
        {
            string path = Path.Combine(root, name);
            if (File.Exists(path))
                return path;
        }
        return null;
    }

    static string RunAdb(string adb, string args, out bool ok)
    {
        try
        {
            var psi = new ProcessStartInfo(adb, args)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using (var p = Process.Start(psi))
            {
                if (!p.WaitForExit(20000))
                {
                    try { p.Kill(); } catch { /* déjà terminé */ }
                    ok = false;
                    return "adb ne répond pas (délai dépassé).";
                }
                ok = p.ExitCode == 0;
                return (p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd()).Trim();
            }
        }
        catch (Exception e)
        {
            ok = false;
            return e.Message;
        }
    }
}
