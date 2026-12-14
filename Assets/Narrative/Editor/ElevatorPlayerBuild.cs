using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class ElevatorPlayerBuild
{
    public static string Output=>Path.GetFullPath(Path.Combine(Application.dataPath,
        "../Builds/Playtest/Elevator Horror.exe"));

    [MenuItem("Horror Game/Build/Full Game (Windows, Playtest Shortcuts)")]
    public static void Build()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)
            throw new BuildFailedException("Exit Play Mode and finish compilation before building.");
        var scenes=EditorBuildSettings.scenes.Where(scene=>scene.enabled).Select(scene=>scene.path).ToArray();
        if(scenes.Length==0||scenes[0]!="Assets/Scenes/Main Menu.unity")
            throw new BuildFailedException("The full game must start at Main Menu.");
        foreach(string required in new[]{"Assets/Scenes/Alley.unity","Assets/Scenes/Apartment.unity"})
            if(!scenes.Contains(required))throw new BuildFailedException("Missing gameplay scene: "+required);
        foreach(int night in Enumerable.Range(1,7))
            if(Resources.Load<NightDefinition>("Narrative/Night "+night)==null)
                throw new BuildFailedException("Missing Night "+night+" content.");
        string defines=PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone);
        if(defines.Split(';').Contains(ApartmentShowcase.BuildDefine))
            throw new BuildFailedException("Remove the apartment-showcase define before building the full game.");
        string output=Environment.GetEnvironmentVariable("ELEVATOR_BUILD_OUTPUT");
        if(string.IsNullOrWhiteSpace(output))
        {
            if(Application.isBatchMode)output=Output;
            else
            {
                string directory=Path.GetDirectoryName(Output);
                if(!Directory.Exists(directory))directory=Path.GetDirectoryName(Application.dataPath);
                output=EditorUtility.SaveFilePanel("Save playtest build",directory,"Elevator Horror","exe");
                if(string.IsNullOrWhiteSpace(output))return;
            }
        }
        output=Path.GetFullPath(output);
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
            scenes=scenes,locationPathName=output,target=BuildTarget.StandaloneWindows64,
            targetGroup=BuildTargetGroup.Standalone,
            options=BuildOptions.CompressWithLz4|BuildOptions.DetailedBuildReport,
            extraScriptingDefines=new[]{"ELEVATOR_PLAYTEST_SHORTCUTS"}
        });
        if(report.summary.result!=BuildResult.Succeeded)
            throw new BuildFailedException("Full game build "+report.summary.result+" with "+report.summary.totalErrors+" errors.");
        Debug.Log("Full game built at "+output+" | Main Menu, Nights 1–7 | L, 1 and 5–9, 0, minus shortcuts | "+report.summary.totalSize+" bytes");
    }
}
