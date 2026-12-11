using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Visible audit support using ordinary keyboard/mouse input, never direct gameplay mutation.
// Opt-in requires an isolated checkpoint directory and an explicit command file.
[InitializeOnLoad]
public static class LateFlowAudit
{
    static readonly string DirectoryPath=Path.GetFullPath(".utmp/late-audit");
    static double nextSample;
    static double releaseAt;
    static bool releaseKeys,releaseMouse;
    static double roomPhotoAt;
    static Keyboard auditKeyboard;
    static Mouse auditMouse;
    static readonly System.Collections.Generic.List<InputDevice> pausedDevices=new();
    static LateFlowAudit()
    {
        EditorApplication.update+=Tick;InputSystem.onBeforeUpdate+=InputTick;
        EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.ExitingPlayMode)RestoreInput();};
    }
    static void IsolateInput()
    {
        if(auditKeyboard?.added==true&&auditMouse?.added==true)return;
        foreach(var device in InputSystem.devices.ToArray())
            if(device.enabled&&(device is Keyboard||device is Mouse))
            {pausedDevices.Add(device);InputSystem.DisableDevice(device);}
        auditKeyboard=InputSystem.AddDevice<Keyboard>("LateAuditKeyboard");
        auditMouse=InputSystem.AddDevice<Mouse>("LateAuditMouse");
        auditKeyboard.MakeCurrent();auditMouse.MakeCurrent();
    }
    static void RestoreInput()
    {
        if(auditKeyboard?.added==true)InputSystem.RemoveDevice(auditKeyboard);
        if(auditMouse?.added==true)InputSystem.RemoveDevice(auditMouse);
        auditKeyboard=null;auditMouse=null;
        foreach(var device in pausedDevices)if(device.added)InputSystem.EnableDevice(device);
        pausedDevices.Clear();
    }

    static void Tick()
    {
        string isolated=Environment.GetEnvironmentVariable("ELEVATOR_EDITOR_CHECKPOINT_DIRECTORY");
        if(string.IsNullOrWhiteSpace(isolated)||
            !Path.GetFullPath(isolated).StartsWith(DirectoryPath+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return;
        if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        string commandPath=Path.Combine(DirectoryPath,"command.txt");
        if(File.Exists(commandPath))
        {
            string command=File.ReadAllText(commandPath).Trim();
            File.Delete(commandPath);
            if(command=="start")StartVisible();
            if(command=="room000-photo")
            {
                SessionState.SetBool("LateAudit.RoomPhoto",true);
                if(Application.isPlaying)StoryDirector.EnsureRuntime()?.StartDevelopmentPreview(5,"N5-000",1,0,"work",false);
                else
                {
                    const string request="Elevator.StoryDevelopment.Preview";
                    SessionState.SetInt(request,5);
                    SessionState.SetString(request+".event","N5-000");
                    SessionState.SetInt(request+".stage",1);
                    SessionState.SetString(request+".beat","work");
                    SessionState.SetBool(request+".continue",false);
                    StartVisible();
                }
            }
            if(command=="checks"&&!Application.isPlaying)
                File.WriteAllText(Path.Combine(DirectoryPath,"checks.txt"),NarrativeFlowChecks.Run());
            if(command=="author-corrections"&&!Application.isPlaying)LateCampaignCorrections.Apply();
            if(command=="refresh"&&!Application.isPlaying)AssetDatabase.Refresh();
            if(command=="stop")EditorApplication.ExitPlaymode();
            if(command=="focus")
            {
                var game=EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
                game.maximized=true;
                game.Focus();
            }
            if(command=="capture"&&Application.isPlaying)
                ScreenCapture.CaptureScreenshot(Path.Combine(DirectoryPath,"game.png"));
            if(command=="inspect-room"&&Application.isPlaying)InspectRoom();
            if(command=="inspect-targets"&&Application.isPlaying)
            {
                var targetPlayer=InteractionScanner.Active;
                var targets=UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                    .Where(item=>item is IInteractionTarget&&targetPlayer!=null&&Vector3.Distance(item.transform.position,targetPlayer.transform.position)<9)
                    .Select(item=>item.name+" | "+((IInteractionTarget)item).InteractionPrompt+" | "+item.transform.position.ToString("F2"));
                File.WriteAllLines(Path.Combine(DirectoryPath,"targets.txt"),targets);
            }
            if(command.StartsWith("record ")&&Application.isPlaying)
                LateAuditRecording.Begin(Path.Combine(DirectoryPath,Path.GetFileName(command.Substring(7))+".mp4"));
            if(command=="record-stop")LateAuditRecording.Finish();
        }
        if(!Application.isPlaying)return;
        IsolateInput();
        if(SessionState.GetBool("LateAudit.RoomPhoto",false)&&!GameTransitions.Busy&&
            GameObject.Find("Room 000 physical doorway")!=null)
        {
            InteractionScanner.Active?.GetComponentInChildren<PhoneControls>(true)?.SetFlashlight(true);
            if(roomPhotoAt==0)roomPhotoAt=EditorApplication.timeSinceStartup+2;
            if(EditorApplication.timeSinceStartup>=roomPhotoAt)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(DirectoryPath,"Room-000-current.png"));
                SessionState.EraseBool("LateAudit.RoomPhoto");
                roomPhotoAt=0;
            }
        }
        EditorApplication.QueuePlayerLoopUpdate();
        Application.runInBackground=true;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        if(EditorApplication.timeSinceStartup<nextSample)return;
        nextSample=EditorApplication.timeSinceStartup+.25;
        var story=StoryDirector.Active;
        var player=InteractionScanner.Active;
        var lift=UnityEngine.Object.FindFirstObjectByType<ElevatorController>();
        var snapshot=new Sample {
            utc=DateTime.UtcNow.ToString("O"), time=Time.time, scale=Time.timeScale,width=Screen.width,height=Screen.height,
            scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,
            night=story?.state?.night??0, step=story?.CurrentId, stage=story?.DevelopmentStage,
            position=player!=null?player.transform.position:Vector3.zero,
            eyes=player?.eyes!=null?player.eyes.transform.position:Vector3.zero,
            forward=player?.eyes!=null?player.eyes.transform.forward:Vector3.zero,
            prompt=player?.FocusedTarget?.InteractionPrompt, phone=player?.phoneOpen==true,
            document=player?.documentOpen==true, cinematic=player?.cutscenePlaying==true,
            dialogue=story?.Dialogue?.CurrentId, dead=story?.FatalSequenceActive==true,
            monster=story?.DevelopmentMonsterInspection,
            office=story?.state?.officeDesk==null?null:JsonUtility.ToJson(story.state.officeDesk),
            officeAvailable=story?.OfficeEncounterAvailable==true,
            tasks=story?.state?.tasks.Select(x=>x.id+"="+x.value).ToArray(),
            signals=story?.state?.signals.ToArray(), floor=lift!=null?lift.currentFloor:0,
            liftMoving=lift!=null&&lift.Moving, liftDoors=lift!=null?lift.DoorAmount:0
        };
        string json=JsonUtility.ToJson(snapshot);
        File.WriteAllText(Path.Combine(DirectoryPath,"state.json"),json);
        File.AppendAllText(Path.Combine(DirectoryPath,"observations.jsonl"),json+Environment.NewLine);
    }

    static void InspectRoom()
    {
        var root=GameObject.Find("Room 000 physical doorway");
        if(root==null)return;
        var report=new System.Text.StringBuilder("Current Room 000 geometry (development inspection)\n");
        foreach(var box in root.GetComponentsInChildren<BoxCollider>(true))
        {
            report.AppendLine(box.name+" "+box.transform.position+" rotation="+box.transform.eulerAngles);
            var scale=box.transform.lossyScale;
            var centre=box.transform.TransformPoint(box.center);
            var extents=Vector3.Scale(box.size*.5f,scale);
            foreach(var other in Physics.OverlapBox(centre,extents,box.transform.rotation,~0,QueryTriggerInteraction.Ignore))
            {
                if(other.transform.IsChildOf(root.transform))continue;
                if(Physics.ComputePenetration(box,box.transform.position,box.transform.rotation,
                    other,other.transform.position,other.transform.rotation,out _,out float depth)&&depth>.005f)
                    report.AppendLine("OVERLAP: "+box.name+" / "+other.name+" depth="+depth);
            }
        }
        File.WriteAllText(Path.Combine(DirectoryPath,"room-geometry.txt"),report.ToString());
    }

    static void InputTick()
    {
        if(!Application.isPlaying||InputState.currentUpdateType!=InputUpdateType.Dynamic||
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ELEVATOR_EDITOR_CHECKPOINT_DIRECTORY")))return;
        if(releaseAt>0&&EditorApplication.timeSinceStartup>=releaseAt)
        {
            if(releaseKeys&&Keyboard.current!=null)InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());
            if(releaseMouse&&Mouse.current!=null)
                InputSystem.QueueStateEvent(Mouse.current,new MouseState{position=Mouse.current.position.ReadValue()});
            releaseAt=0;releaseKeys=false;releaseMouse=false;
        }
        string inputPath=Path.Combine(DirectoryPath,"input.json");
        if(File.Exists(inputPath))
        {
            var input=JsonUtility.FromJson<InputCommand>(File.ReadAllText(inputPath));
            File.Delete(inputPath);
            if(input.keys!=null&&Keyboard.current!=null)
            {
                InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(input.keys.Select(key=>(Key)Enum.Parse(typeof(Key),key,true)).ToArray()));
                releaseKeys=true;
            }
            if(input.click&&Mouse.current!=null)
            {
                InputSystem.QueueStateEvent(Mouse.current,new MouseState{position=new Vector2(input.x,input.y)}.WithButton(MouseButton.Left));
                releaseMouse=true;
            }
            if(Mouse.current!=null&&(input.dx!=0||input.dy!=0))
                InputSystem.QueueDeltaStateEvent(Mouse.current.delta,new Vector2(input.dx,input.dy));
            releaseAt=EditorApplication.timeSinceStartup+Mathf.Clamp(input.hold,.08f,30);
        }
    }

    [MenuItem("Horror Game/Narrative/Start isolated visible Night 5 audit")]
    public static void StartVisible()
    {
        string isolated=Environment.GetEnvironmentVariable("ELEVATOR_EDITOR_CHECKPOINT_DIRECTORY");
        if(Application.isPlaying||string.IsNullOrWhiteSpace(isolated)||
            !Path.GetFullPath(isolated).StartsWith(DirectoryPath+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Launch the editor with an isolated late-audit save directory first.");
        // Only unlock the beginning of Night 5 in a new audit save; never modify an existing save.
        if(!GameProgress.TryRead(out _))
        {
            if(!GameProgress.NewGame())throw new IOException("Cannot create audit save.");
            for(int night=1;night<5;night++)
                if(!GameProgress.Finish(night,Array.Empty<string>()))throw new IOException("Cannot prepare chapter access.");
        }
        EditorSceneManager.OpenScene("Assets/Scenes/Main Menu.unity");
        EditorApplication.EnterPlaymode();
        EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor")).Focus();
    }

    [Serializable] sealed class Sample
    {
        public string utc,scene,step,stage,prompt,dialogue,monster,office;
        public int night,floor,width,height;
        public float time,scale,liftDoors;
        public Vector3 position,eyes,forward;
        public bool phone,document,cinematic,dead,liftMoving,officeAvailable;
        public string[] tasks,signals;
    }
    [Serializable] sealed class InputCommand
    {
        public string[] keys;
        public float hold=.15f,x,y,dx,dy;
        public bool click;
    }
}
