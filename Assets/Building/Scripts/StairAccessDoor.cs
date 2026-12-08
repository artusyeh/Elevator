using UnityEngine;

public sealed class StairAccessDoor : MonoBehaviour,IInteractionTarget
{
    public Transform leaf;
    public BasementAccess basementAccess;
    public bool locked=true;
    [Tooltip("A matching key permits unlocking. Leave empty for a lock controlled only by SetLocked.")]
    public string requiredKeyId="Stairwell";
    public bool open;
    bool wasOpen;
    internal DoorSound closingSound=DoorSound.Closed;
    internal bool MaintenanceClosure;
    void OnEnable(){wasOpen=open;}
    public float openingAngle=-95;
    public float degreesPerSecond=85;
    public string InteractionPrompt=>MaintenanceClosure?"Closed for repairs":basementAccess!=null&&!basementAccess.CanEnter?"Locked":locked?(BuildingKeys.Has(requiredKeyId)?"Unlock":"Locked"):open?"Close":"Open";
    public float InteractionRange=>2.2f;
    public bool CanInteract(InteractionScanner source)=>isActiveAndEnabled;
    public void SetLocked(bool value){locked=value;if(value)open=false;}
    public void Interact(InteractionScanner source)
    {
        if(!CanInteract(source))return;
        if(MaintenanceClosure)
        {
            StoryDirector.Active?.Presentation.Notify("Storm damage. Use the lift or the adjoining landing.");
            return;
        }
        if(basementAccess!=null&&!basementAccess.CanEnter){StoryDirector.DoorInteraction(this,null,basementAccess.keyId);return;}
        if(locked){if(basementAccess==null&&!BuildingKeys.Has(requiredKeyId)){StoryDirector.DoorInteraction(this,null,requiredKeyId);return;}locked=false;}
        open=!open;
        StoryDirector.DoorInteraction(this,open);
    }
    public void Tick(float dt)
    {
        bool opening=open&&!locked;
        if(opening&&!wasOpen)DoorInteractionAudio.Play(this,DoorSound.Open);
        wasOpen=opening;
        if(leaf==null)return;
        float gap=Quaternion.Angle(leaf.localRotation,Quaternion.identity);
        leaf.localRotation=Quaternion.RotateTowards(leaf.localRotation,Quaternion.Euler(0,opening?openingAngle:0,0),degreesPerSecond*Mathf.Max(0,dt));
        if(!opening)DoorInteractionAudio.PlayOnClosed(this,gap,Quaternion.Angle(leaf.localRotation,Quaternion.identity),sound:closingSound);
    }
    void Update(){Tick(Time.deltaTime);}
}
