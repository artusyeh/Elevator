using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(200)]
[DisallowMultipleComponent]
public sealed class InteractionScanner : MonoBehaviour
{
    public static InteractionScanner Active { get; private set; }
    public static event System.Action<IInteractionTarget> Interacted;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetEvents(){Interacted=null;}
    public Camera eyes;
    [Min(.1f)] public float interactionDistance=2.7f;
    public LayerMask detectionMask=~0;
    [Header("Visibility and input gates")]
    public bool menuOpen;
    public bool cutscenePlaying;
    public bool documentOpen;
    public bool phoneOpen;
    int ignoreInputFrame=-1;
    public void IgnoreInputThisFrame(){ignoreInputFrame=Time.frameCount;}
    public IInteractionTarget FocusedTarget { get; private set; }
    public bool DoorKnockFocused { get; private set; }
    internal bool KnockPromptIsPrimary=>DoorKnockFocused&&
        (FocusedTarget==null||FocusedTarget.InteractionPrompt.StartsWith("Knock",System.StringComparison.Ordinal));
    bool GameplayInputAvailable=>isActiveAndEnabled&&eyes!=null&&eyes.isActiveAndEnabled&&eyes==Camera.main&&
        (walker==null||walker.isActiveAndEnabled)&&Time.timeScale>0&&
        !menuOpen&&!cutscenePlaying&&!documentOpen&&!phoneOpen&&!GameTransitions.Busy&&
        (StoryDirector.DialogueRestrictions & DialogueControls.Interaction)==0;
    public bool UiVisible=>GameplayInputAvailable&&Cursor.lockState==CursorLockMode.Locked;
    readonly RaycastHit[] buffer=new RaycastHit[32];
    AlleyStudy.AlleyWalker walker;
    float nextKnockTime;
    void Awake(){walker=GetComponent<AlleyStudy.AlleyWalker>();}
    void OnEnable(){Active=this;}
    void OnDisable(){if(Active==this)Active=null;FocusedTarget=null;}
    public void SetMenuOpen(bool value){menuOpen=value;if(value)FocusedTarget=null;}
    public void SetCutscenePlaying(bool value){cutscenePlaying=value;if(value)FocusedTarget=null;}
    public void SetDocumentOpen(bool value){documentOpen=value;if(value)FocusedTarget=null;}
    public IInteractionTarget Probe(Ray ray,float maximumDistance=-1)
    {
        float limit=maximumDistance>0?Mathf.Min(maximumDistance,interactionDistance):interactionDistance;
        var closest=NearestHit(ray,limit,false);
        if(closest.collider==null)return null;
        foreach(var component in closest.collider.GetComponentsInParent<MonoBehaviour>())
        {
            if(!component.isActiveAndEnabled||!(component is IInteractionTarget target))continue;
            if(closest.distance<=Mathf.Min(limit,target.InteractionRange)&&target.CanInteract(this))return target;
        }
        return null;
    }
    RaycastHit NearestHit(Ray ray,float limit,bool solidOnly)
    {
        var triggers=solidOnly?QueryTriggerInteraction.Ignore:QueryTriggerInteraction.Collide;
        int count=Physics.RaycastNonAlloc(ray,buffer,limit,detectionMask,triggers);
        // NonAlloc can return an arbitrary subset when full, so never trust a saturated buffer for occlusion.
        var hits=count==buffer.Length?Physics.RaycastAll(ray,limit,detectionMask,triggers):buffer;
        if(hits!=buffer)count=hits.Length;
        RaycastHit closest=default;float distance=float.MaxValue;
        for(int i=0;i<count;i++)
        {
            var hit=hits[i];if(hit.collider==null||hit.collider.transform.IsChildOf(transform))continue;
            if(hit.collider.isTrigger&&(!hit.collider.TryGetComponent<NightTwoInteraction>(out var prompt)||!prompt.CanInteract(this)))continue;
            if(walker!=null&&walker.seated&&hit.collider.GetComponentInParent<ChairSeat>()?.IsOccupied==true)continue;
            if(hit.distance<distance){distance=hit.distance;closest=hit;}
        }
        return closest;
    }
    Component ProbeKnock(Ray ray,out Vector3 point)
    {
        var hit=NearestHit(ray,Mathf.Min(2.2f,interactionDistance),true);
        point=hit.point;
        var surface=hit.collider;
        if(surface==null)return null;
        var room=surface.GetComponentInParent<RoomAccessLock>()??surface.GetComponentInParent<RoomDoorHandle>()?.roomLock;
        if(room!=null)return room.isActiveAndEnabled&&room.CanKnockOnDoor?room:null;
        var home=surface.GetComponentInParent<NpcHomeDoor>();
        if(home!=null)return home.isActiveAndEnabled&&home.IsShut?home:null;
        var stair=surface.GetComponentInParent<StairAccessDoor>();
        if(stair!=null)return stair.isActiveAndEnabled&&!stair.open?stair:null;
        var maintenance=surface.GetComponentInParent<MaintenanceDoor>();
        if(maintenance!=null)return maintenance.isActiveAndEnabled&&!maintenance.open?maintenance:null;
        var gate=surface.GetComponentInParent<RoomGateLatch>();
        if(gate!=null)return gate.isActiveAndEnabled&&!gate.open?gate:null;
        var sliding=surface.GetComponentInParent<SlidingDoors>();
        if(sliding!=null)return sliding.isActiveAndEnabled&&!sliding.open?sliding:null;
        if(surface.name!="Door Leaf")return null;
        for(var part=surface.transform.parent;part!=null;part=part.parent)
            if(part.name=="Apartment Door")return part;
        return null;
    }
    bool UseKnock(Ray ray)
    {
        if(Time.unscaledTime<nextKnockTime)return false;
        var door=ProbeKnock(ray,out var point);
        if(door==null)return false;
        nextKnockTime=Time.unscaledTime+.65f;
        DoorInteractionAudio.Play(door,DoorSound.Knock,point);
        if(StoryDirector.Active?.TrackFirstNightDoorKnock(door)==true)return true;
        if(door is RoomAccessLock room)room.Knock(this);
        else if(door is NpcHomeDoor home)home.Interact(this);
        return true;
    }
    static void PlayKnockIfPrompted(IInteractionTarget target)
    {
        if(target is Component door&&target.InteractionPrompt.StartsWith("Knock",System.StringComparison.Ordinal))
            DoorInteractionAudio.Play(door,DoorSound.Knock);
    }
    public void RefreshFocus()
    {
        if(!UiVisible){FocusedTarget=null;DoorKnockFocused=false;return;}
        var ray=new Ray(eyes.transform.position,eyes.transform.forward);
        FocusedTarget=ResolveTarget(ray,-1,false);
        DoorKnockFocused=ProbeKnock(ray,out _)!=null;
    }
    IInteractionTarget ResolveTarget(Ray ray,float maximumDistance,bool elevatorOnly)
    {
        var target=Probe(ray,maximumDistance);
        if(target!=null||elevatorOnly)return target;
        var lightFault=StoryDirector.Active?.Binding("light.fault")?.lightFault;
        return lightFault!=null?lightFault.NearbyInspection(this):null;
    }
    public bool TryInteract(Ray ray,float maximumDistance=-1,bool elevatorOnly=false)
    {
        if(!UiVisible)return false;
        return UseTarget(ray,maximumDistance,elevatorOnly);
    }
#if UNITY_EDITOR
    // A headless editor has no game window in which to lock the OS cursor.
    public bool TryInteractInBatchTest(Ray ray) =>
        Application.isBatchMode&&GameplayInputAvailable&&UseTarget(ray,-1,false);
    public bool TryKnockInEditorTest(Ray ray,string expectedRoom=null) =>
        GameplayInputAvailable&&(expectedRoom==null||(ProbeKnock(ray,out _) as RoomAccessLock)?.roomNumber==expectedRoom)&&UseKnock(ray);
#endif
    bool UseTarget(Ray ray,float maximumDistance,bool elevatorOnly)
    {
        var target=ResolveTarget(ray,maximumDistance,elevatorOnly);if(target==null||(elevatorOnly&&!(target is ElevatorButton)))return false;
        PlayKnockIfPrompted(target);target.Interact(this);Interacted?.Invoke(target);return true;
    }
    public bool InteractFocused()
    {
        RefreshFocus();if(FocusedTarget==null)return false;
        var target=FocusedTarget;PlayKnockIfPrompted(target);target.Interact(this);Interacted?.Invoke(target);return true;
    }
    void LateUpdate()
    {
        if(ignoreInputFrame==Time.frameCount)return;
        RefreshFocus();
        if(DoorKnockFocused&&Keyboard.current!=null&&Keyboard.current.qKey.wasPressedThisFrame)
        {
            UseKnock(new Ray(eyes.transform.position,eyes.transform.forward));
            return;
        }
        if(FocusedTarget==null)return;
        bool use=Keyboard.current!=null&&Keyboard.current.eKey.wasPressedThisFrame;
        bool click=FocusedTarget is ElevatorButton&&Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame;
        if(use||click)InteractFocused();
    }
}
