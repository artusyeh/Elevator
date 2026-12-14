using System.Linq;
using UnityEngine;

internal sealed partial class LateNightScene
{
    GameObject overrideKey;
    Light releaseIndicator;
    TextMesh releaseLabel;
    Material releaseInk,releaseHousing,releasePlate;
    bool descentAnnounced;
    FinalPursuitTransfer departure;
    NarrativeSignalZone outdoorExit;
    readonly System.Collections.Generic.HashSet<Light> failedStreetLights=new();
    float nextOutdoorImpact;

    internal void PrepareDeparture(Vector3 offset)
    {
        if(alley||figure==null||patrol==null)return;
        FinalPursuitTransfer.Prepare(figure,patrol,offset,gameObject.scene);
        figure=null;patrol=null;
        PlayerFearAudio.EndPursuit(this);
    }

    void AdoptDeparture()
    {
        if(night!=7)return;
        outdoorExit=FindObjectsByType<NarrativeSignalZone>(FindObjectsSortMode.None)
            .FirstOrDefault(zone=>zone.gameObject.scene==gameObject.scene&&zone.signal=="alley.exit");
        departure=FinalPursuitTransfer.Adopt(transform);
        if(departure!=null)
        {
            FindObjectsByType<SceneEntrance>(FindObjectsSortMode.None)
                .FirstOrDefault(entrance=>entrance.gameObject.scene==gameObject.scene&&entrance.destination=="Apartment")
                ?.OpenPursuitPassage();
            figure=departure.Figure;patrol=departure.Patrol;
            patrolUntil=float.PositiveInfinity;
            previousMode=patrol.State;
            score.Begin(Presence(patrol.State==EntityPatrol.Mode.Chasing));
            Stage="Escape through the alley";
        }
#if UNITY_EDITOR
        // The ending-only browser entry intentionally begins after gameplay escape.
        if(story.IsDevelopmentPreview&&story.DevelopmentEvent=="N7-END")Mark("outdoor.escaped");
#endif
    }

    void UpdateOutdoorEscape()
    {
        if(Has("outdoor.escaped"))
        {
            if(sequence==null)BeginEncounter("ending",FinalEnding());
            return;
        }
        // This is the existing walk-home exit at the south end of the Alley.
        if(outdoorExit!=null&&outdoorExit.Contains(scan.transform)&&Feet.z<1.5f&&Mathf.Abs(Feet.x)<3.5f)
        {
            ClearPatrol();
            if(departure!=null)Destroy(departure.gameObject);
            departure=null;
            Mark("outdoor.escaped");
            BeginEncounter("ending",FinalEnding());
            return;
        }
        TickPatrol();
        if(story.FatalSequenceActive)return;
        if(Time.time<nextOutdoorImpact)return;
        var lamp=FindFirstObjectByType<AlleyAtmosphere>()?.streetLights?
            .Select(item=>item.light).Where(item=>item!=null&&!failedStreetLights.Contains(item)&&
                Vector3.Distance(item.transform.position,Feet)<8)
            .OrderBy(item=>(item.transform.position-Feet).sqrMagnitude).FirstOrDefault();
        if(lamp==null)return;
        failedStreetLights.Add(lamp);
        Sound("Audio/Alley/Ballast",lamp.transform.position,.74f,14);
        // A single localized failure, with navigable ambient/flashlight illumination.
        lamp.intensity*=GameOptions.Current.reducedFlashing?.4f:.06f;
        if(Feet.z<40)Sound("Audio/Alley/Passage Metal 1",Feet+Vector3.right*2.7f,.65f,12);
        nextOutdoorImpact=Time.time+4.5f;
    }

    void BindFinalEscape()
    {
        storageDoor=FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None).FirstOrDefault(room=>room.roomNumber=="602");
        var carton=BindStoredBox(story.FormerGuardBelongingsStored);
        var source=FindObjectsByType<KeyPickup>(FindObjectsSortMode.None).FirstOrDefault(item=>item.visualRoot!=null);
        if(carton!=null&&source!=null)
        {
            var at=carton.position+Vector3.up*.32f;
            overrideKey=Instantiate(source.visualRoot,transform);
            overrideKey.name="Entrance mechanical override key · Room 602";
            overrideKey.transform.SetPositionAndRotation(at,Quaternion.Euler(90,0,22));
            foreach(var collider in overrideKey.GetComponentsInChildren<Collider>(true))collider.enabled=false;
            overrideKey.SetActive(!Has("escape.key"));
            AddTarget("Take the entrance override key",at+Vector3.up*.08f,
                ()=>Has("protection.failed")&&!Has("escape.key")&&!story.FatalSequenceActive,()=>
                {
                    // The measured clear floor beside the 602 carton also
                    // keeps the pickup inside interaction range after retry.
                    story.RememberFinalDescentStart(new Vector3(3.18f,14.58f,1.90f),at);
                    overrideKey.SetActive(false);
                    OfficeInteractionAudio.Play(this,"Key Jingle",.6f,at);
                    Mark("escape.key");
                    story.AddRecord("Entrance override key","Collected from the former guard's box in Room 602.");
                    story.Presentation.Objective("Release the main entrance","Return to 1F and use the mechanical release beside the front gate.");
                    story.MarkEscapeRetry("Entrance override key collected · Room 602");
                });
        }
        var entrance=FindObjectsByType<SceneEntrance>(FindObjectsSortMode.None).FirstOrDefault(item=>item.destination=="Alley");
        if(entrance!=null)
        {
            var at=entrance.GetComponent<Collider>()?.bounds.center??entrance.transform.position;
            at.x+=.78f;at.y=1.15f;at.z+=.12f;
            var panel=GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name="Entrance mechanical release";
            panel.transform.SetParent(transform,false);
            panel.transform.position=at;
            panel.transform.localScale=new Vector3(.24f,.24f,.055f);
            var lit=Shader.Find("Universal Render Pipeline/Lit");
            releaseHousing=new Material(lit){color=new Color(.35f,.12f,.08f)};
            panel.GetComponent<Renderer>().sharedMaterial=releaseHousing;
            releaseIndicator=new GameObject("Entrance release status").AddComponent<Light>();
            releaseIndicator.transform.SetParent(transform,false);
            releaseIndicator.transform.position=at+Vector3.forward*.10f;
            releaseIndicator.range=.45f;releaseIndicator.intensity=.24f;
            var plate=GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name="Entrance release instruction plate";
            plate.transform.SetParent(transform,false);
            plate.transform.position=at+Vector3.up*.043f+Vector3.forward*.031f;
            plate.transform.localScale=new Vector3(.205f,.100f,.006f);
            plate.GetComponent<Collider>().enabled=false;
            releasePlate=new Material(lit){color=new Color(.09f,.082f,.072f)};
            plate.GetComponent<Renderer>().sharedMaterial=releasePlate;
            var inkShader=Shader.Find("Apartment/World Text");
            if(inkShader!=null)
            {
                releaseLabel=new GameObject("Entrance release plate lettering",typeof(TextMesh)).GetComponent<TextMesh>();
                releaseLabel.transform.SetParent(transform,false);
                releaseLabel.transform.SetPositionAndRotation(plate.transform.position+Vector3.forward*.0038f,
                    Quaternion.Euler(0,180,0));
                releaseLabel.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                releaseLabel.text="RELEASE\nKEY · 602";
                releaseLabel.fontSize=48;
                releaseLabel.characterSize=.0046f;
                releaseLabel.anchor=TextAnchor.MiddleCenter;
                releaseLabel.alignment=TextAlignment.Center;
                releaseLabel.color=new Color(.76f,.72f,.61f);
                releaseLabel.font.RequestCharactersInTexture(releaseLabel.text,releaseLabel.fontSize);
                releaseInk=new Material(inkShader){mainTexture=releaseLabel.font.material.mainTexture};
                releaseLabel.GetComponent<Renderer>().sharedMaterial=releaseInk;
                Font.textureRebuilt+=RefreshReleaseInk;
            }
            AddTarget("Use the entrance override key",at,
                ()=>Has("protection.failed")&&!Has("escape.ready")&&!story.FatalSequenceActive,()=>
                {
                    if(!Has("escape.key"))
                    {
                        story.Presentation.Notify("No power. The mechanical override key is in Room 602, in the former guard's box.");
                        return;
                    }
                    OfficeInteractionAudio.Play(this,"Key Jingle",.65f,at);
                    Mark("escape.released");
                    Mark("escape.ready");
                    story.Presentation.Objective("Get out","Open the front gate. Follow the alley to the street.");
                    story.MarkEscapeRetry("Entrance released · final sprint");
                    patrol?.ChangeRoute(new[]{new Vector3(0,.04f,2f)});
                });
        }
        if(lift!=null)lift.CabinFloorRequested=FinalFloorRequested;
        if(Has("protection.failed"))CutEntranceReleasePower();
    }

    void RefreshReleaseInk(Font font)
    {
        if(releaseInk!=null&&releaseLabel!=null&&releaseLabel.font==font)
            releaseInk.mainTexture=font.material.mainTexture;
    }

    void OnDestroy()
    {
        Font.textureRebuilt-=RefreshReleaseInk;
        if(releaseInk!=null)Destroy(releaseInk);
        if(releasePlate!=null)Destroy(releasePlate);
        if(releaseHousing!=null)Destroy(releaseHousing);
    }

    static void CutEntranceReleasePower()
    {
        var breaker=FindObjectsByType<PowerSwitch>(FindObjectsSortMode.None)
            .FirstOrDefault(item=>item.circuit!=null&&item.circuit.id=="Entrance");
        if(breaker!=null)BuildingPower.SetCircuit(breaker.circuit,false);
    }

    bool FinalFloorRequested(int floor)
    {
        if(!Has("protection.failed")||lift==null||scan==null||!lift.IsInside(scan.transform))return false;
        if(Has("escape.interrupted")&&!Has("escape.ready"))
        {
            story.Presentation.Notify("Emergency stop. The lift doors are open on 3F; use the stairs.");
            return true;
        }
        if(Has("escape.key")&&!Has("escape.descent")&&lift.currentFloor>3&&floor<lift.currentFloor)
        {
            Mark("escape.interrupted");
            lift.RequestStoryFloor(3);
            return true;
        }
        return false;
    }

    void UpdateFinalEscape()
    {
        if(releaseIndicator!=null)releaseIndicator.color=Has("escape.ready")?Color.green:Has("protection.failed")?Color.red:new Color(.7f,.5f,.15f);
        if(!Has("protection.failed"))return;
        if(patrol!=null)patrol.FinalHunt=true;
        // The existing 602 entrance remains a real door and can be closed for cover.
        if(storageDoor!=null)
        {
            storageDoor.locked=false;
            storageDoor.entrance?.SetLocked(false);
            if(storageDoor.gate!=null)storageDoor.gate.locked=false;
        }
        if(Has("escape.interrupted")&&!descentAnnounced&&lift!=null&&lift.DoorsReady(3))
        {
            descentAnnounced=true;
            Sound("Audio/Alley/Passage Metal 1",lift.cabin.position+Vector3.up*2.1f,.85f,12);
            story.Presentation.Objective("Continue down the stairs","The lift has stopped on 3F. Take the stairwell to the entrance release on 1F.");
            story.PlayLegacyDialogue("From upstairs","Aki, wait. Come back for me.",2.8f);
        }
        if(Has("escape.key")&&!Has("escape.descent")&&Feet.y<6.15f&&
            (lift==null||!lift.IsInside(scan.transform)))
        {
            Mark("escape.descent");
            story.MarkEscapeRetry("Final descent · 3F stairs");
        }
    }
}
