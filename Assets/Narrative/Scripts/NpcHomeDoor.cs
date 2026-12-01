using UnityEngine;

public sealed class NpcHomeDoor : MonoBehaviour
{
    public Transform door,gate;
    public bool Open {get;set;}
    public bool IsOpen=>Open&&Quaternion.Angle(door.localRotation,DoorTarget)<3;
    public bool IsShut=>!Open&&Quaternion.Angle(door.localRotation,Quaternion.identity)<2;
    static Quaternion DoorTarget=>Quaternion.Euler(0,-95,0);
    void Update()
    {
        door.localRotation=Quaternion.RotateTowards(door.localRotation,Open?DoorTarget:Quaternion.identity,120*Time.deltaTime);
        if(gate!=null)
            gate.localRotation=Quaternion.RotateTowards(gate.localRotation,Open?Quaternion.Euler(0,100,0):Quaternion.identity,155*Time.deltaTime);
    }
}
