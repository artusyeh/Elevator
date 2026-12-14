using UnityEngine;

public sealed class NpcEntranceDoor : MonoBehaviour
{
    public Collider playerTravelCollider;
    public Renderer closedDoor;
    public GameObject fixedPane;
    public Transform movingPane;
    [Range(30,110)]public float openDegrees=84;
    float fraction;
    float gateFraction;
    bool requested,entering;
    NarrativeActor arrivingResident;
    Transform outerGate;
    Vector3 gateHinge,closedGatePosition;
    Quaternion closedGateRotation;
    bool hasGate;
    public bool IsOpen=>fraction>.92f&&(!hasGate||gateFraction>.92f);

    void Awake()
    {
        outerGate=closedDoor.transform.parent.Find("Security Gate/Left Gate Leaf");
        hasGate=outerGate!=null;
        if(!hasGate)return;
        closedGatePosition=outerGate.position;
        closedGateRotation=outerGate.rotation;
        gateHinge=outerGate.TransformPoint(new Vector3(-1.125f,0,0));
    }

    public void SetPassing(bool value,bool inbound=true){requested=value;entering=inbound;}
    internal void SetArrivingResident(NarrativeActor actor)=>arrivingResident=actor;

    void Update()
    {
        bool passing=requested||arrivingResident!=null;
        bool inbound=arrivingResident!=null||entering;
        bool openGlass=passing&&(!inbound||!hasGate||gateFraction>.93f);
        bool openGate=passing&&(inbound||fraction>.93f)||!passing&&fraction>.15f;
        if(hasGate)
        {
            float previousGate=gateFraction;
            gateFraction=Mathf.MoveTowards(gateFraction,openGate?1:0,Time.deltaTime*(openGate?2.7f:1.8f));
            var swing=Quaternion.AngleAxis(97*Mathf.SmoothStep(0,1,gateFraction),outerGate.parent.up);
            outerGate.SetPositionAndRotation(gateHinge+swing*(closedGatePosition-gateHinge),swing*closedGateRotation);
            if(!openGate)DoorInteractionAudio.PlayOnClosed(outerGate,previousGate,gateFraction);
        }
        float previousGlass=fraction;
        fraction=Mathf.MoveTowards(fraction,openGlass?1:0,Time.deltaTime*(openGlass?2.65f:1.7f));
        float smooth=Mathf.SmoothStep(0,1,fraction);
        movingPane.localRotation=Quaternion.Euler(0,-smooth*openDegrees,0);
        if(!openGlass)DoorInteractionAudio.PlayOnClosed(closedDoor,previousGlass,fraction,closedDoor.bounds.center);
        bool open=fraction>.001f;
        if(closedDoor.enabled==open)closedDoor.enabled=!open;
        if(fixedPane.activeSelf!=open)fixedPane.SetActive(open);
        if(movingPane.gameObject.activeSelf!=open)movingPane.gameObject.SetActive(open);
    }

    void OnDisable()
    {
        if(outerGate!=null)outerGate.SetPositionAndRotation(closedGatePosition,closedGateRotation);
    }
}
