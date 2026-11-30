using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class ApartmentShowcaseBuild
{
    public const string ScenePath = "Assets/Scenes/Apartment.unity";
    const string Name = "Elevator - Apartment Preview";
    const string SuccessPrefix = "Apartment preview built at ";
    static Task<string> stagingBuild;

    [MenuItem("Horror Game/Build/Apartment Preview (Windows)")]
    public static void Build()
    {
        string project = Path.GetDirectoryName(Application.dataPath);
        if (!Application.isBatchMode && project.Any(character => character > 127))
        {
            CheckBuildReady();
            if (stagingBuild != null) throw new BuildFailedException("An apartment preview build is already running.");
            var editor = EditorApplication.applicationPath;
            stagingBuild = Task.Run(() => BuildFromAsciiPath(project, editor));
            EditorApplication.update += ReportStagedBuild;
            Debug.Log("Building the apartment preview through an isolated English-path copy on G:.");
            return;
        }
        string executable = BuildWindows();
        Debug.Log(SuccessPrefix + executable);
        if (!Application.isBatchMode) EditorUtility.RevealInFinder(executable);
    }

    public static string BuildWindows()
    {
        CheckBuildReady();
        string folder = Path.Combine("G:/Codex/Artifacts/Elevator/Apartment Preview",
            DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        if (Directory.Exists(folder)) throw new BuildFailedException("Build folder already exists: " + folder);
        Directory.CreateDirectory(folder);
        string executable = Path.Combine(folder, Name + ".exe");
        Debug.Log("Building the apartment preview at " + executable);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = executable,
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
            extraScriptingDefines = new[] { ApartmentShowcase.BuildDefine }
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException("Apartment preview build " + report.summary.result + ".");
        return executable;
    }

    static void CheckBuildReady()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || BuildPipeline.isBuildingPlayer)
            throw new BuildFailedException("The editor must be idle to build the apartment preview.");
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            throw new BuildFailedException("Windows 64-bit build support is unavailable.");
    }

    static string BuildFromAsciiPath(string source, string editor)
    {
        // Unity's Input System build linker can fail to read assembly paths containing Chinese characters.
        string staging = Path.Combine("G:/Codex/Temp/ElevatorPreviewStaging", Guid.NewGuid().ToString("N"));
        string project = Path.Combine(staging, "Project");
        Directory.CreateDirectory(project);
        foreach (string folder in new[] { "Assets", "Packages", "ProjectSettings", "Library/Artifacts",
            "Library/ShaderCache", "Library/PackageCache", "Library/BuildPlayerData", "Library/PlayerDataCache" })
        {
            string from = Path.Combine(source, folder);
            if (!Directory.Exists(from)) continue;
            string to = Path.Combine(project, folder);
            int copied = RunHidden("robocopy.exe", $"{Quote(from)} {Quote(to)} /E /MT:16 /R:1 /W:1 /XJ /NFL /NDL /NJH /NJS /NP");
            if (copied >= 8) throw new BuildFailedException("Could not stage " + folder);
        }
        foreach (string cache in new[] { "ArtifactDB", "SourceAssetDB", "LibraryFormatVersion.txt", "ShaderCache.db" })
        {
            var from = Path.Combine(source, "Library", cache);
            if (File.Exists(from)) File.Copy(from, Path.Combine(project, "Library", cache));
        }
        string log = Path.Combine(staging, "build.log");
        int result = RunHidden(editor, $"-batchmode -projectPath {Quote(project)} -executeMethod ApartmentShowcaseBuild.Build -quit -logFile {Quote(log)}");
        if (result != 0) throw new BuildFailedException("Staged Unity build failed. See " + log);
        string line = File.ReadLines(log).LastOrDefault(entry => entry.StartsWith(SuccessPrefix, StringComparison.Ordinal));
        if (line == null) throw new BuildFailedException("Staged Unity did not report an executable. See " + log);
        return line.Substring(SuccessPrefix.Length).Trim();
    }

    static string Quote(string value) => "\"" + value + "\"";

    static int RunHidden(string file, string arguments)
    {
        using (var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden
        }))
        {
            process.WaitForExit();
            return process.ExitCode;
        }
    }

    static void ReportStagedBuild()
    {
        if (!stagingBuild.IsCompleted) return;
        EditorApplication.update -= ReportStagedBuild;
        var completed = stagingBuild;
        stagingBuild = null;
        if (completed.IsFaulted) Debug.LogException(completed.Exception.GetBaseException());
        else
        {
            Debug.Log(SuccessPrefix + completed.Result);
            EditorUtility.RevealInFinder(completed.Result);
        }
    }
}
