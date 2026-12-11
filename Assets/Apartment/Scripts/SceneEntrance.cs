using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed class SceneEntrance : MonoBehaviour, IInteractionTarget
{
    public string destination;
    public Vector3 arrivalPosition;
    public Vector3 arrivalRotation;
    public string prompt="Enter";
    public string interactionVerb="Open";
    [Min(.1f)] public float interactionRange=2.7f;
    public string InteractionPrompt=>interactionVerb;
    public float InteractionRange=>interactionRange;
    public bool CanInteract(InteractionScanner source)=>isActiveAndEnabled&&!string.IsNullOrEmpty(destination)&&usedFrame!=Time.frameCount;
    public void Interact(InteractionScanner source){if(CanInteract(source)&&usedFrame!=Time.frameCount)Travel();}
    public bool preservePose;
    public Vector3 sceneOffset;
    public float doorwaySide=1;
    internal void OpenPursuitPassage()
    {
        // The gate stays open behind Aki so the retained monster has a real
        // route out of the building after the scene changes.
        var gate=transform.parent?.Find("Security Gate");
        if(gate==null)return;
        Fold("Left Gate Leaf",-1);
        Fold("Right Gate Leaf",1);
        foreach(Transform fitting in gate)
        {
            if(fitting.name is "Latch Keeper")fitting.localPosition+=Vector3.left*.96f;
            else if(fitting.name is "Lock Case" or "Pull Handle" or "Handle Stand-off" or "Key Cylinder")
                fitting.localPosition+=Vector3.right*.96f;
        }
        if(TryGetComponent<Collider>(out var doorway))doorway.enabled=false;
        if(TryGetComponent<Renderer>(out var pane))pane.enabled=false;

        void Fold(string leafName,int side)
        {
            var leaf=gate.Find(leafName);
            if(leaf==null)return;
            var scale=leaf.localScale;
            scale.x*=.13f;
            leaf.localScale=scale;
            leaf.localPosition+=Vector3.right*(side*.96f);
        }
    }
    [Header("Front Gate Audio")]
    [Tooltip("Optional override. Defaults to the supplied front-gate recording.")]
    public AudioClip openingSound;
    [Range(0,1)] public float openingVolume=.75f;
    static int usedFrame=-1;
    bool near;
    void Awake()
    {
        // The shared folding gate has its own handle and bar colliders in front
        // of the travel surface. Those visible parts operate the same entrance.
        var gate=transform.parent?.Find("Security Gate");
        if(gate==null)return;
        foreach(var surface in gate.GetComponentsInChildren<Collider>(true))
        {
            if(surface.isTrigger)continue;
            var handle=surface.GetComponent<EntranceGateInteraction>()??surface.gameObject.AddComponent<EntranceGateInteraction>();
            handle.entrance=this;
        }
    }
    void Update()
    {
        if(InteractionScanner.Active!=null)return;
        var camera=Camera.main;if(camera==null)return;
        var direction=transform.position-camera.transform.position;
        near=direction.magnitude<2.7f&&Vector3.Dot(camera.transform.forward,direction.normalized)>.65f;
        if(!near||Keyboard.current==null||!Keyboard.current.eKey.wasPressedThisFrame||usedFrame==Time.frameCount)return;
        Travel();
    }
    public void Travel()
    {
        if(GameTransitions.Busy||GameShell.Paused||usedFrame==Time.frameCount)return;
        if(StoryDirector.Active!=null&&!StoryDirector.Active.CanTravel(destination))return;
        if(StoryDirector.Active!=null)StoryDirector.Active.SaveCheckpoint();
        usedFrame=Time.frameCount;
        var position=arrivalPosition;var rotation=arrivalRotation;var eyeRotation=Quaternion.identity;
        var current=Object.FindFirstObjectByType<AlleyStudy.AlleyWalker>();
        if(preservePose&&current!=null){position=current.transform.position+sceneOffset;rotation=current.transform.eulerAngles;eyeRotation=current.eyes.transform.localRotation;position.z=transform.position.z+sceneOffset.z+doorwaySide*.48f;}
        if(preservePose)StoryDirector.Active?.PrepareFinalPursuitDeparture(destination,sceneOffset);
        string departureScene=gameObject.scene.name;
        Vector3 departurePosition=current!=null?current.transform.position:transform.position;
        var gateAudio=PlayGateOpening();
        Vector3 audioOffset=gateAudio!=null?gateAudio.transform.position-departurePosition:Vector3.zero;
        SceneManager.sceneLoaded+=Arrive;
        void Arrive(Scene scene,LoadSceneMode mode)
        {
            SceneManager.sceneLoaded-=Arrive;
            var player=Object.FindFirstObjectByType<AlleyStudy.AlleyWalker>();if(player==null)return;
            var controller=player.GetComponent<CharacterController>();controller.enabled=false;
            player.transform.SetPositionAndRotation(position,Quaternion.Euler(rotation));controller.enabled=true;
            if(preservePose){player.eyes.transform.localRotation=eyeRotation;player.SyncLookPitch();}
            if(gateAudio!=null)
            {
                // Both scenes use different world coordinates for the same entrance.
                // Re-anchor the still-playing clip at the destination gate without replaying it.
                Vector3 soundPosition=position+audioOffset;
                float nearest=float.PositiveInfinity;
                foreach(var entrance in Object.FindObjectsByType<SceneEntrance>(FindObjectsSortMode.None))
                {
                    if(entrance.gameObject.scene!=scene||entrance.destination!=departureScene)continue;
                    float distance=(entrance.transform.position-position).sqrMagnitude;
                    if(distance>=nearest)continue;
                    nearest=distance;soundPosition=entrance.GateSoundPosition;
                }
                gateAudio.transform.position=soundPosition;
            }
        }
        GameTransitions.Load(destination,LoadingStyle.Indicator);
    }

    Vector3 GateSoundPosition
    {
        get
        {
            var doorway=GetComponent<Collider>();
            return doorway!=null?doorway.bounds.center:transform.position;
        }
    }

    AudioSource PlayGateOpening()
    {
        string from=gameObject.scene.name;
        if(!((from=="Alley"&&destination=="Apartment")||
             (from=="Apartment"&&destination=="Alley")))return null;
        var clip=openingSound!=null?openingSound:Resources.Load<AudioClip>("Audio/Front Gate Open");
        if(clip==null)return null;
        var root=new GameObject("Front gate opening audio");
        root.transform.position=GateSoundPosition;
        DontDestroyOnLoad(root);
        var source=root.AddComponent<AudioSource>();
        source.playOnAwake=false;
        source.clip=clip;
        source.volume=openingVolume;
        source.spatialBlend=1;
        source.spread=0;
        source.dopplerLevel=0;
        source.rolloffMode=AudioRolloffMode.Logarithmic;
        source.minDistance=2;
        source.maxDistance=16;
        GameOptions.Route(source,"Spatial Events","Effects");
        source.Play();
        Destroy(root,clip.length+.25f);
        return source;
    }
}

sealed class EntranceGateInteraction : MonoBehaviour,IInteractionTarget
{
    internal SceneEntrance entrance;
    public string InteractionPrompt=>entrance!=null?entrance.InteractionPrompt:"Open";
    public float InteractionRange=>entrance!=null?entrance.InteractionRange:2.7f;
    public bool CanInteract(InteractionScanner source)=>entrance!=null&&entrance.CanInteract(source);
    public void Interact(InteractionScanner source){if(CanInteract(source))entrance.Interact(source);}
}
