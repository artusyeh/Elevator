using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

internal static class MaintenancePhotography
{
    internal sealed class Evidence
    {
        internal readonly string Task,Label,After,Instructions;
        internal readonly Func<Transform> Target;
        internal readonly Vector3 Offset;
        internal readonly float Reach,Tolerance;
        internal readonly bool Required;
        readonly bool useRendererCenter;
        internal Evidence(string task,string label,Func<Transform> target,Vector3 offset,
            float reach=3.6f,float tolerance=.53f,string after=null,bool required=true,string instructions=null,
            bool useRendererCenter=false)
        {
            Task=task;Label=label;Target=target;Offset=offset;Reach=reach;Tolerance=tolerance;
            After=after;Required=required;Instructions=instructions;this.useRendererCenter=useRendererCenter;
        }
        internal string Signal => "photo.evidence."+Task;
        internal Vector3 Point => PointAt(Target());
        internal Vector3 PointAt(Transform target) =>
            (useRendererCenter&&target.TryGetComponent<Renderer>(out var renderer)?renderer.bounds.center:target.position)+Offset;
    }

    static RoomAccessLock RoomLock(string number) => UnityEngine.Object.FindObjectsByType<RoomAccessLock>(
        FindObjectsSortMode.None).FirstOrDefault(room=>room.roomNumber==number);
    static Transform Room(string number) => RoomLock(number)?.transform;
    static Transform Named(string name) => GameObject.Find(name)?.transform;
    static Transform Interaction(string signal) => UnityEngine.Object.FindObjectsByType<NarrativeInteractable>(
        FindObjectsSortMode.None).FirstOrDefault(target=>target.signal==signal)?.transform;
    static Transform Binding(string id) => StoryDirector.Active?.Binding(id)?.transform;
    static Transform Stair(int floor) => UnityEngine.Object.FindObjectsByType<StairAccessDoor>(
        FindObjectsSortMode.None).FirstOrDefault(door=>door.name=="Stairwell Door"&&
        Mathf.Abs(door.transform.position.y-(floor-1)*ElevatorController.FloorHeight)<.35f)?.transform;
    internal static Transform Washer() => Named("Room 306")?.Cast<Transform>().Where(part=>part.name=="washing-machine")
        .OrderBy(part=>Mathf.Abs(part.position.z-(Room("306")?.position.z??0))).FirstOrDefault();

    static readonly Evidence[][] Schedule={
        new Evidence[]{
            new("door.203","Room 203 door latch on 2F",()=>Interaction("inspect.door.203"),Vector3.up*.90f,
                instructions:"Stand in the 2F corridor outside Room 203. Photograph the latch beside the door handle, before or after inspecting it."),
            new("light.4","buzzing corridor light on 4F",()=>Binding("light.fault"),Vector3.zero,4.5f,
                instructions:"On 4F, look up at the faulty buzzing corridor light. Frame the light fitting itself; you can take the photo before or after repairing it.")},
        new Evidence[]{
            new("n2.laundry","washing machine inside Room 306",Washer,Vector3.up*.43f,
                instructions:"Enter Room 306 on 3F and photograph the front of the washing machine, including its drum. Either before or after unplugging it counts."),
            new("n2.protection","salt and paper at Room 201",()=>Room("201"),Vector3.up*.38f,
                instructions:"From the 2F corridor outside Room 201, frame the lower doorway and the salt at its base. Include the paper charm beside the entrance."),
            new("n2.latch","Room 201 gate latch on 2F",()=>RoomLock("201")?.GateLockRenderer()?.transform,
                Vector3.zero,2.8f,.38f,after:"n2.sato.met",required:false,
                instructions:"After speaking to Mrs. Sato, photograph the latch on the outer metal gate. This counts as inspecting it. Tighten the latch with the utility-room screwdriver to finish the repair.",
                useRendererCenter:true)},
        new Evidence[]{
            new("n3.yuri","Room 502 doorway on 5F",()=>Named("502 Doorway - Vacant")??Room("502"),Vector3.up*1.12f,4.2f,
                instructions:"Remain in the 5F corridor and photograph the closed doorway of Room 502. Do not enter the vacant flat. This photo can be taken before or after speaking with Yuri."),
            new("n3.cctv","CCTV monitor bank",()=>Binding("security.monitors")??
                UnityEngine.Object.FindFirstObjectByType<CctvMonitor>()?.screen?.transform,Vector3.zero,3.5f,
                instructions:"At the security office desk, photograph the physical CCTV monitor bank with the phone camera. Watching a CCTV feed alone does not take this photo.")},
        new Evidence[]{
            new("n4.leak","leak below the office ceiling",()=>Named("Check the leak"),Vector3.zero,3.8f,
                instructions:"Inside the security office, frame the leak at the 'Check the leak' interaction. Take the photo before or after inspecting the water damage."),
            new("n4.402","open circuit panel in 402",()=>UnityEngine.Object.FindFirstObjectByType<RoomCircuitPanel>()?.transform,
                Vector3.zero,2.8f,.53f,"n4.402.inspected",
                instructions:"Enter Room 402, open and inspect its circuit panel, then photograph the open panel itself. Inspecting it first is required.")},
        new Evidence[]{
            new("n5.basement","twin booster pumps in B1",()=>Named("Twin Booster Pumps"),Vector3.up*.45f,after:"n5.basement.inspected",
                instructions:"Use the Maintenance key to reach B1. Enter the water-pump room, inspect the twin booster pumps, then photograph both pump housings and the connecting pipes."),
            new("n5.anomaly","blank wall between Rooms 503 and 505",()=>Named("Room 000"),Vector3.up*1.08f,after:"n5.502.payoff",
                instructions:"After investigating 502, return to the 5F corridor. Face the blank wall between 503 and 505, raise the phone Camera, and take a photo of the doorway that appears. Lower the phone afterward. A photo of the physical doorway also counts."),
            new("n5.lift","3F stairwell door",()=>Stair(3),Vector3.up*.92f,
                instructions:"On 3F, stand in the corridor facing the stairwell doorway. Frame the door and its frame. This photo can be taken before or after the elevator-stop check."),
            new("n5.protection","salt line outside the 1F security office",()=>Named(ProtectiveSalt.OfficeLineName),Vector3.up*.025f,after:"n5.office.protected",
                instructions:"Install Mrs. Sato's salt and paper charm first. From the lobby side of the office doorway, aim down and photograph the salt line on the floor."),
            new("n5.404","ceiling scratches inside Room 404",()=>Named("Room 404 damage"),Vector3.zero,4.4f,after:"n5.404.report",
                instructions:"After management authorizes access, enter Room 404 and aim up at the scratched ceiling. Photograph the damage before leaving."),
            new("n5.306","running washer drum inside Room 306",()=>Named("Washer photographic anomaly"),Vector3.zero,
                instructions:"Enter Room 306. When the disconnected washer starts running, take one photo of its front and drum. The washer stops when the photo is accepted.")},
        new Evidence[]{
            new("n6.patrol","Room 503 entrance gate on 5F",()=>Room("503"),Vector3.up*.9f,
                instructions:"On 5F, stand in the corridor opposite Room 503. Photograph its closed entrance gate and doorway. You can take this before or after the corridor inspection; leave the gate closed."),
            new("n6.office","salt line outside the 1F security office",()=>Named(ProtectiveSalt.OfficeLineName),Vector3.up*.025f,
                instructions:"From the lobby side of the security office doorway, aim down at the salt line on the floor. Photograph the intact line; also inspect the salt and paper charms for the assignment."),
            new("n6.404","ceiling damage in Room 404",()=>Named("Room 404 damage"),Vector3.zero,4.4f,after:"n6.window.seen",
                instructions:"After the office window encounter, enter Room 404 and photograph the damaged ceiling.")},
        new Evidence[]{
            new("n7.vacant","scratched ceiling inside Room 404",()=>Named("Room 404 damage"),Vector3.zero,4.4f,
                instructions:"Borrow the 404 key from the office key board and unlock the outer gate on 4F. Inside 404, aim up at the cluster of ceiling scratches and photograph it, before or after inspecting the damage."),
            new("n7.landing","3F stairwell door",()=>Stair(3),Vector3.up*.92f,
                instructions:"On 3F, stand in the corridor facing the stairwell doorway. Photograph the door and its frame, before or after inspecting the landing."),
            new("n7.protection","salt line outside the 1F security office",()=>Named(ProtectiveSalt.OfficeLineName),Vector3.up*.025f,
                instructions:"Before submitting the final report, stand on the lobby side of the office doorway and aim down at the intact salt line. Photograph the salt on the floor; a CCTV image does not replace this photo.")}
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
        if(evidence.Task=="n3.yuri")
        {
            var centre=subject.position+evidence.Offset-subject.forward*.13f;
            return PointInFrame(camera,subject,centre,evidence.Reach,evidence.Tolerance)||
                   PointInFrame(camera,subject,centre+Vector3.up*.42f,evidence.Reach,.47f)||
                   PointInFrame(camera,subject,centre-Vector3.up*.42f,evidence.Reach,.47f);
        }
        if(evidence.Task=="n3.cctv")
            return UnityEngine.Object.FindObjectsByType<CctvMonitor>(FindObjectsSortMode.None)
                .Any(monitor=>monitor.screen!=null&&PointInFrame(camera,monitor.transform,
                    monitor.screen.bounds.center,evidence.Reach,.48f));
        if(evidence.Task=="n5.306")
        {
            var washer=Washer()??subject;
            return PointInFrame(camera,washer,subject.position,evidence.Reach,evidence.Tolerance)||
                   PointInFrame(camera,washer,subject.position+Vector3.up*.18f,evidence.Reach,.48f);
        }
        if(subject.name=="Room 404 damage")
            return subject.Cast<Transform>().Any(mark=>PointInFrame(camera,subject,mark.position-Vector3.up*.035f,
                evidence.Reach,evidence.Tolerance));
        if(evidence.Task=="n5.basement")
        {
            var housings=subject.Cast<Transform>().Where(child=>child.name=="Motor Housing").ToArray();
            if(housings.Length==2)
                return housings.All(housing=>PointInFrame(camera,subject,housing.position,evidence.Reach,.48f));
        }
        return PointInFrame(camera,subject,evidence.PointAt(subject),evidence.Reach,evidence.Tolerance);
    }

    static bool PointInFrame(Camera camera,Transform subject,Vector3 point,float reach,float tolerance)
    {
        var origin=camera.transform.position;
        var ray=point-origin;
        if(ray.sqrMagnitude<.16f||ray.sqrMagnitude>reach*reach)return false;
        var framed=camera.WorldToViewportPoint(point);
        if(framed.z<camera.nearClipPlane||Mathf.Abs(framed.x-.5f)>tolerance||
           Mathf.Abs(framed.y-.5f)>tolerance)return false;
        return !PhoneCameraSubject.TryFindWorldOccluder(camera,point,camera.cullingMask&~PhoneCameraSubject.Mask,out var hit)||
               hit.transform.IsChildOf(subject)||subject.IsChildOf(hit.transform)||
               (hit.point-point).sqrMagnitude<.19f*.19f;
    }

    internal static GameObject StageCapture(Camera camera,Evidence evidence,int night)
    {
        if(evidence==null||!((night==1&&evidence.Task=="light.4")||
            evidence.Task is "n2.laundry" or "n3.yuri" or "n4.402" or "n5.lift" or "n6.office" or "n7.protection"))return null;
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
        var evidence=For(story);
        int index=stage>=2?stage-1:0;
        if(index>=evidence.Count)return;
        var item=evidence[index];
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
