// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class GillaBuild
{
    public const string WebOutput = "Build/gilla";
    public const string PcOutput = "Build/pc/Gilla.exe";
    public const string PhoneOutput = "Build/phone/gilla";
    public const string IosOutput = "Build/ios";
    private const int IosTextures = 512;
    private const int WebTextures = 512;
    private const int PhoneTextures = 256;
    private const int PartSize = 40 << 20;

    public static bool ForPhone { get; private set; }
    public static bool ForModTest { get; private set; }

    // Mod menu in a browser
    public static void ModTest()
    {
        ForPhone = ForModTest = true;
        try { MakeWeb("Build/modtest/gilla", PhoneTextures, WebGLTextureSubtarget.DXT, 4096); }
        finally { ForPhone = ForModTest = false; }
    }

    [MenuItem("Gilla/Build Web")]
    public static void Web()
    {
        MakeWeb(WebOutput, WebTextures, WebGLTextureSubtarget.DXT, 4096);
    }

    // Goes in gilla/Phone
    [MenuItem("Gilla/Build Web for phones")]
    public static void WebPhone()
    {
        ForPhone = true;
        try { MakeWeb(PhoneOutput, PhoneTextures, WebGLTextureSubtarget.ASTC, 2048); }
        finally { ForPhone = false; }
    }

    private static void MakeWeb(string output, int textures, WebGLTextureSubtarget format, int memory)
    {
        EditorUserBuildSettings.overrideMaxTextureSize = textures;
        EditorUserBuildSettings.webGLBuildSubtarget = format;
        SetTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
        NamedBuildTarget web = NamedBuildTarget.WebGL;
        PlayerSettings.SetIl2CppCodeGeneration(web, Il2CppCodeGeneration.OptimizeSize);
        PlayerSettings.SetManagedStrippingLevel(web, ManagedStrippingLevel.Low);
        PlayerSettings.WebGL.template = "PROJECT:Gilla";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.decompressionFallback = false;
        PlayerSettings.WebGL.nameFilesAsHashes = false;
        PlayerSettings.WebGL.dataCaching = false;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithoutStacktrace;
        PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
        PlayerSettings.WebGL.wasm2023 = true;
        PlayerSettings.WebGL.initialMemorySize = 512;
        PlayerSettings.WebGL.maximumMemorySize = memory;
        PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
        SetWebCode();
        SetBatching(BuildTarget.WebGL);
        GillaLightmapSetup.Apply();

        if (Directory.Exists(output)) Directory.Delete(output, true);
        if (Make(BuildTargetGroup.WebGL, BuildTarget.WebGL, output)) Pack(output);
    }

    [MenuItem("Gilla/Build Windows")]
    public static void Pc()
    {
        EditorUserBuildSettings.overrideMaxTextureSize = 0;
        SetTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
        SetBatching(BuildTarget.StandaloneWindows64);
        GillaLightmapSetup.Apply();
        Make(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64, PcOutput);
    }

    // Needs Xcode afterwards
    [MenuItem("Gilla/Export iOS")]
    public static void Ios()
    {
        EditorUserBuildSettings.overrideMaxTextureSize = IosTextures;
        SetTarget(BuildTargetGroup.iOS, BuildTarget.iOS);
        NamedBuildTarget ios = NamedBuildTarget.iOS;
        PlayerSettings.SetApplicationIdentifier(ios, "com.gilla.iosport");
        PlayerSettings.SetManagedStrippingLevel(ios, ManagedStrippingLevel.Low);
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
        PlayerSettings.iOS.requiresFullScreen = true;
        PlayerSettings.iOS.hideHomeButton = true;
        PlayerSettings.iOS.appleEnableAutomaticSigning = false;
        PlayerSettings.statusBarHidden = true;
        Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Texture2D/Gilla_Icon.png");
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        SetBatching(BuildTarget.iOS);
        GillaLightmapSetup.Apply();
        if (Directory.Exists(IosOutput)) Directory.Delete(IosOutput, true);
        Make(BuildTargetGroup.iOS, BuildTarget.iOS, IosOutput);
    }

    private static void SetTarget(BuildTargetGroup group, BuildTarget target)
    {
        if (EditorUserBuildSettings.activeBuildTarget != target)
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(group, target);
        }
    }

    // Web module only
    private static void SetWebCode()
    {
        Type settings = AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("UnityEditor.WebGL.UserBuildSettings")).FirstOrDefault(t => t != null);
        PropertyInfo code = settings != null ? settings.GetProperty("codeOptimization") : null;
        if (code != null) code.SetValue(null, Enum.Parse(code.PropertyType, "RuntimeSpeed"));
    }

    // Lightmaps need this
    private static void SetBatching(BuildTarget target)
    {
        MethodInfo set = typeof(PlayerSettings).GetMethod("SetBatchingForPlatform",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (set != null) set.Invoke(null, new object[] { target, 0, 0 });
        else Debug.LogWarning("[GillaBuild] couldn't turn static batching off");
    }

    private static bool Make(BuildTargetGroup group, BuildTarget target, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = path,
            target = target,
            targetGroup = group,
            options = BuildOptions.None,
            extraScriptingDefines = ForModTest ? new[] { "GILLA_MODTEST" } : null,
        });
        BuildSummary s = report.summary;
        Debug.Log("[GillaBuild] result=" + s.result + " errors=" + s.totalErrors + " size=" + (s.totalSize >> 20) + "MB time=" + s.totalTime);
        if (s.result == BuildResult.Succeeded) return true;
        foreach (BuildStep step in report.steps)
        {
            foreach (BuildStepMessage m in step.messages)
            {
                if (m.type == LogType.Error || m.type == LogType.Exception) Debug.LogError("[GillaBuild] " + step.name + ": " + m.content);
            }
        }
        if (Application.isBatchMode) EditorApplication.Exit(1);
        return false;
    }

    [Serializable]
    private class Part
    {
        public string name;
        public long size;
        public long packed;
        public int count;
    }

    [Serializable]
    private class Parts
    {
        public string version;
        public List<Part> files = new List<Part>();
    }

    // GitHub caps at 100 MB
    private static void Pack(string root)
    {
        string dir = Path.Combine(root, "Build");
        Parts parts = new Parts { version = DateTime.UtcNow.ToString("yyyyMMddHHmmss") };
        byte[] buffer = new byte[1 << 20];
        foreach (string file in Directory.GetFiles(dir))
        {
            if (file.EndsWith(".loader.js")) continue;
            string zip = file + ".tmp";
            using (FileStream from = File.OpenRead(file))
            using (GZipStream to = new GZipStream(File.Create(zip), System.IO.Compression.CompressionLevel.Optimal)) from.CopyTo(to);
            Part part = new Part { name = Path.GetFileName(file), size = new FileInfo(file).Length, packed = new FileInfo(zip).Length };
            using (FileStream from = File.OpenRead(zip))
            {
                while (from.Position < from.Length)
                {
                    using (FileStream to = File.Create(file + "." + part.count + ".bin"))
                    {
                        while (to.Length < PartSize)
                        {
                            int n = from.Read(buffer, 0, buffer.Length);
                            if (n <= 0) break;
                            to.Write(buffer, 0, n);
                        }
                    }
                    part.count++;
                }
            }
            File.Delete(zip);
            File.Delete(file);
            parts.files.Add(part);
        }
        File.WriteAllText(Path.Combine(dir, "parts.json"), JsonUtility.ToJson(parts));
        Debug.Log("[GillaBuild] packed " + parts.files.Count + " files, " + (parts.files.Sum(p => p.packed) >> 20) + " MB to download");
    }
}
