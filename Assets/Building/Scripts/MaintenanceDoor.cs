using UnityEngine;

public sealed class MaintenanceDoor : MonoBehaviour,IInteractionTarget
{
    public Transform leaf;
    public bool open;
    bool wasOpen;
    void OnEnable(){wasOpen=open;}
    public string InteractionPrompt=>open?"Close":"Open";
    public float InteractionRange=>2.2f;
    public bool CanInteract(InteractionScanner source)=>isActiveAndEnabled;
    public void Interact(InteractionScanner source){open=!open;StoryDirector.DoorInteraction(this,open);}
    void Update()
    {
        if(open&&!wasOpen)DoorInteractionAudio.Play(this,DoorSound.Open);
        wasOpen=open;
        if(leaf==null)return;
        float gap=Quaternion.Angle(leaf.localRotation,Quaternion.identity);
        leaf.localRotation=Quaternion.RotateTowards(leaf.localRotation,Quaternion.Euler(0,open?-90:0,0),90*Time.deltaTime);
        if(!open)DoorInteractionAudio.PlayOnClosed(this,gap,Quaternion.Angle(leaf.localRotation,Quaternion.identity));
    }
}
