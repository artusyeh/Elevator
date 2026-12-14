using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

internal sealed partial class LateNightCallbacks
{
    Transform washer,Room502Mark;
    RoomAccessLock laundryDoor,room404Door;
    Transform vacantDoor;
    Transform vacantParent;
    Quaternion vacantRest;
    Vector3 vacantPosition;
    bool vacantOpened;
    readonly List<(Collider collider,Renderer renderer,bool visible)> vacantWallSections=new();
    Material soot;
    bool report404,washerKnock;
    float nextCeiling404;
    static readonly Vector3 Ceiling404=new(3.42f,11.37f,5.04f);

    void BindRoomPayoffs()
    {
        foreach(var room in FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None))
        {
            if(room.roomNumber=="306")laundryDoor=room;
            if(room.roomNumber=="404")room404Door=room;
        }
        Room502Mark=GameObject.Find("502 Doorway - Vacant")?.transform;
        washer=MaintenancePhotography.Washer();
        if(night==5&&laundryDoor!=null)
        {
            laundryDoor.locked=false;
            laundryDoor.entrance?.SetLocked(false);
            if(laundryDoor.gate!=null)laundryDoor.gate.locked=false;
        }
        if(night>=5&&washer!=null)BuildDisconnectedLead();
        if(night==5&&washer!=null&&Done("photo.evidence.n5.306"))
        {
            var drum=washer.GetComponentsInChildren<Transform>(true).FirstOrDefault(item=>item.name=="drum");
            var door=washer.GetComponentsInChildren<Transform>(true).FirstOrDefault(item=>item.name=="door");
            if(door!=null)MakeWasherDoorHinge(door).localRotation=Quaternion.Euler(0,-66,0);
            BindStoppedWasher(WasherFront(door,drum));
        }
        if(night is 5 or 6 or 7&&room404Door!=null)
        {
            var room=GameObject.Find("Room 404")?.transform;
            var chair=room?.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(item=>item.name=="wooden-chair"||item.name=="chair");
            if(chair!=null)
            {
                chair.position+=chair.right*.15f;
                chair.Rotate(0,31,0,Space.World);
            }
            ScratchMarks();
        }
        if(night==6||night==5&&Done("n5.404.report"))Authorize404Access();
        if(night==7)
            Interaction("Inspect the ceiling damage in 404",Ceiling404-Vector3.up*.05f,new Vector3(.65f,.18f,.65f),
                ()=>Available&&In404()&&!Done("n7.404.checked"),()=>
                {
                    story.AddRecord("Room 404 · Final inspection","The apartment is vacant. Scratches and impact damage remain on the ceiling.");
                    Mark("n7.404.checked");
                });
        if(night==5&&Room502Mark!=null)
        {
            // A retry can resume after the bag inspection while Aki is still in
            // the room. Rebuild the same open doorway before restoring movement.
            if(Done("n5.502.bag.checked"))Open502();
            var point=Room502Mark.position;
            point.x=Mathf.Clamp(point.x,-1.83f,1.83f);
            point.y=12.74f;
            Interaction("Open vacant Room 502",point,new Vector3(.36f,.65f,.83f),
                ()=>Available&&Done("n5.502.assigned")&&!vacantOpened,()=>Begin("n5.502.payoff",Room502Evidence(point)));
        }
    }

    void UpdateRoomPayoffs()
    {
        if(night==4&&Done("n4.outage")&&!Done("n4.power.restored")&&!Done("n4.404.overhead")&&Near(room404Door?.transform,2.6f))
            Begin("n4.404.overhead",Room404DuringOutage());
        else if(night==5)
        {
            if(Done("n5.502.bag.checked")&&!Done("n5.502.payoff")&&Near(Room502Mark,4.5f))
            {
                var point=Room502Mark.position;point.y=12.74f;
                Begin("n5.502.payoff",Room502Evidence(point));
                return;
            }
            if(!report404&&story.FinishedWorkCount>=1&&!Done("n5.404.report"))
            {
                report404=true;
                story.Send("Supervisor","The family in 404 called again. They said something had come through the ceiling. I can't get them on the phone. If it’s safe, take a photo of anything damaged.",messageId:"n5.404.report");
                story.AddRecord("Room 404 · Follow-up","The residents reported movement inside the room after earlier knocks in the ceiling. Management has authorized a damage check.");
                Authorize404Access();
                Mark("n5.404.report");
            }
        }
        else if(night is 6 or 7)
        {
            if(!washerKnock&&washer!=null&&Near(washer,2.3f))
            {
                washerKnock=true;
                Sound(Metal,washer.position+Vector3.up*.4f,.36f,6);
            }
            if(night==6&&In404()&&Done("n6.window.seen")&&!Done("n6.404.reveal")&&story.CanStagePhysicalApparition&&
                Time.time>=nextCeiling404&&story.MonsterAwayFrom(4))
                Begin("n6.404.reveal",Ceiling404Encounter());
        }
    }

    void Authorize404Access()
    {
        if(room404Door?.entrance==null)return;
        room404Door.locked=false;
        room404Door.entrance.SetLocked(false);
        if(room404Door.gate!=null)room404Door.gate.locked=false;
    }

    bool In404()=>Feet.x>2.23f&&Feet.x<5.1f&&Feet.y is >8.40f and <9.2f&&Feet.z is >3.58f and <6.52f;

    bool BeginNightFivePhotoEncounter()
    {
        if(Done("n5.404.report")&&!Done("n5.404.evidence")&&In404())
        {
            Begin("n5.404.evidence",Photograph404());
            return true;
        }
        if(!Done("n5.306.evidence")&&InLaundry())
        {
            Begin("n5.306.evidence",WasherPayoff());
            return true;
        }
        return false;
    }

    bool InLaundry()=>washer!=null&&Feet.x>2.07f&&Near(washer,3.25f);

    IEnumerator Room404DuringOutage()
    {
        Mark("n4.404.overhead");
        Vector3 start=new(1.52f,11.26f,4.57f);
        for(int i=0;i<3;i++)
        {
            Sound(Metal,start+Vector3.forward*(i*.63f),.42f,7f);
            yield return new WaitForSeconds(.59f);
        }
        var shape=HallwayEntity.Spawn(transform,new Vector3(.66f,8.74f,5.6f),Vector3.back);
        if(shape!=null)
        {
            shape.SetCameraOnly(PhoneCameraSubject.Appearance.PhotographOnly);
            shape.SurfacePose("CeilingCrawl",start+Vector3.forward,Vector3.down,Vector3.forward,0,.6f,ceilingCrawl:true,progress:.37f);
            yield return new WaitForSeconds(9f);
            Destroy(shape.gameObject);
        }
    }

    IEnumerator Photograph404()
    {
        story.Presentation.Notify("Photograph the ceiling damage in Room 404.");
        var shape=HallwayEntity.Spawn(transform,new Vector3(3.91f,8.74f,5.6f),Vector3.left);
        if(shape!=null)
        {
            shape.SetCameraOnly(PhoneCameraSubject.Appearance.PhotographOnly);
            shape.SurfacePose("CeilingCrawl",Ceiling404+Vector3.right*.41f,Vector3.down,Vector3.back,0,.72f,
                ceilingCrawl:true,progress:.57f);
        }
        while(Player!=null&&In404()&&!Done("photo.evidence.n5.404"))yield return null;
        if(Done("photo.evidence.n5.404")&&!Done("n5.404.evidence"))
        {
            Mark("n5.404.evidence");
            story.AddRecord("Room 404 · Photographic evidence","Aki photographed scratches in the ceiling. Nobody came to the door.");
        }
        if(shape!=null)Destroy(shape.gameObject);
    }

    IEnumerator Ceiling404Encounter()
    {
        Vector3 floor=new(3.20f,8.74f,5.85f);
        if(!Physics.Raycast(floor+Vector3.up*.73f,Vector3.up,out var roof,2.45f,
           Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||roof.normal.y>-.80f)yield break;
        var figure=HallwayEntity.Spawn(transform,Ground(floor),Vector3.back,revealFace:true);
        if(figure==null)yield break;
        var support=roof.point+Vector3.down*.055f;
        var originalLayers=figure.GetComponentsInChildren<Transform>(true);
        var layers=originalLayers.Select(part=>part.gameObject.layer).ToArray();
        var cameraOnly=figure.gameObject.AddComponent<PhoneCameraSubject>();
        var practical=GameObject.Find("Room 404")?.GetComponentInChildren<Light>();
        float brightness=practical!=null?practical.intensity:0;
        string checkpoint=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before entering the Room 404 encounter",
            new Vector3(.95f,8.74f,5.13f),floor);
        float seenFor=0;
        Vector3 target=Ground(new Vector3(2.53f,8.74f,5.03f));
        for(float t=0;t<15f&&Player!=null&&In404();t+=Time.deltaTime)
        {
            if(Mathf.FloorToInt(t*1.4f)!=Mathf.FloorToInt((t-Time.deltaTime)*1.4f))
                Sound(Metal,support+Vector3.right*.2f,.31f,6f);
            var from=roof.point+Vector3.up*.035f;
            Vector3 change=Vector3.back*Mathf.Min(.62f,t*.10f);
            if(Physics.Raycast(from+change+Vector3.down*.40f,Vector3.up,out var nextRoof,.62f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&nextRoof.normal.y<-.80f)
            {
                support=nextRoof.point+Vector3.down*.055f;
                figure.SurfacePose("CeilingCrawl",support,Vector3.down,Vector3.back,
                    t<6.2f?Time.deltaTime*.10f:0,Time.deltaTime,ceilingCrawl:true);
            }
            if(practical!=null)practical.intensity=brightness*(GameOptions.Current.reducedFlashing?.58f:.48f+.46f*Mathf.Abs(Mathf.Sin(t*13)));
            bool camera=Player.phoneOpen&&Player.GetComponentInChildren<PhoneControls>(true)?.applications?.CurrentPage==PhoneApplications.Page.Camera;
            bool looking=(!Player.phoneOpen||camera)&&
                Vector3.Angle(Player.eyes.transform.forward,support-Player.eyes.transform.position)<(camera?38:24);
            seenFor=Mathf.MoveTowards(seenFor,looking?1.05f:0,Time.deltaTime*(looking?(camera?1f:.40f):1f));
            if(seenFor<1.05f){yield return null;continue;}
            Mark("n6.404.reveal");
            story.AddRecord("Room 404 · Scraping overhead","Aki traced the scraping to something moving across the ceiling.");
            cameraOnly.enabled=false;
            for(int i=0;i<originalLayers.Length;i++)originalLayers[i].gameObject.layer=layers[i];
            foreach(var renderer in figure.GetComponentsInChildren<Renderer>(true))renderer.forceRenderingOff=false;
            Sound("Audio/Entity/Window Pressure",support,.83f,12f);
            PlayerFearAudio.React(PlayerFearAudio.Reaction.Terror,PlayerFearAudio.Context.Ceiling404,handset:camera);
            if(HasshakuSurfaceRoute.TryRoom404(Feet,out var walls))
            {
                walls.EnterFromCeiling(support);
                while(Player!=null&&In404()&&walls.Tick(figure,Time.deltaTime))yield return null;
                target=walls.End;
            }
            else
            {
                for(float drop=0;drop<.76f&&In404();drop+=Time.deltaTime)
                    yield return DropFrame(drop);
            }
            if(Player==null||!In404())break;
            var facing=Vector3.ProjectOnPlane(Feet-target,Vector3.up);
            if(walls==null)figure.FinishSurface(target,facing.sqrMagnitude>.01f?facing.normalized:Vector3.left);
            var pursuit=new EntityPatrol(figure,new[]{target},6,allowSurface:false);
            for(float chase=0;chase<5.5f&&In404();chase+=Time.deltaTime)
            {
                pursuit.Tick(Player,false,Time.deltaTime);
                if(pursuit.State==EntityPatrol.Mode.Chasing&&!pursuit.Captured)
                    PlayerFearAudio.TrackPursuit(this,Vector3.Distance(Feet,pursuit.Position),pursuit.SeesPlayer,
                        PlayerFearAudio.Context.Ceiling404);
                if(pursuit.Captured){story.LethalViolation("H01",checkpoint,pursuit.CaptureMotion,figure.Floor);break;}
                yield return null;
            }
            PlayerFearAudio.EndPursuit(this);
            break;
        }
        if(practical!=null)practical.intensity=brightness;
        if(figure!=null)Destroy(figure.gameObject);
        nextCeiling404=Time.time+7.5f;

        IEnumerator DropFrame(float t)
        {
            float blend=Mathf.SmoothStep(0,1,t/.76f);
            figure.SurfacePose("CeilingDrop",Vector3.Lerp(support,target,blend),
                Quaternion.AngleAxis(180*(1-blend),Vector3.forward)*Vector3.up,Vector3.back,0,Time.deltaTime,progress:blend);
            yield return null;
        }
    }

    IEnumerator Room502Evidence(Vector3 point)
    {
        story.AddRecord("Room 502 · Access authorized","The apartment is vacant. Management authorized an inspection after the repeated reports.");
        Open502();
        var bag=NightTwoScene.ResidentAsset("Bag");
        GameObject belongings=null;
        if(bag!=null)
        {
            belongings=Instantiate(bag,Ground(new Vector3(3.47f,11.64f,point.z-.65f)),Quaternion.identity,transform);
            belongings.name="Yuri's bag inside Room 502";
            var bounds=belongings.GetComponentsInChildren<Renderer>(true);
            if(bounds.Length>0)
            {
                var body=bounds[0].bounds;
                foreach(var item in bounds)body.Encapsulate(item.bounds);
                belongings.transform.localScale*=.33f/Mathf.Max(.1f,body.size.y);
                belongings.transform.position+=Vector3.up*(belongings.transform.position.y-bounds.Min(item=>item.bounds.min.y));
            }
        }
        var inspection=belongings!=null?belongings.transform.position+Vector3.up*.20f:new Vector3(3.47f,11.90f,point.z-.65f);
        Interaction("Examine the belongings in Room 502",inspection,new Vector3(.42f,.42f,.42f),
            ()=>Ready&&!Done("n5.502.bag.checked"),()=>
            {
                story.AddRecord("Yuri's belongings in 502","Yuri's bag is inside the vacant apartment.");
                Mark("n5.502.bag.checked");
                Mark("n5.502.checked");
            });
        while(!Done("n5.502.bag.checked")&&!story.FatalSequenceActive)yield return null;
        if(story.FatalSequenceActive)yield break;
        Sound("Audio/Faint Breathing",point,.40f,7f);
        while(!Done("n5.502.voice.heard")&&!story.FatalSequenceActive)
        {
            if(!Near(Room502Mark,4.5f)){yield return null;continue;}
            story.PlayOfficeDialogue(LateNpcDialogue.Scene("n5.502.voices",
                ("Behind 502","Yuri? Are you still awake, sweetheart?"),
                ("Behind 502","Aki? It's me. Just open it.")),()=>Mark("n5.502.voice.heard"),Room502Mark);
            while(story.Dialogue.Has("n5.502.voices"))yield return null;
            yield return new WaitForSeconds(.5f);
        }
        while(Feet.x>1.4f&&!story.FatalSequenceActive)yield return null;
        if(story.FatalSequenceActive)yield break;
        Mark("n5.502.payoff");
        story.AddRecord("Voice beside Room 503","I heard Yuri again after checking 502. It sounded like she was just past her own door.");
    }
    void Open502()
    {
        if(vacantOpened||Room502Mark==null)return;
        vacantOpened=true;
        float z=Room502Mark.position.z;
        Open502Wall(z);
        var surface=GameObject.Find("Room 404")?.GetComponentsInChildren<Renderer>()
            .FirstOrDefault(part=>part.name=="Room Floor")?.sharedMaterial;
        var plaster=GameObject.Find("Room 404")?.GetComponentsInChildren<Renderer>()
            .FirstOrDefault(part=>part.name=="Room Wall")?.sharedMaterial;
        Shell("502 floor",new Vector3(3.54f,11.54f,z),new Vector3(3.28f,.12f,2.94f),surface);
        Shell("502 outer wall",new Vector3(5.18f,12.9f,z),new Vector3(.12f,2.62f,2.94f),plaster);
        Shell("502 wall left",new Vector3(3.54f,12.9f,z-1.46f),new Vector3(3.28f,2.62f,.10f),plaster);
        Shell("502 wall right",new Vector3(3.54f,12.9f,z+1.46f),new Vector3(3.28f,2.62f,.10f),plaster);
        Shell("502 ceiling",new Vector3(3.54f,14.22f,z),new Vector3(3.28f,.12f,2.94f),plaster);
        vacantDoor=Room502Mark.parent.GetComponentsInChildren<Transform>(true)
            .Where(item=>item.name=="Door Leaf"&&Mathf.Abs(item.position.y-Room502Mark.position.y)<1.6f&&
                   Mathf.Abs(item.position.x-Room502Mark.position.x)<.38f&&Mathf.Abs(item.position.z-z)<.55f)
            .OrderBy(item=>Mathf.Abs(item.position.z-z)).FirstOrDefault();
        if(vacantDoor!=null)
        {
            vacantParent=vacantDoor.parent;
            vacantRest=vacantDoor.localRotation;
            vacantPosition=vacantDoor.localPosition;
            StartCoroutine(Swing());
        }

        void Shell(string name,Vector3 at,Vector3 scale,Material finish)
        {
            var shell=Solid(name,at,scale,new Color(.44f,.40f,.34f));
            shell.GetComponent<Collider>().enabled=true;
            if(finish!=null)shell.GetComponent<Renderer>().sharedMaterial=finish;
        }

        IEnumerator Swing()
        {
            DoorInteractionAudio.Play(vacantDoor,DoorSound.Open);
            var pivot=new GameObject("Room 502 door hinge").transform;
            pivot.SetParent(Room502Mark,false);
            pivot.position=vacantDoor.position-Room502Mark.right*.47f;
            var oldParent=vacantDoor.parent;
            vacantDoor.SetParent(pivot,true);
            for(float t=0;t<.87f;t+=Time.deltaTime)
            {pivot.localRotation=Quaternion.Euler(0,-94f*Mathf.SmoothStep(0,1,t/.87f),0);yield return null;}
            vacantDoor.SetParent(oldParent,true);
            Destroy(pivot.gameObject);
        }
    }

    void Open502Wall(float centreZ)
    {
        var sections=new HashSet<Collider>();
        foreach(float height in new[]{.20f,.82f,1.46f,2.04f})
        foreach(var hit in Physics.RaycastAll(new Vector3(1.50f,11.60f+height,centreZ),Vector3.right,.82f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
        {
            var item=hit.collider;
            if(item.name.Contains("Wall",StringComparison.OrdinalIgnoreCase)&&item.bounds.size.z>1.1f&&
               item.transform.IsChildOf(Room502Mark.parent))sections.Add(item);
        }
        foreach(var item in sections)
        {
            var renderer=item.GetComponent<Renderer>();
            if(renderer==null)continue;
            var bounds=item.bounds;
            float low=Mathf.Max(bounds.min.y,11.61f),high=Mathf.Min(bounds.max.y,13.73f);
            float left=Mathf.Max(bounds.min.z,centreZ-.47f),right=Mathf.Min(bounds.max.z,centreZ+.47f);
            if(low>=high||left>=right)continue;
            vacantWallSections.Add((item,renderer,renderer.enabled));
            renderer.enabled=false;
            item.enabled=false;
            Piece(bounds.min.y,bounds.max.y,bounds.min.z,left);
            Piece(bounds.min.y,bounds.max.y,right,bounds.max.z);
            Piece(bounds.min.y,low,left,right);
            Piece(high,bounds.max.y,left,right);

            void Piece(float ymin,float ymax,float zmin,float zmax)
            {
                if(ymax-ymin<.008f||zmax-zmin<.008f)return;
                var panel=GameObject.CreatePrimitive(PrimitiveType.Cube);
                panel.name="Room 502 doorway · "+item.name;
                panel.transform.SetParent(transform,false);
                panel.transform.position=new Vector3(bounds.center.x,(ymin+ymax)*.5f,(zmin+zmax)*.5f);
                panel.transform.localScale=new Vector3(bounds.size.x,ymax-ymin,zmax-zmin);
                panel.GetComponent<Renderer>().sharedMaterials=renderer.sharedMaterials;
            }
        }
        Physics.SyncTransforms();
    }

    void OnDestroy()
    {
        if(vacantDoor!=null&&vacantParent!=null)
        {
            vacantDoor.SetParent(vacantParent,false);
            vacantDoor.SetLocalPositionAndRotation(vacantPosition,vacantRest);
        }
        foreach(var (collider,renderer,visible) in vacantWallSections)
        {
            if(collider!=null)collider.enabled=true;
            if(renderer!=null)renderer.enabled=visible;
        }
        if(soot!=null)Destroy(soot);
    }

    void BuildDisconnectedLead()
    {
        Vector3 socket=new(4.28f,6.37f,8.94f),plugAt=new(4.36f,6.20f,8.78f);
        Solid("Unplugged washer cable tip",plugAt,new Vector3(.052f,.032f,.07f),new Color(.055f,.05f,.046f));
        var cord=new GameObject("Disconnected power lead").AddComponent<LineRenderer>();
        cord.transform.SetParent(transform,false);
        cord.sharedMaterial=soot??=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=new Color(.047f,.043f,.040f)};
        cord.widthMultiplier=.011f;
        cord.positionCount=5;
        cord.SetPositions(new[]{washer.position+Vector3.up*.24f,washer.position+Vector3.up*.06f,
            new Vector3(4.31f,5.86f,8.72f),plugAt+Vector3.down*.10f,plugAt});
        Solid("Washer outlet",socket+Vector3.back*.022f,new Vector3(.087f,.065f,.028f),new Color(.51f,.46f,.36f));
    }

    IEnumerator WasherPayoff()
    {
        story.Presentation.Notify("Photograph the washer while it is running.");
        var drum=washer.GetComponentsInChildren<Transform>(true).FirstOrDefault(item=>item.name=="drum");
        var door=washer.GetComponentsInChildren<Transform>(true).FirstOrDefault(item=>item.name=="door");
        var rest=washer.rotation;
        var at=WasherFront(door,drum);
        var evidence=PhotoFocus("Washer photographic anomaly",at);
        var practical=new GameObject("Washer electrical flicker").AddComponent<Light>();
        practical.transform.SetParent(transform,true);
        practical.transform.position=at+washer.forward*.50f+Vector3.up*.38f;
        practical.range=3;
        practical.color=new Color(.54f,.66f,.57f);
        for(float t=0;Player!=null&&InLaundry()&&!Done("photo.evidence.n5.306");t+=Time.deltaTime)
        {
            if(drum!=null)drum.Rotate(Vector3.forward,Time.deltaTime*205,Space.Self);
            washer.rotation=rest*Quaternion.Euler(0,Mathf.Sin(t*42)*.72f,Mathf.Cos(t*47)*.95f);
            practical.intensity=(GameOptions.Current.reducedFlashing?.39f:.16f+.48f*Mathf.Abs(Mathf.Sin(t*8)));
            if(Mathf.FloorToInt(t*1.65f)!=Mathf.FloorToInt((t-Time.deltaTime)*1.65f))
                Sound(Metal,at,.37f,4);
            yield return null;
        }
        washer.rotation=rest;
        Destroy(evidence);
        if(!Done("photo.evidence.n5.306"))
        {
            Destroy(practical.gameObject);
            yield break;
        }
        practical.range=1.7f;
        practical.intensity=.68f;
        Mark("n5.306.evidence");
        story.AddRecord("Room 306 · Washer stopped","The washer ran with its plug disconnected. Aki photographed the drum. The washer stopped immediately afterward.");
        if(door!=null)
        {
            var pivot=MakeWasherDoorHinge(door);
            for(float t=0;t<1.65f;t+=Time.deltaTime)
            {pivot.localRotation=Quaternion.Euler(0,Mathf.SmoothStep(0,-66,t/1.65f),0);yield return null;}
        }
        Sound("Audio/Entity/Window Pressure",at,.50f,7);
        PlayerFearAudio.React(PlayerFearAudio.Reaction.Jumpscare,PlayerFearAudio.Context.Washer);
        story.CloseScare(CloseRangeScares.Shot.Washer,at,impactAlreadyPlaying:true);
        var trace=new GameObject("Movement inside the washer");
        trace.transform.SetParent(transform,true);
        trace.transform.SetPositionAndRotation(at- washer.forward*.15f,washer.rotation);
        for(int i=0;i<10;i++)
        {
            var strand=new GameObject("Wet strand").AddComponent<LineRenderer>();
            strand.transform.SetParent(trace.transform,false);
            strand.useWorldSpace=false;
            strand.sharedMaterial=soot;
            strand.widthMultiplier=.005f;
            strand.positionCount=4;
            float x=(i-4.5f)*.014f;
            strand.SetPositions(new[]{new Vector3(x,.11f,0),new Vector3(x+.008f,.075f,.046f),
                new Vector3(x+.014f,-.025f,.12f),new Vector3(x-.008f,-.081f,.14f)});
        }
        for(float t=0;t<.74f;t+=Time.deltaTime)
        {
            trace.transform.position=at+washer.forward*(.07f*Mathf.Sin(Mathf.PI*t/.74f)-.13f);
            yield return null;
        }
        Destroy(trace);
        StartCoroutine(FadeWasherLight());
        story.PlayLegacyDialogue("Aki","It wasn't the drum.",2.5f);
        BindStoppedWasher(at);

        IEnumerator FadeWasherLight()
        {
            for(float time=0;time<1.1f;time+=Time.deltaTime)
            {
                practical.intensity=Mathf.Lerp(.68f,0,time/1.1f);
                yield return null;
            }
            Destroy(practical.gameObject);
        }
    }

    Vector3 WasherFront(Transform door,Transform drum)
    {
        var renderer=door?.GetComponentInChildren<Renderer>();
        if(renderer==null)return drum!=null?drum.position+washer.forward*.17f:washer.position+Vector3.up*.45f;
        var centre=renderer.bounds.center;
        var housing=washer.GetComponentsInChildren<Renderer>().FirstOrDefault(part=>part.transform.name=="body");
        var face=Vector3.ProjectOnPlane(centre-(housing!=null?housing.bounds.center:washer.position),Vector3.up).normalized;
        return centre+(face.sqrMagnitude>.1f?face:washer.forward)*.085f;
    }

    Transform MakeWasherDoorHinge(Transform door)
    {
        var pivot=new GameObject("306 washer door hinge").transform;
        pivot.SetParent(washer,true);
        pivot.position=door.position-washer.right*.18f;
        pivot.rotation=washer.rotation;
        door.SetParent(pivot,true);
        return pivot;
    }

    void BindStoppedWasher(Vector3 at)
    {
        Interaction("Reach into the stopped washer",at,new Vector3(.28f,.30f,.22f),
            ()=>Available&&Done("n5.306.evidence"),()=>story.LethalViolation("G06",
                story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before reaching into the stopped washer")));
    }

    GameObject PhotoFocus(string name,Vector3 point)
    {
        var focus=new GameObject(name);
        focus.transform.SetParent(transform,false);
        focus.transform.position=point;
        return focus;
    }

    GameObject Solid(string name,Vector3 at,Vector3 scale,Color color)
    {
        var item=GameObject.CreatePrimitive(PrimitiveType.Cube);
        item.name=name;
        item.transform.SetParent(transform,true);
        item.transform.position=at;
        item.transform.localScale=scale;
        item.GetComponent<Collider>().enabled=false;
        var renderer=item.GetComponent<Renderer>();
        renderer.sharedMaterial=soot??=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        var block=new MaterialPropertyBlock();
        block.SetColor("_BaseColor",color);
        renderer.SetPropertyBlock(block);
        return item;
    }

    void ScratchMarks()
    {
        var center=Ceiling404+Vector3.forward*.10f;
        var ceiling=GameObject.Find("Room 404")?.GetComponentsInChildren<Collider>()
            .FirstOrDefault(part=>part.name=="Room Ceiling");
        var ray=new Ray(center+Vector3.down*.4f,Vector3.up);
        if(ceiling!=null&&ceiling.Raycast(ray,out var surface,.7f))
            center=surface.point;

        var decal=GameObject.CreatePrimitive(PrimitiveType.Quad);
        decal.name="Room 404 damage";
        decal.transform.SetParent(transform,false);
        decal.transform.SetPositionAndRotation(center+Vector3.down*.0025f,Quaternion.Euler(-90,19,0));
        decal.transform.localScale=new Vector3(1.06f,1.15f,1f);
        var collider=decal.GetComponent<Collider>();
        collider.enabled=false;
        Destroy(collider);
        var renderer=decal.GetComponent<Renderer>();
        renderer.sharedMaterial=Resources.Load<Material>("Narrative/Room 404 Ceiling Damage");
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.enabled=renderer.sharedMaterial!=null;

        // Give the camera actual points along the gouges even when their ends are out of frame.
        foreach(var point in new[]{new Vector2(.44f,.28f),new Vector2(.40f,.49f),new Vector2(.37f,.68f)})
        {
            var anchor=new GameObject("Scratch evidence point").transform;
            anchor.SetParent(decal.transform,false);
            anchor.localPosition=new Vector3(point.x-.5f,.5f-point.y,0);
        }
    }

    void Interaction(string label,Vector3 at,Vector3 size,Func<bool> available,Action action)
    {
        var root=new GameObject(label,typeof(BoxCollider));
        root.transform.SetParent(transform,true);
        root.transform.position=at;
        root.GetComponent<BoxCollider>().size=size;
        var target=root.AddComponent<NightTwoInteraction>();
        target.Prompt=label;
        target.Available=available;
        target.Action=action;
    }

#if UNITY_EDITOR
    void PreviewRoomPayoff(string id,int stage)
    {
        switch(id)
        {
            case "N4-404":
                NightTwoScene.PreviewAim(new Vector3(.52f,8.74f,5.05f),new Vector3(1.47f,11.12f,5.29f));
                Begin("n4.404.overhead",Room404DuringOutage());break;
            case "N5-404":
                Authorize404Access();
                if(!Done("n5.404.report"))Mark("n5.404.report");
                NightTwoScene.PreviewAim(new Vector3(3.55f,8.74f,4.14f),Ceiling404);
                Begin("n5.404.evidence",Photograph404());break;
            case "N6-404":
                if(!Done("n6.window.seen"))Mark("n6.window.seen");
                NightTwoScene.PreviewAim(new Vector3(2.70f,8.74f,4.40f),Ceiling404);
                Begin("n6.404.reveal",Ceiling404Encounter());break;
            case "N5-502" when Room502Mark!=null:
                var mark=Room502Mark.position;
                mark.y=12.74f;
                NightTwoScene.PreviewAim(new Vector3(0,11.64f,mark.z),mark);
                Begin("n5.502.payoff",Room502Evidence(mark));break;
            case "N5-306" when washer!=null:
                NightTwoScene.PreviewAim(new Vector3(3.84f,5.84f,8.27f),washer.position+Vector3.up*.42f);
                Begin("n5.306.evidence",WasherPayoff());break;
        }
    }
#endif
}
