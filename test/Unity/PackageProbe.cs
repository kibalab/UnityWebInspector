using System;
using System.IO;
using Kiba.WebInspector.Portable;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

public static class PackageProbe
{
    public static void Run()
    {
        try
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(PortableExporter).Assembly);
            if (package == null || package.source != PackageSource.LocalTarball)
                throw new Exception("Expected a local UPM tarball.");

            var root = new GameObject("Inspector");
            root.AddComponent<InspectorProject>();
            var profile = ScriptableObject.CreateInstance<SurfaceProfile>();
            AssetDatabase.CreateAsset(profile, "Assets/Finish.asset");
            AssetDatabase.SetLabels(profile, new[] { "Finish" });
            PortableExporter.Export(root, Path.GetFullPath("ProjectExport"), profile);

            var shader = Shader.Find("Standard");
            if (!shader) throw new Exception("Missing Standard shader.");
            var material = new Material(shader) { name = "Standard" };
            try { PortableExporter.Export(material, Path.GetFullPath("MaterialExport")); }
            finally { UnityEngine.Object.DestroyImmediate(material); }

            var sample = new GameObject("Speed Limiter");
            sample.AddComponent<SpeedLimiter>();
            PortableExporter.Export(sample, Path.GetFullPath("Export"));
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }
}
