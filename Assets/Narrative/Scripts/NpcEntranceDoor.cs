using UnityEngine;

public sealed class NpcEntranceDoor : MonoBehaviour
{
    public Collider playerTravelCollider;
    public Renderer closedDoor;
    public GameObject fixedPane;
    public Transform movingPane;
    [Range(30,110)]public float openDegrees=84;
    float fraction;
    bool requested;
    public bool IsOpen=>fraction>.85f;

    public void SetPassing(bool value)=>requested=value;

    void Update()
    {
        fraction=Mathf.MoveTowards(fraction,requested?1:0,Time.deltaTime*(requested?2.65f:1.7f));
        float smooth=Mathf.SmoothStep(0,1,fraction);
        movingPane.localRotation=Quaternion.Euler(0,-smooth*openDegrees,0);
        bool open=fraction>.001f;
        if(closedDoor.enabled==open)closedDoor.enabled=!open;
        if(fixedPane.activeSelf!=open)fixedPane.SetActive(open);
        if(movingPane.gameObject.activeSelf!=open)movingPane.gameObject.SetActive(open);
    }
}
