using UnityEditor;
using UnityEngine;

public sealed class PresentationDevelopment : EditorWindow
{
    int reached=1,completed=0, action;
    readonly string[] actions={"Idle","SlowWalk","BendDown","StraightenUp","HeadTilt"};
    Animator preview;

    [MenuItem("Horror Game/Presentation/Development")]
    static void Open()=>GetWindow<PresentationDevelopment>("Presentation");

    void OnGUI()
    {
        if(!EditorApplication.isPlaying)
        {
            EditorGUILayout.HelpBox("Open Main Menu and enter Play Mode to preview the presentation.",MessageType.Info);
            return;
        }
        var theme=PresentationTheme.Current;
        var backdrop=FindFirstObjectByType<MenuBackdrop>();
        if(backdrop!=null&&theme!=null)
        {
            reached=EditorGUILayout.IntSlider("Reached night",reached,1,7);
            completed=EditorGUILayout.IntSlider("Completed nights",completed,0,7);
            string id=MenuBackdrop.ChooseId(theme,reached,completed,.97f);
            if(GUILayout.Button("Preview progression selection"))backdrop.Preview(id);
            foreach(var shot in theme.backgrounds)
                if(GUILayout.Button(shot.id))backdrop.Preview(shot.id);
        }
        foreach(LoadingStyle style in System.Enum.GetValues(typeof(LoadingStyle)))
            if(GUILayout.Button("Preview "+style))GameTransitions.Preview(style,reached,completed);
        var story=StoryDirector.Active;
        if(story!=null)
        {
            if(GUILayout.Button("Store temporary retry"))story.SaveCheckpoint();
            if(GUILayout.Button("Reload temporary retry"))story.LoadCheckpoint();
            if(GUILayout.Button("Spawn character preview"))
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(HasshakuImport.PrefabPath);
                if(prefab!=null&&Camera.main!=null)
                {
                    var eye=Camera.main.transform;
                    var point=eye.position+Vector3.ProjectOnPlane(eye.forward,Vector3.up).normalized*3.4f;
                    if(Physics.Raycast(point+Vector3.up*2,Vector3.down,out var hit,6,~0,QueryTriggerInteraction.Ignore))point=hit.point;
                    var facing=Vector3.ProjectOnPlane(eye.position-point,Vector3.up);
                    if(preview!=null)Destroy(preview.transform.root.gameObject);
                    var actor=Instantiate(prefab,point,Quaternion.LookRotation(facing));
                    preview=actor.GetComponentInChildren<Animator>();
                }
            }
            action=EditorGUILayout.Popup("Character action",action,actions);
            if(preview!=null&&GUILayout.Button("Play character action"))preview.Play(actions[action],0,0);
        }
    }
}
