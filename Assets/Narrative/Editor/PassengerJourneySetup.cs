using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class ApartmentBuilder
{
    [MenuItem("Horror Game/Narrative/Install NPC Elevator Journeys")]
    public static void InstallPassengerJourneys()
    {
        InstallVisitorEncounters();
        var scene=SceneManager.GetSceneByPath(ApartmentScene);
        bool opened=!scene.isLoaded;
        if(opened)scene=EditorSceneManager.OpenScene(ApartmentScene,OpenSceneMode.Additive);
        try
        {
            var apartment=scene.GetRootGameObjects().Single(g=>g.name=="Apartment").transform;
            var desk=apartment.GetComponentInChildren<DeskNpcEncounter>();
            var lift=apartment.GetComponentInChildren<ElevatorController>();
            desk.elevator=lift.GetComponent<ElevatorPassengerService>()??lift.gameObject.AddComponent<ElevatorPassengerService>();
            var routes=apartment.Find("Visitor Destination Routes")??G("Visitor Destination Routes",apartment);
            foreach(var scenario in desk.scenarios.Where(s=>s.visit.id=="nakamura"||s.visit.id=="ito"))
            {
                bool courier=scenario.visit.id=="ito";
                var door=ApartmentRoomAudit.FindDoor(apartment,scenario.visit.destination);
                int floor=courier?4:6;
                scenario.destinationFloor=floor;
                scenario.queueAutomatically=true;
                scenario.minimumCompletedJobs=courier?(scenario.night==4?5:2):1;
                var route=routes.Find(scenario.visit.id)??G(scenario.visit.id,routes);
                var at=door.position;
                float y=lift.Landing(floor).position.y+.04f;
                var corridorSide=door.position-door.forward*.82f;
                scenario.roomRoute=new[]{
                    Waypoint(route,"Landing aisle",new Vector3(.67f,y,9.2f)),
                    Waypoint(route,"Residential corridor",new Vector3(.18f,y,6.2f)),
                    Waypoint(route,"Door approach",new Vector3(.04f,y,at.z)),
                    Waypoint(route,"At apartment",new Vector3(corridorSide.x,y,at.z),door.rotation)};
                if(courier)
                {
                    scenario.escortRequest=new DialogueEntry{id="ito.escort",category=DialogueCategory.Narrative,priority=15,
                        lines=new[]{Line("Could you show me where 404 is?",2.4f,.1f,"Ito"),Line("Sure. Fourth floor.",1.65f,0,"Aki")}};
                    scenario.rideConversation=new DialogueEntry{id="ito.elevator",category=DialogueCategory.Narrative,priority=16,
                        lines=new[]{Line("You still get many orders this late?",2.2f,.12f,"Aki"),
                            Line("A few. The late ones pay a little better.",2.25f,.12f,"Ito"),Line("Yeah? That's why I'm here, too.",1.3f,0,"Aki")}};
                    continue;
                }
                scenario.home=FitResidentEntry(door);
                scenario.inside=Waypoint(route,"Inside apartment",door.TransformPoint(new Vector3(0,.04f,1.04f)));
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            UpdateReturningVisitors();
        }
        finally{if(opened)EditorSceneManager.CloseScene(scene,true);}
    }

    static Transform Waypoint(Transform parent,string name,Vector3 position,Quaternion rotation=default)
    {
        var mark=parent.Find(name)??G(name,parent);
        mark.SetPositionAndRotation(position,rotation==default?Quaternion.identity:rotation);
        return mark;
    }

    static NpcHomeDoor FitResidentEntry(Transform door)
    {
        var home=door.GetComponent<NpcHomeDoor>();
        if(home!=null)return home;
        home=door.gameObject.AddComponent<NpcHomeDoor>();
        var jamb=G("Resident room hinge",door);
        jamb.localPosition=new Vector3(-.43f,0,.05f);
        foreach(var part in door.Cast<Transform>().Where(t=>t.name=="Door Leaf"||t.name=="Door Handle"||t.name=="Letter Slot").ToArray())
            part.SetParent(jamb,true);
        home.door=jamb;
        var gate=door.Find("Security Gate");
        var hinge=G("Resident security gate hinge",gate);
        hinge.localPosition=new Vector3(-.48f,0,0);
        foreach(var part in gate.Cast<Transform>().Where(t=>t!=hinge&&t.name!="Gate Frame"&&t.name!="Gate Header"&&t.name!="Doorbell").ToArray())
            part.SetParent(hinge,true);
        home.gate=hinge;
        foreach(var child in jamb.GetComponentsInChildren<Transform>().Concat(hinge.GetComponentsInChildren<Transform>()))
            GameObjectUtility.SetStaticEditorFlags(child.gameObject,0);

        var aperture=new Bounds(new Vector3(0,1.065f,.125f),new Vector3(.86f,2.13f,.44f));
        foreach(var wall in door.parent.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled&&
            (r.name=="Tiled Wall"||r.name=="Plaster Wall"||r.name=="Skirting")&&r.bounds.size.x<.35f).ToArray())
            if(LiftLocalBounds(wall,door).Intersects(aperture))LiftCutRenderer(wall,door,new[]{aperture},"Resident doorway return");
        var entry=G("601 entry recess",door);
        B("Entry floor",entry,new Vector3(0,-.046f,.69f),new Vector3(.91f,.095f,1.36f),"Concrete");
        B("Entry ceiling",entry,new Vector3(0,2.20f,.69f),new Vector3(1.04f,.10f,1.36f),"Yellowed Plaster");
        B("Entry rear wall",entry,new Vector3(0,1.10f,1.38f),new Vector3(1.04f,2.22f,.10f),"Yellowed Plaster");
        foreach(float side in new[]{-.48f,.48f})
            B("Entry side wall",entry,new Vector3(side,1.10f,.71f),new Vector3(.10f,2.22f,1.42f),"Yellowed Plaster");
        return home;
    }
}
