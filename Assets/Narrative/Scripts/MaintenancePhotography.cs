using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

internal static class MaintenancePhotography
{
    internal sealed class Evidence
    {
        internal readonly string Task,Label,After;
        internal readonly Func<Transform> Target;
        internal readonly Vector3 Offset;
        internal readonly float Reach,Tolerance;
        internal readonly bool Required;
        internal Evidence(string task,string label,Func<Transform> target,Vector3 offset,
            float reach=3.6f,float tolerance=.53f,string after=null,bool required=true)
        {Task=task;Label=label;Target=target;Offset=offset;Reach=reach;Tolerance=tolerance;After=after;Required=required;}
        internal string Signal => "photo.evidence."+Task;
        internal Vector3 Point => Target().position+Offset;
    }

    static Transform Room(string number) => UnityEngine.Object.FindObjectsByType<RoomAccessLock>(
        FindObjectsSortMode.None).FirstOrDefault(room=>room.roomNumber==number)?.transform;
    static Transform Named(string name) => GameObject.Find(name)?.transform;
    static Transform Interaction(string signal) => UnityEngine.Object.FindObjectsByType<NarrativeInteractable>(
        FindObjectsSortMode.None).FirstOrDefault(target=>target.signal==signal)?.transform;
    static Transform Binding(string id) => StoryDirector.Active?.Binding(id)?.transform;
    static Transform Stair(int floor) => UnityEngine.Object.FindObjectsByType<StairAccessDoor>(
        FindObjectsSortMode.None).FirstOrDefault(door=>door.name=="Stairwell Door"&&
        Mathf.Abs(door.transform.position.y-(floor-1)*ElevatorController.FloorHeight)<.35f)?.transform;
    static Transform Washer() => Named("Room 306")?.Cast<Transform>().Where(part=>part.name=="washing-machine")
        .OrderBy(part=>Mathf.Abs(part.position.z-(Room("306")?.position.z??0))).FirstOrDefault();

    static readonly Evidence[][] Schedule={
        new Evidence[]{
            new("door.203","203 latch",()=>Interaction("inspect.door.203"),Vector3.up*.90f),
            new("light.4","buzzing 4F light",()=>Binding("light.fault"),Vector3.zero,4.5f)},
        new Evidence[]{
            new("n2.laundry","306 washing machine",Washer,Vector3.up*.43f),
            new("n2.protection","salt and paper at 201",()=>Room("201"),Vector3.up*.38f)},
        new Evidence[]{
            new("n3.yuri","corridor outside 502",()=>Room("502")??Named("502 Doorway - Vacant"),Vector3.up*1.12f),
            new("n3.cctv","CCTV monitor bank",()=>Binding("security.monitors")??
                UnityEngine.Object.FindFirstObjectByType<CctvMonitor>()?.transform,Vector3.zero,3f)},
        new Evidence[]{
            new("n4.leak","leak below the office ceiling",()=>Named("Check the leak"),Vector3.zero,3.8f),
            new("n4.402","open circuit panel in 402",()=>UnityEngine.Object.FindFirstObjectByType<RoomCircuitPanel>()?.transform,
                Vector3.zero,2.8f,.53f,"n4.402.inspected")},
        new Evidence[]{
            new("n5.lift","closed 3F stair access",()=>Stair(3),Vector3.up*.92f),
            new("n5.protection","salt and paper at the office entrance",()=>Binding("office.door"),Vector3.up*.32f),
            new("n5.404","ceiling damage in Room 404",()=>Named("Room 404 damage"),Vector3.zero,required:false),
            new("n5.306","disconnected washer in Room 306",()=>Named("Washer photographic anomaly"),Vector3.zero,required:false)},
        new Evidence[]{
            new("n6.patrol","upper corridor doorway at 503",()=>Room("503"),Vector3.up*.9f),
            new("n6.office","security office entrance",()=>Binding("office.door"),Vector3.up*.9f)},
        new Evidence[]{
            new("n7.landing","3F stair landing",()=>Stair(3),Vector3.up*.92f),
            new("n7.record","salt line inside the office doorway",()=>Named("Security office protection line"),Vector3.up*.025f)}
    };

    internal static IReadOnlyList<Evidence> For(StoryDirector story)
    {
        if(story?.state==null||story.state.night is <1 or >7||story.Has("n7.escape.started"))
            return Array.Empty<Evidence>();
        return Schedule[story.state.night-1];
    }

    internal static IEnumerable<Evidence> Pending(StoryDirector story,bool includeOptional=false) =>
        For(story).Where(item=>(includeOptional||item.Required)&&!story.Has(item.Signal));

    internal static Evidence Match(StoryDirector story, Camera camera)
    {
        if(story==null||(!story.Working&&story.CurrentId!="report")||
           camera.gameObject.scene.name!="Apartment"||story.RuleEncounterActive||story.FatalSequenceActive)
            return null;
        return Pending(story,includeOptional:true).Where(item=>item.After==null||story.Has(item.After))
            .Where(item=>Contains(camera,item)).OrderBy(item=>
            {
                var uv=camera.WorldToViewportPoint(item.Point);
                return (new Vector2(uv.x,uv.y)-Vector2.one*.5f).sqrMagnitude;
            }).FirstOrDefault();
    }

    internal static bool Contains(Camera camera,Evidence evidence)
    {
        var subject=evidence.Target();
        if(subject==null||!subject.gameObject.activeInHierarchy)return false;
        var point=subject.position+evidence.Offset;
        var origin=camera.transform.position;
        var ray=point-origin;
        if(ray.sqrMagnitude<.16f||ray.sqrMagnitude>evidence.Reach*evidence.Reach)return false;
        var framed=camera.WorldToViewportPoint(point);
        if(framed.z<camera.nearClipPlane||Mathf.Abs(framed.x-.5f)>evidence.Tolerance||
           Mathf.Abs(framed.y-.5f)>evidence.Tolerance)return false;
        return !PhoneCameraSubject.TryFindWorldOccluder(camera,point,camera.cullingMask&~PhoneCameraSubject.Mask,out var hit)||
               hit.transform.IsChildOf(subject)||subject.IsChildOf(hit.transform)||
               (hit.point-point).sqrMagnitude<.19f*.19f;
    }

    internal static GameObject StageCapture(Camera camera,Evidence evidence,int night)
    {
        if(evidence==null||!((night==1&&evidence.Task=="light.4")||
            evidence.Task is "n2.laundry" or "n3.yuri" or "n4.402" or "n5.lift" or "n6.office" or "n7.record"))return null;
        var origin=camera.transform.position;
        var aim=evidence.Point-origin;
        if(night>=6&&TryStageCeilingPhotograph(camera,aim,out var ceilingFigure))return ceilingFigure;
        Vector3 direction=(aim.normalized+camera.transform.right*.16f).normalized;
        if(!Physics.Raycast(origin,direction,out var surface,5.0f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
           surface.distance<1||(night>1&&Mathf.Abs(surface.normal.y)>.85f))return null;
        var shader=Shader.Find("Elevator/Detached Shadow");
        if(shader==null)return null;
        var shadow=GameObject.CreatePrimitive(PrimitiveType.Quad);
        shadow.name="Shadow in maintenance photograph";
        var up=Mathf.Abs(surface.normal.y)>.85f?camera.transform.right:Vector3.up;
        shadow.transform.SetPositionAndRotation(surface.point+surface.normal*.012f,Quaternion.LookRotation(-surface.normal,up));
        shadow.transform.localScale=night<3?new Vector3(.26f,.52f,1):new Vector3(.43f,1.09f,1);
        var material=new Material(shader);
        shadow.GetComponent<Renderer>().sharedMaterial=material;
        shadow.AddComponent<PhoneCameraSubject>().appearance=PhoneCameraSubject.Appearance.PhotographOnly;
        UnityEngine.Object.Destroy(material,.2f);
        return shadow;
    }

    static bool TryStageCeilingPhotograph(Camera camera,Vector3 aim,out GameObject result)
    {
        result=null;
        var origin=camera.transform.position;
        var forward=Vector3.ProjectOnPlane(aim,Vector3.up).normalized;
        if(forward.sqrMagnitude<.05f)return false;
        var at=origin+forward*1.88f;
        if(!Physics.Raycast(at,Vector3.up,out var ceiling,1.75f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
           ceiling.normal.y>-.82f||Physics.Linecast(origin,ceiling.point+Vector3.down*.36f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            return false;
        var point=ceiling.point+Vector3.down*.065f;
        var projection=camera.WorldToViewportPoint(point+Vector3.down*.67f);
        if(projection.z<0||projection.x is <.06f or >.94f||projection.y is <.06f or >.94f)return false;
        var creature=HallwayEntity.Spawn(null,point,forward);
        if(creature==null)return false;
        creature.SurfacePose("CeilingCrawl",point,Vector3.down,-forward,0,1,progress:.29f);
        creature.SetCameraOnly(PhoneCameraSubject.Appearance.PhotographOnly);
        result=creature.gameObject;
        return true;
    }

#if UNITY_EDITOR
    internal static void Preview(StoryDirector story,int stage)
    {
        var item=For(story)[stage==2?1:0];
        if(item.Target()==null)return;
        if(item.After!=null)story.Emit(item.After);
        var target=item.Point;
        var active=InteractionScanner.Active;
        if(active==null)return;
        var eye=active.eyes.transform;
        float height=eye.position.y-active.transform.position.y;
        foreach(var direction in new[]{Vector3.right,Vector3.left,Vector3.back,Vector3.forward})
        foreach(float distance in new[]{1.75f,1.20f,2.20f})
        {
            var eyeAt=target+direction*distance+Vector3.up*.19f;
            if(!Physics.Raycast(eyeAt,Vector3.down,out var floor,3.4f,Physics.DefaultRaycastLayers,
                   QueryTriggerInteraction.Ignore)||floor.normal.y<.70f||eyeAt.y-floor.point.y<.18f)continue;
            var at=floor.point+Vector3.up*.045f;
            var to=at+Vector3.up*height;
            if(Physics.Linecast(to,target,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
               (hit.point-target).sqrMagnitude>.19f*.19f&&!hit.transform.IsChildOf(item.Target()))continue;
            NightTwoScene.PreviewAim(at,stage==1?to+direction*4:target);
            return;
        }
    }
#endif
}
