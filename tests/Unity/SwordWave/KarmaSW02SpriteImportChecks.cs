#if UNITY_EDITOR
using System;
using KarmaPrototype;
using UnityEditor;
using UnityEngine;

public static class KarmaSW02SpriteImportChecks
{
    public static void CheckSheet(string form)
    {
        string path = "Assets/Arts/SwordWave/" + form + (form == "Wave" ? "/SW02Downcut.png" : "/CastDowncut.png");
        var binding = Resources.Load<KarmaSwordBasicArt>("SwordWave/Cast/" + form);
        if (binding == null || binding.blade == null || binding.idle == null)
            throw new InvalidOperationException("Missing SW02 cast binding: " + form);
        var frames = binding.poses;
        var reference = Resources.Load<KarmaSwordBasicArt>("SwordWave/Cast/Wave");
        if (frames.Length != 16 || binding.sockets.Length != frames.Length || binding.angles.Length != frames.Length)
            throw new InvalidOperationException("Incomplete SW02 cast in " + path);
        for (int i = 0; i < frames.Length; i++)
        {
            var frame = frames[i];
            if (frame == null || frame.name != reference.poses[i].name || AssetDatabase.GetAssetPath(frame) != path
                || frame.pixelsPerUnit <= 0 || binding.angles[i] != reference.angles[i]
                || (i > 0 && string.CompareOrdinal(frames[i - 1].name, frame.name) >= 0)
                || (form == "Wave" && Vector2.Distance(frame.pivot, new Vector2(156, 17)) > .05f))
                throw new InvalidOperationException("Incorrect downcut registration at " + path + ", frame " + i);
        }
    }

    public static void RunBatch()
    {
        try { CheckSheet("Wave"); EditorApplication.Exit(0); }
        catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
    }
}
#endif
