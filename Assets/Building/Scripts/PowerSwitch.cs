using UnityEngine;

public sealed class PowerSwitch : MonoBehaviour,IInteractionTarget
{
    public PowerCircuit circuit;
    public bool mainBreaker;
    public Transform lever;
    public Renderer lamp;
    internal System.Func<string> ChapterPrompt;
    internal System.Func<bool> ChapterInteraction;
    public string InteractionPrompt=>ChapterPrompt?.Invoke()??(Setting?"Switch Off":"Switch On");
    public float InteractionRange=>2;
    bool Setting=>mainBreaker?BuildingPower.MainSupply:BuildingPower.IsEnabled(circuit);
    public bool CanInteract(InteractionScanner source)=>isActiveAndEnabled;
    public void Interact(InteractionScanner source)
    {
        if(!CanInteract(source))return;
        bool before=Setting;
        bool handled=ChapterInteraction?.Invoke()==true;
        if(!handled)
        {
            if(mainBreaker)BuildingPower.SetMain(!Setting);
            else BuildingPower.SetCircuit(circuit,!Setting);
        }
        if(before!=Setting)
            OfficeInteractionAudio.Play(this,"Utility Switch",.5f,
                lever!=null?lever.position:OfficeInteractionAudio.Position(this),allowOverlap:true,maxDistance:6);
    }
    void OnEnable(){BuildingPower.Changed+=Refresh;Refresh();}
    void OnDisable(){BuildingPower.Changed-=Refresh;}
    void Refresh()
    {
        if(lever!=null)lever.localRotation=Quaternion.Euler(Setting?-28:28,0,0);
        if(lamp!=null){var b=new MaterialPropertyBlock();lamp.GetPropertyBlock(b);bool powered=mainBreaker?BuildingPower.MainSupply:BuildingPower.IsPowered(circuit);b.SetColor("_EmissionColor",powered?new Color(.05f,.34f,.12f):Color.black);lamp.SetPropertyBlock(b);}
    }
}
