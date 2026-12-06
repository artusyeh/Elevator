using UnityEngine;

public sealed class CctvMonitor : MonoBehaviour,IInteractionTarget
{
    public string monitorId;
    public MeshRenderer screen;
    public PowerCircuit circuit;
    public CctvSystem system;
    public int initialChannel;
    public int ChannelIndex { get; private set; }
    public bool Powered=>isActiveAndEnabled&&screen!=null&&BuildingPower.IsPowered(circuit);
    public string InteractionPrompt=>StoryDirector.CutCctvFeed(this,false)?"Switch off feed":"Switch Camera";
    public float InteractionRange=>2;
    Material display;
    bool temporaryPowerOff;
    internal bool AudioPowered=>Powered&&!temporaryPowerOff;
    void Start(){if(Application.isPlaying&&GetComponent<CctvMonitorAudio>()==null)gameObject.AddComponent<CctvMonitorAudio>();}
    internal void SetTemporaryPowerOff(bool value){temporaryPowerOff=value;Refresh();}
    Vector3 localFaceNormal=Vector3.forward;
    public Vector3 FaceNormal=>screen!=null?screen.transform.TransformDirection(localFaceNormal):Vector3.forward;
    public bool CanInteract(InteractionScanner source)=>Powered&&system!=null;
    public void Interact(InteractionScanner source){if(CanInteract(source))system.NextChannel(this);}
    void Awake(){ChannelIndex=CctvSystem.ReadChannel(monitorId,initialChannel);if(screen==null||screen.sharedMaterial==null)return;display=new Material(screen.sharedMaterial);screen.sharedMaterial=display;var mesh=screen.GetComponent<MeshFilter>();if(mesh!=null&&mesh.sharedMesh!=null&&mesh.sharedMesh.isReadable){var normals=mesh.sharedMesh.normals;if(normals.Length>0)localFaceNormal=normals[0];}}
    public void Select(int index)
    {
        bool changed=ChannelIndex!=index;
        ChannelIndex=index;CctvSystem.RememberChannel(monitorId,index);
        if(changed)PlaySwitchClick();
    }
    internal void PlaySwitchClick()
    {
        var view=Camera.main;
        float baseY=0;
        for(var parent=transform;parent!=null;parent=parent.parent)
            if(parent.name=="Apartment"){baseY=parent.position.y;break;}
        if(view==null||CctvMonitorAudio.FirstFloorGain(view.transform.position.y-baseY)<=0)return;
        OfficeInteractionAudio.Play(this,"CCTV Switch Click",.4f,
            screen!=null?screen.bounds.center:transform.position,allowOverlap:true,maxDistance:4);
    }
    public void Refresh()
    {
        if(display==null||system==null)return;var channel=system.channels[Mathf.Clamp(ChannelIndex,0,system.channels.Length-1)];
        display.SetFloat("_Power",Powered&&!temporaryPowerOff?1:0);display.SetFloat("_Signal",channel.Powered&&channel.Texture!=null&&!channel.scriptedSignalLoss?1:0);display.SetFloat("_Interference",channel.scriptedSignalLoss?1:0);
        display.SetTexture("_MainTex",channel.Texture);display.SetTexture("_LabelTex",channel.label);
        var clock=StoryDirector.CurrentClock;display.SetVector("_Clock",new Vector4(clock.Hour,clock.Minute,clock.Second,0));
    }
    void OnDestroy(){if(display!=null)Destroy(display);}
}
