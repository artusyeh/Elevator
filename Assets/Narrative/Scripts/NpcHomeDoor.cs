using UnityEngine;

public sealed class NpcHomeDoor : MonoBehaviour,IInteractionTarget
{
    public Transform door,gate;
    internal string RoomNumber {get;set;}
    string ResidentDialogue=>"resident.knock."+RoomNumber;
    public string InteractionPrompt=>"Knock";
    public float InteractionRange=>2.2f;
    public bool CanInteract(InteractionScanner source)=>isActiveAndEnabled&&IsShut&&
        !string.IsNullOrEmpty(RoomNumber)&&StoryDirector.Active?.CanStartDialogue(ResidentDialogue)==true;
    public void Interact(InteractionScanner source)
    {
        if(CanInteract(source))StoryDirector.Active.PlayConversation(ResidentDialogue,transform);
    }
    public bool Open {get;set;}
    bool wasOpen;
    void OnEnable(){wasOpen=Open;}
    public bool IsOpen=>Open&&Quaternion.Angle(door.localRotation,DoorTarget)<3;
    public bool IsShut=>!Open&&Quaternion.Angle(door.localRotation,Quaternion.identity)<2;
    static Quaternion DoorTarget=>Quaternion.Euler(0,-95,0);
    void Update()
    {
        if(Open&&!wasOpen)
        {
            DoorInteractionAudio.Play(door,DoorSound.Open);
            if(gate!=null)DoorInteractionAudio.Play(gate,DoorSound.GateOpen);
        }
        wasOpen=Open;
        door.localRotation=Quaternion.RotateTowards(door.localRotation,Open?DoorTarget:Quaternion.identity,120*Time.deltaTime);
        if(gate!=null)
            gate.localRotation=Quaternion.RotateTowards(gate.localRotation,Open?Quaternion.Euler(0,100,0):Quaternion.identity,155*Time.deltaTime);
    }
}
