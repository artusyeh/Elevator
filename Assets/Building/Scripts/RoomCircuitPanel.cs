using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class RoomCircuitPanel : MonoBehaviour,IInteractionTarget
{
    public string roomNumber="402";
    public PowerCircuit circuit;
    public Transform lever;
    public GameObject damagedConnection,repairedConnection;
    internal Func<bool> Available,Inspected;
    internal Action Inspect,ResetBreaker;
    public string InteractionPrompt=>Inspected?.Invoke()==true?
        "Fix Room "+roomNumber+" circuit":"Inspect Room "+roomNumber+" circuit";
    public float InteractionRange=>2.2f;
    public bool CanInteract(InteractionScanner source)=>isActiveAndEnabled&&Available?.Invoke()==true;
    public void Interact(InteractionScanner source)
    {
        if(!CanInteract(source))return;
        if(Inspected?.Invoke()!=true){Inspect?.Invoke();return;}
        BuildingPower.SetCircuit(circuit,true);
        ResetBreaker?.Invoke();
    }
    void OnEnable(){BuildingPower.Changed+=Refresh;Refresh();}
    void OnDisable(){BuildingPower.Changed-=Refresh;}
    void Refresh()
    {
        if(lever!=null)lever.localRotation=Quaternion.Euler(BuildingPower.IsEnabled(circuit)?-28:28,0,0);
        bool repaired=BuildingPower.IsEnabled(circuit);
        if(damagedConnection!=null)damagedConnection.SetActive(!repaired);
        if(repairedConnection!=null)repairedConnection.SetActive(repaired);
    }
}
