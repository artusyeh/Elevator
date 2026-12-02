using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

internal sealed partial class NightThreeScene
{
    CctvSystem monitors;
    CctvMonitor requestedMonitor,disabledMonitor;
    CctvChannel abnormalChannel;
    Camera originalCamera,temporaryCamera;
    Vector3 firstFigureSpot,nearFigureSpot;
    bool feedSwitchedOff;
    float monitorRequestedAt;
    VisitorRegisterBook register;
    bool registerRuleArmed;
    bool registerWasDistorted;
    Transform[] guardItems=Array.Empty<Transform>(),shelfContents=Array.Empty<Transform>();
    Transform storeDoor;
    bool storeOpen;
    static readonly Vector3 StoreEntry=new Vector3(1.81f,14.54f,5.05f);
    const float shelfX=3.02f, shelfZ=5.12f;

    void BindSurveillance()
    {
        monitors=SceneObjects<CctvSystem>().FirstOrDefault();
    }

    void OnInteracted(IInteractionTarget target)
    {
        if(story==null||!story.Working||target==null)return;
        var monitor=target as CctvMonitor??(target as CctvControl)?.monitor;
        if(monitor==null||!InOffice)return;
        requestedMonitor=monitor;
        monitorRequestedAt=Time.time;
    }

    bool Watching(CctvMonitor monitor)
    {
        if(monitor==null||monitor.screen==null||!InOffice||scan.phoneOpen||scan.menuOpen||scan.documentOpen)return false;
        var look=monitor.screen.bounds.center-Eye.position;
        return look.magnitude<5.1f&&Vector3.Angle(Eye.forward,look)<19.5f;
    }

    void UpdateSurveillance()
    {
        if(requestedMonitor==null||monitors==null||!Ready||!InOffice||
            Time.time-monitorRequestedAt>4.25f)return;
        var target=requestedMonitor;
        requestedMonitor=null;
        if(!Has("n3.cctv.burst"))
            StartEvent("N3-11",CctvBurst());
        else if(!Has("n3.cctv.white.done")&&StartRule("n3.white"))
            StartEvent("N3-12",WomanOnCctv(target));
        else if(Has("n3.cctv.white.done")&&!Has("n3.cctv.office.done")&&StartRule("n3.officefeed"))
            StartEvent("N3-13",ImpossibleOffice(target));
    }

    IEnumerator CctvBurst()
    {
        Stage="CRT static";
        var channels=monitors.monitors.Where(m=>m!=null).Select(m=>monitors.channels[m.ChannelIndex]).Distinct().ToArray();
        var original=channels.Select(c=>c.scriptedSignalLoss).ToArray();
        Sound("The CRT signal drifts",monitors.monitors.First(m=>m!=null).transform.position,
            Resources.Load<AudioClip>("Audio/Entity/CRT Signal Drift"),.73f,9);
        for(int i=0;i<channels.Length;i++)channels[i].scriptedSignalLoss=true;
        yield return new WaitForSeconds(1.05f);
        for(int i=0;i<channels.Length;i++)channels[i].scriptedSignalLoss=original[i];
        Mark("n3.cctv.burst");
    }

    IEnumerator WomanOnCctv(CctvMonitor monitor)
    {
        Stage="Woman in white on 4F feed";
        var channel=monitors.channels.FirstOrDefault(c=>c.cameraNumber==5);
        if(channel==null||channel.cameraSource==null){Mark("n3.white.end");Mark("n3.cctv.white.done");yield break;}
        int index=Array.IndexOf(monitors.channels,channel);
        monitor.Select(index);
        firstFigureSpot=new Vector3(.15f,8.74f,8.33f);
        nearFigureSpot=new Vector3(1.14f,8.74f,10.42f);
        SpawnFigure(firstFigureSpot,Vector3.back);
        PlayFigure("Idle",.18f);
        float watched=0,away=0;
        bool leftChannel=false;
        for(float t=0;t<19&&story.ActiveRuleId=="n3.white";t+=Time.deltaTime)
        {
            bool onChannel=monitor.ChannelIndex==index;
            if(!onChannel){leftChannel=true;away+=Time.deltaTime;}
            else if(Watching(monitor))
            {
                watched+=Time.deltaTime;
                if(!Has("n3.white.violation"))
                {
                    if(leftChannel)story.Publish(StoryEventKind.Interaction,"n3.white.return");
                    else if(Keyboard.current?.zKey.wasPressedThisFrame==true)
                    {
                        channel.SetZoom(1.65f);
                        story.Publish(StoryEventKind.Interaction,"n3.white.zoom");
                    }
                    else if(watched>5.5f)story.Publish(StoryEventKind.Interaction,"n3.white.watch");
                }
            }
            if(Has("n3.white.violation"))
            {
                Stage="The figure is closer";
                if(figure!=null)figurePlacement.Place(nearFigureSpot);
                yield return new WaitForSeconds(.67f);
                channel.scriptedSignalLoss=true;
                Sound("Presence inside the 4F feed",monitor.transform.position,
                    Resources.Load<AudioClip>("Audio/Entity/CRT Presence"),.83f,7);
                yield return new WaitForSeconds(1.5f);
                channel.scriptedSignalLoss=false;
                break;
            }
            if(away>6||!InOffice)break;
            yield return null;
        }
        channel.SetZoom(1);
        if(figure!=null)Destroy(figure);
        Mark("n3.white.end");
        Mark("n3.cctv.white.done");
    }

    IEnumerator ImpossibleOffice(CctvMonitor monitor)
    {
        int index=monitor.ChannelIndex;
        abnormalChannel=monitors.channels[index];
        originalCamera=abnormalChannel.cameraSource;
        if(originalCamera==null){Mark("n3.officefeed.end");Mark("n3.cctv.office.done");yield break;}
        temporaryCamera=new GameObject("Temporary impossible viewpoint").AddComponent<Camera>();
        temporaryCamera.transform.SetParent(transform,false);
        temporaryCamera.CopyFrom(originalCamera);
        temporaryCamera.enabled=false;
        temporaryCamera.transform.position=new Vector3(-5.65f,2.39f,5.61f);
        temporaryCamera.transform.rotation=Quaternion.LookRotation(new Vector3(-3.8f,1.1f,3.0f)-temporaryCamera.transform.position);
        temporaryCamera.fieldOfView=64;
        abnormalChannel.cameraSource=temporaryCamera;
        disabledMonitor=monitor;feedSwitchedOff=false;
        Stage="Office viewport · E cuts feed";
        story.PlayDialogue("n3.impossible");
        float watch=0;
        for(float t=0;t<18&&story.ActiveRuleId=="n3.officefeed";t+=Time.deltaTime)
        {
            if(feedSwitchedOff||!InOffice)break;
            if(Watching(monitor))
            {
                watch+=Time.deltaTime;
                if(watch>6.2f||Keyboard.current?.zKey.wasPressedThisFrame==true)
                    story.Publish(StoryEventKind.Interaction,"n3.officefeed.watch");
            }
            if(Has("n3.officefeed.violation"))
            {
                Stage="Impossible camera change";
                var cameraPosition=new Vector3(-2.54f,1.96f,2.61f);
                temporaryCamera.transform.SetPositionAndRotation(cameraPosition,
                    Quaternion.LookRotation(new Vector3(-4.14f,1.26f,4.88f)-cameraPosition));
                Sound("The office feed comes too close",monitor.transform.position,
                    Resources.Load<AudioClip>("Audio/Entity/CRT Presence"),.76f,7);
                yield return new WaitForSeconds(2);
                break;
            }
            yield return null;
        }
        if(feedSwitchedOff)yield return new WaitForSeconds(.85f);
        CleanCamera();
        Mark("n3.officefeed.end");
        Mark("n3.cctv.office.done");
        story.SetMaintenance("N3-CCTV","Reported");
        story.AddRecord("Surveillance checks","Several screens briefly lost signal. One feed had an unrecognized view. Leave the recorder on for the day crew.");
    }

    internal bool CutFeed(CctvMonitor monitor,bool execute)
    {
        if(monitor==null||monitor!=disabledMonitor)return false;
        if(execute)
        {
            feedSwitchedOff=true;
            monitor.SetTemporaryPowerOff(true);
        }
        return true;
    }

    void CleanCamera()
    {
        if(abnormalChannel!=null)abnormalChannel.cameraSource=originalCamera;
        if(disabledMonitor!=null)disabledMonitor.SetTemporaryPowerOff(false);
        if(temporaryCamera!=null)Destroy(temporaryCamera.gameObject);
        abnormalChannel=null;originalCamera=null;temporaryCamera=null;
        disabledMonitor=null;feedSwitchedOff=false;
    }

    void BindRecords()
    {
        register=SceneObjects<VisitorRegisterBook>().FirstOrDefault();
        if(register==null)return;
        var ink=register.liveRows.LastOrDefault()?.timeOut;
        Vector3 write=ink!=null?ink.transform.position:register.transform.position;
        AddTarget("Fill Aki's departure time",write+Vector3.up*.024f,new Vector3(.155f,.040f,.11f),
            ()=>AtWork&&registerRuleArmed&&!Has("n3.register.violation")&&!scan.documentOpen,WriteDeparture);
        var paperAt=register.transform.position+new Vector3(-.22f,.034f,.32f);
        var paper=Prop("Maintenance discrepancy slip",paperAt,new Vector3(.14f,.008f,.19f),RoomMaterial(new Color(.63f,.56f,.42f)));
        paper.gameObject.SetActive(false);
        discrepancySlip=paper;
        AddTarget("Report the maintenance discrepancy",paperAt+Vector3.up*.027f,new Vector3(.18f,.068f,.22f),
            ()=>AtWork&&Has("n3.register.seen")&&!Has("n3.records.reported"),ReportDiscrepancy);
    }

    Transform discrepancySlip;
    internal void OnRegisterInspection(VisitorRegisterBook book)
    {
        if(book!=register||!AtWork||!Has("n3.register.open")||Has("n3.register.seen"))return;
        register.SetStoryInk("Aki","000","02:13","");
        EventId="N3-14";Stage="An unfamiliar register entry";
        Mark("n3.register.seen");
        story.SetMaintenance("N3-ERR","Completed");
        story.AddRecord("Register discrepancy","An entry in Aki's name lists Room 000 at 02:13. The departure field is empty.");
        story.PlayDialogue("n3.register");
    }

    void UpdateRecords()
    {
        if(register==null)return;
        if(!Has("n3.register.open")&&story.FinishedWorkCount>=3&&Idle)Mark("n3.register.open");
        if(!Has("n3.register.seen"))return;
        if(register.StoryInkEnabled==false)register.SetStoryInk("Aki","000","02:13",Has("n3.register.violation")?"02̸:1̷3":"");
        if(discrepancySlip!=null)discrepancySlip.gameObject.SetActive(!Has("n3.records.reported"));
        if(Ready&&!registerRuleArmed&&!Has("horror.complete.n3.register")&&InOffice&&StartRule("n3.register"))
        {
            registerRuleArmed=true;EventId="N3-14";Stage="Departure field blank";
        }
        if(Has("n3.register.violation")&&!registerWasDistorted)
        {
            registerWasDistorted=true;
            register.SetStoryInk("A̸k̷i","0̴0̸0","02:13","02̸:1̷3");
            Stage="Ink distortion";
            Mark("n3.register.end");registerRuleArmed=false;
        }
        if(registerRuleArmed&&!InOffice)
        {
            Mark("n3.register.end");registerRuleArmed=false;
        }
    }

    void WriteDeparture()=>story.Publish(StoryEventKind.Interaction,"n3.register.write");

    void ReportDiscrepancy()
    {
        story.PlayDialogue("n3.discrepancy");
        story.SetMaintenance("N3-ERR","Disputed · sent to management");
        story.AddRecord("Unauthored 502 maintenance entry","Aki reported a latch inspection marked complete under her name. No visit was made.");
        story.Send("Maintenance","I haven't inspected 502. The latch check was already marked complete. Can you look into it?",true);
        Mark("n3.records.reported");
        // Keep the blank departure line actionable for the rest of work, unless Aki has already attempted to fill it.
        if(registerRuleArmed){Mark("n3.register.end");registerRuleArmed=false;}
    }

    Material RoomMaterial(Color color)
    {
        var material=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=color};
        material.SetFloat("_Smoothness",.16f);
        restore.Add(()=>{if(material!=null)Destroy(material);});
        return material;
    }

    Transform Prop(string title,Vector3 at,Vector3 size,Material material,bool solid=false)
    {
        var part=GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name=title;part.transform.SetParent(transform,false);part.transform.position=at;part.transform.localScale=size;
        part.GetComponent<Renderer>().sharedMaterial=material;
        part.GetComponent<Collider>().enabled=solid;
        return part.transform;
    }

    void BindStorage()
    {
        var furnishings=SceneObjects<NarrativeInteractable>();
        guardItems=new[]{"guard-jacket","coffee-mug","guard-logbook"}.Select(id=>
            furnishings.FirstOrDefault(item=>item.document?.documentId==id)?.transform).Where(t=>t!=null).ToArray();
        if(guardItems.Length>0)
        {
            Bounds book=BoundsOf(guardItems.Last().gameObject);
            AddTarget("Sort and pack the former guard's belongings",book.center+new Vector3(-.04f,.12f,.015f),
                new Vector3(.48f,.16f,.36f),()=>AtWork&&!Has("n3.storage.packed"),PackBelongings);
        }
        var parts=SceneObjects<Transform>();
        var entrance=parts.Where(t=>t.name=="Apartment Door").OrderBy(t=>Vector3.Distance(t.position,StoreEntry)).FirstOrDefault();
        if(entrance!=null&&Vector3.Distance(entrance.position,StoreEntry)<.25f)
            ConfigureStorageEntrance(entrance,parts);
        Material plywood=RoomMaterial(new Color(.21f,.15f,.091f));
        Material masonry=RoomMaterial(new Color(.34f,.33f,.25f));
        Prop("604 storage floor",new Vector3(2.90f,14.45f,5.05f),new Vector3(1.87f,.10f,1.8f),masonry,true);
        Prop("604 storage rear",new Vector3(3.88f,15.78f,5.05f),new Vector3(.12f,2.55f,1.82f),masonry,true);
        Prop("604 storage side A",new Vector3(2.93f,15.78f,4.16f),new Vector3(1.94f,2.55f,.12f),masonry,true);
        Prop("604 storage side B",new Vector3(2.93f,15.78f,5.94f),new Vector3(1.94f,2.55f,.12f),masonry,true);
        Prop("604 storage ceiling",new Vector3(2.93f,17.09f,5.05f),new Vector3(1.94f,.12f,1.82f),masonry,true);
        Prop("604 stock shelf",new Vector3(3.53f,15.32f,shelfZ),new Vector3(.64f,.08f,1.14f),plywood,true);
        Prop("604 stock shelf upper",new Vector3(3.54f,16.02f,shelfZ),new Vector3(.66f,.06f,1.14f),plywood,true);
        foreach(float z in new[]{4.58f,5.67f})
            Prop("604 shelf support",new Vector3(3.53f,15.30f,z),new Vector3(.63f,1.6f,.06f),plywood,true);
        var light=new GameObject("604 service lamp").AddComponent<Light>();
        light.transform.SetParent(transform,false);light.transform.position=new Vector3(3.38f,16.91f,5.15f);
        light.type=LightType.Point;light.range=2.9f;light.shadows=LightShadows.Hard;light.intensity=.79f;light.color=new Color(.91f,.85f,.68f);
        AddTarget("Open Room 604 storage",StoreEntry+new Vector3(-.06f,1.03f,0),new Vector3(.23f,.52f,.68f),
            ()=>AtWork&&!storeOpen&&Has("n3.storage.packed"),()=>storeOpen=true);
        AddTarget("Store the former guard's belongings",new Vector3(shelfX+.10f,15.49f,shelfZ),new Vector3(.27f,.27f,.70f),
            ()=>AtWork&&storeOpen&&Has("n3.storage.packed")&&!Has("n3.storage.done"),StoreBelongings);
        shelfContents=guardItems.Select((item,i)=>ShelfCopy(item,i)).ToArray();
    }

    Transform ShelfCopy(Transform item,int index)
    {
        var copy=Instantiate(item,transform,true);
        copy.name=item.name+" · 604 storage";
        foreach(var script in copy.GetComponentsInChildren<MonoBehaviour>())script.enabled=false;
        foreach(var collider in copy.GetComponentsInChildren<Collider>())collider.enabled=false;
        copy.rotation=Quaternion.Euler(index==0?68:0,90,0);
        Bounds bounds=BoundsOf(copy.gameObject);
        Vector3 target=new Vector3(3.49f,15.365f,4.72f+index*.38f);
        copy.position+=new Vector3(target.x-bounds.center.x,target.y-bounds.min.y,target.z-bounds.center.z);
        copy.gameObject.SetActive(false);
        return copy;
    }

    void ConfigureStorageEntrance(Transform entrance,Transform[] parts)
    {
        foreach(var child in entrance.GetComponentsInChildren<Transform>())
        {
            if(child.name!="Door Leaf"&&child.name!="Security Gate")continue;
            bool original=child.gameObject.activeSelf;
            restore.Add(()=>{if(child!=null)child.gameObject.SetActive(original);});
            if(child.name=="Door Leaf")
            {
                storeDoor=new GameObject("Storage hinge").transform;
                storeDoor.SetParent(transform,false);storeDoor.position=new Vector3(1.945f,14.5f,5.44f);
                var leaf=Instantiate(child,storeDoor,true);leaf.name="Room 604 door leaf";
            }
            child.gameObject.SetActive(false);
        }
        const float from=4.62f,to=5.48f;
        foreach(var part in parts)
        {
            string parent=part.parent?.name;
            if((parent!="Residential Corridor"&&parent!="Opening 602")||
                (part.name!="Tiled Wall"&&part.name!="Plaster Wall"&&part.name!="Skirting")||
                Mathf.Abs(part.position.x-2.09f)>.17f||part.position.y<14.49f||part.position.y>17.09f||
                !part.TryGetComponent<BoxCollider>(out var wall))continue;
            Bounds bounds=wall.bounds;
            if(bounds.min.z>=from||bounds.max.z<=to)continue;
            void Keep(float a,float b)
            {
                var copy=Instantiate(part,transform,true);copy.name=part.name+" · beside 604";
                Vector3 scale=copy.localScale;scale.z*=(b-a)/bounds.size.z;copy.localScale=scale;
                copy.position+=Vector3.forward*((a+b)*.5f-bounds.center.z);
            }
            Keep(bounds.min.z,from);Keep(to,bounds.max.z);
            part.gameObject.SetActive(false);
            restore.Add(()=>{if(part!=null)part.gameObject.SetActive(true);});
        }
    }

    void PackBelongings()
    {
        EventId="N3-15";Stage="Packing the jacket, mug and notebook";
        story.PlayDialogue("n3.storage");
        story.AddRecord("Former guard's notebook","Several pages have been torn out. On the last intact page: 'Don't put a time in the book. There's no camera in the office.'");
        Mark("n3.storage.packed");
    }

    void StoreBelongings()
    {
        Stage="On the shelf in 604";
        Mark("n3.storage.done");
        story.AddRecord("Former guard's belongings","Packed the jacket, mug and damaged notebook and put them on the storage shelf in Room 604.");
    }

    void UpdateStorage()
    {
        bool packed=Has("n3.storage.packed"),stored=Has("n3.storage.done");
        foreach(var item in guardItems)
        {
            if(item.gameObject.activeSelf==packed)
            {
                bool original=item.gameObject.activeSelf;
                if(packed)restore.Add(()=>{if(item!=null)item.gameObject.SetActive(original);});
                item.gameObject.SetActive(!packed);
            }
        }
        foreach(var item in shelfContents)if(item.gameObject.activeSelf!=stored)item.gameObject.SetActive(stored);
        if(storeDoor!=null)storeDoor.rotation=Quaternion.RotateTowards(storeDoor.rotation,Quaternion.Euler(0,storeOpen?-80:0,0),Time.deltaTime*110);
    }
}
