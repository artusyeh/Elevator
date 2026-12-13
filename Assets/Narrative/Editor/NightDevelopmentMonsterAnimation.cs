using System;
using UnityEditor;
using UnityEngine;

public sealed partial class NightDevelopmentWindow
{
    int monsterClip=-1,monsterRoute=2,monsterState;
    float monsterPlayback=1,monsterSpeed=1.55f,monsterAngle=-10;
    bool monsterLoop=true;

    void DrawMonsterAnimation()
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Monster Animation and Locomotion",EditorStyles.boldLabel);
        string[] clips=HasshakuDevelopmentPreview.Clips;
        if(monsterClip<0)monsterClip=Mathf.Max(0,Array.IndexOf(clips,"FrenziedSprint"));
        monsterClip=EditorGUILayout.Popup("Animation",Mathf.Clamp(monsterClip,0,clips.Length-1),clips);
        monsterRoute=EditorGUILayout.Popup("Route",monsterRoute,HasshakuDevelopmentPreview.Routes);
        var states=new[]{"Clip","Searching","Threatened","Anticipation"};
        monsterState=EditorGUILayout.Popup("Monster state",monsterState,states);
        monsterPlayback=EditorGUILayout.Slider("Playback speed",monsterPlayback,.15f,2);
        monsterSpeed=EditorGUILayout.Slider("Movement speed",monsterSpeed,.25f,4.6f);
        monsterAngle=EditorGUILayout.Slider("Camera angle",monsterAngle,-80,80);
        monsterLoop=EditorGUILayout.Toggle("Loop",monsterLoop);
        if(!Application.isPlaying)
        {
            if(GUILayout.Button("Enter Play Mode"))EditorApplication.EnterPlaymode();
            return;
        }
        if(!string.IsNullOrEmpty(HasshakuDevelopmentPreview.Status))
            EditorGUILayout.LabelField(HasshakuDevelopmentPreview.Status,EditorStyles.wordWrappedLabel);
        using(new EditorGUI.DisabledScope(GameTransitions.Busy))
        {
            if(GUILayout.Button("Night 3 · Alley crossing"))StoryDirector.EnsureRuntime()?.StartDevelopmentPreview(3,"N3-02",1,0,"arrival");
            if(GUILayout.Button("Night 7 · Doorway entry"))HasshakuDevelopmentPreview.LaunchIntrusion(2);
            if(GUILayout.Button("Night 7 · Ceiling to elevator"))HasshakuDevelopmentPreview.LaunchIntrusion(3);
            if(GUILayout.Button("Night 7 · Confined capture"))HasshakuDevelopmentPreview.LaunchIntrusion(4);
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("B1 · Slow wall straddle"))Surface("WallStraddle",.65f);
                if(GUILayout.Button("Fast straddle"))Surface("WallStraddle",1.94f);
            }
            if(GUILayout.Button("B1 · Ground → wall → ceiling"))Surface("WallToCeiling",1.05f);
            if(GUILayout.Button("Play continuous multi-floor pursuit"))StartPursuit(0);
            if(GUILayout.Button("Play descending pursuit"))StartPursuit(1);
            if(GUILayout.Button("Play animation / route"))Launch(false);
            if(GUILayout.Button("Preview first-person capture"))Launch(true);
        }

        void Surface(string name,float speed)
        {
            monsterClip=Array.IndexOf(clips,name);
            monsterRoute=5;
            monsterSpeed=speed;
            monsterState=0;
            monsterPlayback=1;
            Launch(false);
        }

        void Launch(bool capture)
        {
            if(!HasshakuDevelopmentPreview.Launch(clips[monsterClip],monsterRoute,states[monsterState],
                   monsterPlayback,monsterSpeed,monsterAngle,monsterLoop,capture))
                ShowNotification(new GUIContent("Wait for the previous preview to finish."));
        }
    }
}
