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
    Transform[] guardItems=Array.Empty<Transform>();
    Transform packedBox;
    Vector3 packedDeskContact;
    static readonly Vector3 StorageContact=new(3.30f,14.50f,2.25f);
    RoomAccessLock storageDoor;
    static readonly Vector3 StoreEntry=new Vector3(1.94f,14.50f,1.90f);

    void BindSurveillance()
    {
        monitors=SceneObjects<CctvSystem>().FirstOrDefault();
    }

    void OnInteracted(IInteractionTarget target)
    {
        if(story==null||!story.Working||RunningSequence||Has("n3.cctv.office.done")||target==null)return;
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
            if(story.FatalSequenceActive)break;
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
        if(story.FatalSequenceActive)yield break;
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
            if(story.FatalSequenceActive)break;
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
        if(story.FatalSequenceActive)yield break;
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
        var desk=SceneObjects<Transform>().FirstOrDefault(item=>item.name=="Management Desk");
        if(desk==null)return;
        var paperAt=register.transform.position+new Vector3(-.22f,0,.32f);
        var desktop=BoundsOf(desk.gameObject);
        paperAt.x=Mathf.Clamp(paperAt.x,desktop.min.x+.13f,desktop.max.x-.13f);
        paperAt.z=Mathf.Clamp(paperAt.z,desktop.min.z+.13f,desktop.max.z-.13f);
        paperAt.y=desktop.max.y+.0006f;
        discrepancySlip=MakeDiscrepancySlip(paperAt,ink!=null?ink.font:null);
        discrepancySlip.gameObject.SetActive(false);
        var report=AddTarget("Report the maintenance discrepancy",paperAt+Vector3.up*.018f,new Vector3(.15f,.04f,.20f),
            ()=>AtWork&&Has("n3.register.seen")&&!Has("n3.records.reported"),()=>{
                if(ReviewDiscrepancy())ReportDiscrepancy();
            });
        report.transform.SetParent(discrepancySlip,true);
    }

    Transform discrepancySlip;

    Transform MakeDiscrepancySlip(Vector3 at,Font registeredFont)
    {
        var paper=new GameObject("Maintenance discrepancy slip",typeof(MeshFilter),typeof(MeshRenderer));
        paper.transform.SetParent(transform,false);
        paper.transform.SetPositionAndRotation(at,Quaternion.Euler(0,register.transform.eulerAngles.y+6,0));
        var sheet=new Mesh{name="Desk slip · curled edge"};
        sheet.vertices=new[]{
            new Vector3(-.065f,0,-.09f),new Vector3(.065f,0,-.09f),
            new Vector3(-.065f,0,.062f),new Vector3(.065f,0,.062f),
            new Vector3(-.065f,.0010f,.09f),new Vector3(.065f,.0023f,.09f)
        };
        sheet.uv=new[]{new Vector2(0,0),new Vector2(1,0),new Vector2(0,.84f),new Vector2(1,.84f),
            new Vector2(0,1),new Vector2(1,1)};
        sheet.triangles=new[]{0,2,1,1,2,3,2,4,3,3,4,5};
        sheet.RecalculateNormals();
        sheet.RecalculateBounds();
        paper.GetComponent<MeshFilter>().sharedMesh=sheet;
        restore.Add(()=>Destroy(sheet));
        var stock=RoomMaterial(new Color(.83f,.78f,.66f));
        var page=register.GetComponent<DeskPageInk>();
        if(page!=null)stock.SetTexture("_BaseMap",page.paperTexture);
        paper.GetComponent<MeshRenderer>().sharedMaterial=stock;

        var shader=Shader.Find("Apartment/World Text");
        if(shader!=null)
        {
            const string copy="MAINTENANCE\n\nREF. N3-ERR\nROOM 502\n\nLatch inspection\n\nMarked complete";
            var print=new GameObject("Printed maintenance record",typeof(TextMesh));
            print.transform.SetParent(paper.transform,false);
            print.transform.localPosition=new Vector3(-.051f,.0008f,.051f);
            print.transform.localRotation=Quaternion.Euler(90,0,0);
            var label=print.GetComponent<TextMesh>();
            label.font=registeredFont!=null?registeredFont:Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize=48;
            label.characterSize=.0075f;
            label.anchor=TextAnchor.UpperLeft;
            label.color=new Color(.11f,.10f,.085f);
            label.text=copy;
            label.font.RequestCharactersInTexture(copy,label.fontSize);
            var printMaterial=new Material(shader){mainTexture=label.font.material.mainTexture};
            print.GetComponent<MeshRenderer>().sharedMaterial=printMaterial;
            restore.Add(()=>Destroy(printMaterial));
        }
        return paper.transform;
    }
    internal void OnRegisterInspection(VisitorRegisterBook book)
    {
        if(book!=register||!story.Working||Has("n3.register.seen"))return;
        Mark("n3.register.open");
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
        if(!Has("n3.register.seen"))return;
        if(register.StoryInkEnabled==false)register.SetStoryInk("Aki","000","02:13",Has("n3.register.violation")?"02̸:1̷3":"");
        bool reported=Has("n3.records.reported");
        if(discrepancySlip!=null)discrepancySlip.gameObject.SetActive(!reported);
        if(!reported&&Ready&&!registerRuleArmed&&!Has("horror.complete.n3.register")&&InOffice&&StartRule("n3.register"))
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
        if(story.ActiveRuleId=="n3.register"&&(!InOffice||reported))
        {
            Mark("n3.register.end");registerRuleArmed=false;
        }
    }

    void WriteDeparture()=>story.Publish(StoryEventKind.Interaction,"n3.register.write");

    internal bool ReviewDiscrepancy()
    {
        if(!story.Working||!Has("n3.register.seen")||Has("n3.records.reported"))return false;
        if(!Has("n3.records.reviewed"))Mark("n3.records.reviewed");
        return true;
    }

    internal bool ReportDiscrepancy()
    {
        if(!ReviewDiscrepancy())return false;
        story.PlayDialogue("n3.discrepancy");
        story.SetMaintenance("N3-ERR","Disputed · sent to management");
        story.AddRecord("Unauthored 502 maintenance entry","Aki reported a latch inspection marked complete under her name. No visit was made.");
        story.Send("Maintenance","I haven't inspected 502. The latch check was already marked complete. Can you look into it?",true);
        Mark("n3.records.reported");
        story.Presentation.Notify("Discrepancy sent to maintenance.");
        if(story.ActiveRuleId=="n3.register")Mark("n3.register.end");
        registerRuleArmed=false;
        return true;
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
        var belongings=SceneObjects<NarrativeInteractable>().Where(IsFormerGuardBelonging).ToArray();
        guardItems=belongings.Select(item=>item.transform).Distinct().ToArray();
        if(guardItems.Length>0)
        {
            var notebook=belongings.FirstOrDefault(item=>item.document.documentId=="guard-logbook")?.gameObject;
            Bounds book=BoundsOf(notebook??guardItems[0].gameObject);
            packedDeskContact=new Vector3(book.center.x,book.min.y,book.center.z);
            AddTarget("Sort and pack the former guard's belongings",book.center+new Vector3(-.04f,.12f,.015f),
                new Vector3(.48f,.16f,.36f),()=>AtWork&&!Has("n3.storage.packed"),PackBelongings);
            AddTarget("Pick up the packed box",packedDeskContact+Vector3.up*.18f,new Vector3(.48f,.35f,.48f),
                ()=>AtWork&&Has("n3.storage.packed")&&!Has("n3.storage.carried")&&!Has("n3.storage.done"),()=>
                {
                    Mark("n3.storage.carried");
                    story.Presentation.Notify("Box collected. Take the Room 602 key from the office key board.");
                });
        }
        storageDoor=SceneObjects<RoomAccessLock>().FirstOrDefault(door=>door.roomNumber=="602");
        var room=SceneObjects<Transform>().FirstOrDefault(part=>part.name=="Room 602");
        if(storageDoor?.entrance==null||room==null)return;
        packedBox=MakeStoredCarton(room,transform,.39f);
        if(packedBox==null)return;
        packedBox.gameObject.SetActive(false);
        AddTarget("Set the box down",StorageContact+Vector3.up*.67f,new Vector3(1.08f,1.34f,1.26f),
            CanStoreBelongings,StoreBelongings);
    }

    internal static bool IsFormerGuardBelonging(NarrativeInteractable item)=>
        item.document?.documentId is "guard-jacket" or "coffee-mug" or "employee-id" or "guard-logbook" or "unfinished-note";

    internal static Transform MakeStoredCarton(Transform room,Transform parent,float width=.39f)
    {
        var carton=room.Cast<Transform>().FirstOrDefault(part=>part.name=="Delivery Carton");
        if(carton==null)return null;
        var box=Instantiate(carton,parent,true);
        box.name="Former guard's packed belongings";
        foreach(var script in box.GetComponentsInChildren<MonoBehaviour>())script.enabled=false;
        foreach(var collider in box.GetComponentsInChildren<Collider>())collider.enabled=false;
        foreach(var body in box.GetComponentsInChildren<Rigidbody>()){body.isKinematic=true;body.detectCollisions=false;}
        box.rotation=Quaternion.Euler(0,-8,0);
        var bounds=BoundsOf(box.gameObject);
        box.localScale*=width/Mathf.Max(.01f,Mathf.Max(bounds.size.x,bounds.size.z));
        SeatCarton(box,StorageContact);
        return box;
    }

    static void SeatCarton(Transform box,Vector3 contact)
    {
        var bounds=BoundsOf(box.gameObject);
        box.position+=contact-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
    }

    bool CanStoreBelongings()=>AtWork&&storageDoor.entrance.open&&
        (storageDoor.gate==null||storageDoor.gate.open)&&Has("n3.storage.carried")&&!Has("n3.storage.done")&&
        Position.x is >2.10f and <4.76f&&Mathf.Abs(Position.z-StorageContact.z)<1.20f&&
        Mathf.Abs(Position.y-StorageContact.y)<.45f;

    void PackBelongings()
    {
        EventId="N3-15";Stage="Packing the jacket, mug and notebook";
        OfficeInteractionAudio.Play(this,"Guard Belongings Packing",.5f,packedDeskContact+Vector3.up*.12f,maxDistance:6);
        story.PlayDialogue("n3.storage");
        story.AddRecord("Former guard's notebook","Several pages have been torn out. On the last intact page: 'Don't put a time in the book. There's no camera in the office.'");
        Mark("n3.storage.packed");
    }

    void StoreBelongings()
    {
        if(!CanStoreBelongings())return;
        Stage="Packed box in Room 602";
        Mark("n3.storage.done");
        story.AddRecord("Former guard's belongings","Packed the jacket, mug and damaged notebook in a box and placed it in the communal storage room, 602.");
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
        if(packedBox==null)return;
        bool display=stored||packed&&!Has("n3.storage.carried");
        if(packedBox.gameObject.activeSelf==display&&(!display||stored==(packedBox.position.y>10)))return;
        packedBox.gameObject.SetActive(display);
        if(display)SeatCarton(packedBox,stored?StorageContact:packedDeskContact);
    }
}
