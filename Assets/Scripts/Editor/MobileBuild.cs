using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Menu FSIM > Gerar APK: ajusta o projeto para Android e gera Builds/FSIM.apk com a cena aberta.</summary>
public static class MobileBuild
{
    const string Output = "Builds/FSIM.apk";
    const string ApplicationId = "com.fsim.simulator";

    [MenuItem("FSIM/Gerar APK")]
    public static void BuildFromMenu()
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
        {
            EditorUtility.DisplayDialog("Falta o suporte a Android",
                "No Unity Hub: Installs > engrenagem da versão " + Application.unityVersion + " > Add modules > Android Build Support, " +
                "com OpenJDK e Android SDK & NDK Tools. Depois feche e abra a Unity.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Scene scene = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(scene.path))
        {
            EditorUtility.DisplayDialog("Cena não salva", "Salve a cena em Assets/Scenes antes de gerar o APK.", "OK");
            return;
        }

        BuildReport report = Build(scene.path);
        if (report.summary.result == BuildResult.Succeeded) EditorUtility.RevealInFinder(Output);
        else EditorUtility.DisplayDialog("O APK não foi gerado", "Veja os erros no Console.", "OK");
    }

    /// <summary>Pela linha de comando: -executeMethod MobileBuild.BuildFromCommandLine -scene Assets/Scenes/Jogo.unity</summary>
    public static void BuildFromCommandLine()
    {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-scene");
        string scene = index >= 0 ? args[index + 1] : EditorBuildSettings.scenes.First(s => s.enabled).path;
        EditorApplication.Exit(Build(scene).summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    static BuildReport Build(string scene)
    {
        // A URP decide quais recursos entram pela plataforma ativa; com outra ativa, a imagem sai quebrada no celular.
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        Configure();
        Directory.CreateDirectory(Path.GetDirectoryName(Output));
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { scene },
            locationPathName = Output,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.CompressWithLz4HC
        });
        Debug.Log($"APK: {report.summary.result}, {report.summary.totalSize / 1048576f:F0} MB, {report.summary.totalTime:mm\\:ss}");
        return report;
    }

    static void Configure()
    {
        NamedBuildTarget android = NamedBuildTarget.Android;
        if (PlayerSettings.GetApplicationIdentifier(android).Contains("unity.template")) PlayerSettings.SetApplicationIdentifier(android, ApplicationId);
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

        // Só deitado, e usando a tela inteira (o SafeArea afasta os controles do recorte).
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.Android.renderOutsideSafeArea = true;

        PlayerSettings.enableFrameTimingStats = true; // tempos de CPU e GPU para o PerformanceTest

        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
        AssetDatabase.SaveAssets();
    }
}
