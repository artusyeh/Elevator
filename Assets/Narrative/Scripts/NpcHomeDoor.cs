using UnityEngine;

public sealed class NpcHomeDoor : MonoBehaviour,IInteractionTarget
{
    public Transform door,gate;
    internal string RoomNumber {get;set;}
    System.Func<bool> chapterKnockAvailable;
    System.Action chapterKnock;
    string ResidentDialogue=>"resident.knock."+RoomNumber;
    public string InteractionPrompt=>"Knock";
    public float InteractionRange=>2.2f;
    internal void BindKnock(System.Func<bool> available,System.Action action)
    {
        chapterKnockAvailable=available;
        chapterKnock=action;
    }
    public bool CanInteract(InteractionScanner source)=>isActiveAndEnabled&&IsShut&&
        (chapterKnock!=null?chapterKnockAvailable():
         !string.IsNullOrEmpty(RoomNumber)&&StoryDirector.Active?.CanStartDialogue(ResidentDialogue)==true);
    public void Interact(InteractionScanner source)
    {
        if(!CanInteract(source))return;
        if(chapterKnock!=null)chapterKnock();
        else StoryDirector.Active.PlayConversation(ResidentDialogue,transform);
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
        float gap=Quaternion.Angle(door.localRotation,Quaternion.identity);
        door.localRotation=Quaternion.RotateTowards(door.localRotation,Open?DoorTarget:Quaternion.identity,120*Time.deltaTime);
        if(!Open)DoorInteractionAudio.PlayOnClosed(door,gap,Quaternion.Angle(door.localRotation,Quaternion.identity));
        if(gate!=null)
        {
            float gateGap=Quaternion.Angle(gate.localRotation,Quaternion.identity);
            gate.localRotation=Quaternion.RotateTowards(gate.localRotation,Open?Quaternion.Euler(0,100,0):Quaternion.identity,155*Time.deltaTime);
            if(!Open)DoorInteractionAudio.PlayOnClosed(gate,gateGap,Quaternion.Angle(gate.localRotation,Quaternion.identity));
        }
    }
}
