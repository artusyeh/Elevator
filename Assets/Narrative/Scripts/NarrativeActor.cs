using UnityEngine;

// Replace Model with final character art; authored waypoints and collision stay reusable.
[RequireComponent(typeof(CharacterController))]
public sealed class NarrativeActor : MonoBehaviour
{
    public Transform[] waypoints;
    public float speed=.85f,turnSpeed=180;
    public string arrivedSignal="npc.resident.arrived";
    public GameObject model;
    public Animator animator;
    public int Waypoint {get;private set;}
    public bool Walking {get;private set;}
    public event System.Action RouteFinished;
    CharacterController body;
    Vector3[] positions;
    float stopDistance=.12f;
    public CharacterController Body=>body;
    void Awake(){body=GetComponent<CharacterController>();}
    public void Begin(){positions=null;stopDistance=.12f;Waypoint=0;Walking=waypoints!=null&&waypoints.Length>0;if(model!=null)model.SetActive(true);}
    public void Follow(Transform[] route,int waypoint=0)
    {
        waypoints=route;
        Begin();
        Waypoint=Mathf.Clamp(waypoint,0,route.Length);
        Walking=Waypoint<route.Length;
    }
    public void Follow(Vector3[] route,int waypoint=0,float tolerance=.12f)
    {
        positions=route;
        stopDistance=tolerance;
        Waypoint=Mathf.Clamp(waypoint,0,route.Length);
        Walking=Waypoint<route.Length;
        if(model!=null)model.SetActive(true);
    }
    public void StopWalking()
    {
        Walking=false;
        if(animator!=null)animator.SetFloat("Speed",0);
    }
    public void Restore(Vector3 position,int waypoint,bool walking){if(body==null)body=GetComponent<CharacterController>();body.enabled=false;transform.position=position;body.enabled=true;Waypoint=waypoint;Walking=walking;if(model!=null)model.SetActive(walking||waypoint>0);}
    public void Tick(float seconds)
    {
        if(!Walking||body==null)return;
        int count=positions?.Length??waypoints.Length;
        if(Waypoint>=count)return;
        var goal=positions!=null?positions[Waypoint]:waypoints[Waypoint].position;
        var delta=goal-transform.position;delta.y=0;
        if(delta.magnitude<stopDistance){Waypoint++;if(Waypoint>=count){StopWalking();if(!string.IsNullOrEmpty(arrivedSignal))StoryDirector.Signal(arrivedSignal);RouteFinished?.Invoke();}return;}
        transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(delta),turnSpeed*seconds);
        if(seconds<=0)return;
        var before=transform.position;
        body.Move(delta.normalized*Mathf.Min(delta.magnitude,speed*seconds)+Vector3.down*2*seconds);
        var travelled=transform.position-before;
        travelled.y=0;
        if(animator!=null)animator.SetFloat("Speed",travelled.magnitude/seconds);
    }
    void Update(){Tick(Time.deltaTime);}
}
