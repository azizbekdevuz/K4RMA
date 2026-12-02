using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using KarmaPrototype;
[InitializeOnLoad]
static class RainAppearanceVerification
{
    static RainAppearanceVerification() => EditorApplication.update += Run;
    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        EditorApplication.update -= Run;
        string dir=Path.Combine(Path.GetTempPath(),"KarmaSW05Display_a_6aa6c2");
        if(File.Exists(dir+"/hem-result.txt")) return;
        try {
            var frames=KarmaArtResource.Frames("SwordWave/WaveFinal/SwordRain");
            var texture=frames[0].texture;
            var read=typeof(KarmaSwordBodyFrameChecks).GetMethod("ReadPixels",BindingFlags.Static|BindingFlags.NonPublic);
            var pixels=(Color32[])read.Invoke(null,new object[]{texture});
            var bitmap=new Texture2D(texture.width,texture.height,TextureFormat.RGBA32,false);
            try { bitmap.SetPixels32(pixels);bitmap.Apply();File.WriteAllBytes(dir+"/imported.png",bitmap.EncodeToPNG()); } finally { UnityEngine.Object.DestroyImmediate(bitmap); }
            KarmaSwordBodyFrameChecks.CheckRainCoat(frames);
            File.WriteAllText(dir+"/hem-result.txt","PASS");
        } catch(Exception ex){ File.WriteAllText(dir+"/hem-result.txt",ex.ToString()); }
    }
}