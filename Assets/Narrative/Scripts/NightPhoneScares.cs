using System.Linq;
using UnityEngine;

internal sealed partial class NightTwoScene
{
    CapturedAlleyShadow photoShadow;
    float photoUntil;

    void BeginCatPhotograph(Vector3 checkedSpace)
    {
        if(Has("n2.photo.armed"))return;
        Vector3 onStreet=new Vector3(Mathf.Clamp(checkedSpace.x,-1.93f,1.93f),.028f,Mathf.Clamp(checkedSpace.z,21.30f,25.40f));
        if(Physics.Raycast(onStreet+Vector3.up*.70f,Vector3.down,out RaycastHit ground,1.15f,~PhoneCameraSubject.Mask,QueryTriggerInteraction.Ignore)&&
            ground.point.y<.19f&&ground.point.y>-.30f)
            onStreet.y=ground.point.y+.024f;
        Vector3 along=Vector3.ProjectOnPlane(onStreet-WorkPosition,Vector3.up);
        if(along.sqrMagnitude<.35f)along=Vector3.back;
        photoShadow=CapturedAlleyShadow.Place(transform,onStreet,along.normalized);
        if(photoShadow==null)return;
        photoUntil=Time.time+49;
        photoShadow.GetComponent<PhoneCameraSubject>().Photographed+=()=>Mark("n2.photo.captured");
        Mark("n2.photo.armed");
#if UNITY_EDITOR
        if(developmentEvent=="N2-13")
        {
            // Make the actual area the cat watched straightforward to frame when previewing.
            if(Vector3.Distance(WorkPosition,onStreet)<2.1f)
            {
                var viewingPoint=onStreet-along.normalized*2.8f;
                viewingPoint.x=Mathf.Clamp(viewingPoint.x,-1.45f,1.45f);
                viewingPoint.y=.045f;
                PreviewAim(viewingPoint,onStreet+Vector3.up*.22f);
            }
            else PreviewAim(WorkPosition,onStreet+Vector3.up*.27f);
            var phone=scan.GetComponentInChildren<PhoneControls>(true);
            if(phone!=null){phone.applications.Open(PhoneApplications.Page.Camera);phone.SetOpen(true);}
        }
#endif
    }

    void UpdateCatPhotograph()
    {
        if(photoShadow==null)return;
        if(Time.time<photoUntil&&Near(photoShadow.transform.position,13)&&story.CurrentId=="arrival")return;
        Destroy(photoShadow.gameObject);
        photoShadow=null;
        Mark("n2.photo.expired");
    }

    void UpdateDisappearingMessage(Vector3 p)
    {
        bool patrol=feetMoving&&Mathf.Abs(p.y-8.70f)<.42f&&Mathf.Abs(p.x)<1.6f&&p.z>5.9f&&p.z<8.9f;
        if(!patrol||!CanScare||Has("n2.phone.unknown")||
            scan.GetComponentInChildren<PhoneBattery>(true)?.CanUse!=true)return;
        if(story.FinishedWorkCount<1
#if UNITY_EDITOR
            &&developmentEvent!="N2-14"
#endif
            )return;
        Mark("n2.phone.unknown");
        story.Presentation.NotifyTransientPhone("Unknown sender","Are you alone?",PhoneIcon.Symbol.Chat,true);
        quietUntil=Time.time+4.7f;
    }
}

internal sealed partial class NightThreeScene
{
    static readonly Vector3 CameraApproach=new Vector3(.08f,5.84f,7.90f);
    static readonly Vector3 CameraWomanStart=new Vector3(-.58f,5.84f,2.88f);
    static readonly Vector3 CameraWomanReappears=new Vector3(.60f,5.84f,2.15f);
    GameObject phoneFigure;
    float cameraUntil;
    bool lookedThroughPhone,loweredCamera,shiftedCamera;

    void UpdatePhoneScares()
    {
        if(phoneFigure!=null)
        {
            UpdatePhoneFigure();
            return;
        }
        if(!story.Working||!walking||!Ready)return;
        if(Floor==3&&Near(CameraApproach,1.45f)&&Has("n3.alley.crossed")&&!Has("n3.phone.figure.armed"))
        {
            ArmPhoneFigure();
            return;
        }
        if(Floor==5&&Mathf.Abs(Position.x)<1.6f&&Position.z is >4.75f and <7.05f&&
            !Has("n3.phone.502.sent")&&scan.GetComponentInChildren<PhoneBattery>(true)?.CanUse==true&&
            scan.GetComponentInChildren<PhoneNarrativeBridge>(true) is PhoneNarrativeBridge phone)
        {
            Mark("n3.phone.502.sent");
            EventId="N3-19";Stage="Temporary request · Room 502";
            phone.ShowTransientMaintenance(new PhoneManagementData.Request{
                reference="502-117",time=story.ClockText,title="Noise inside the apartment",
                location="5F · Room 502",status="New",description="Resident report · There is a noise coming from the bedroom. Could someone check?"
            });
            story.Presentation.NotifyTransientPhone("Building Services","New maintenance request · Room 502",PhoneIcon.Symbol.ServiceTool);
            quietUntil=Time.time+5.3f;
        }
    }

    void ArmPhoneFigure()
    {
        if(media?.figure==null||Has("n3.phone.figure.armed"))return;
        var root=new GameObject("Hasshaku-sama · Phone Camera");
        root.SetActive(false);
        root.transform.SetParent(transform,false);
        root.transform.SetPositionAndRotation(CameraWomanStart,Quaternion.LookRotation(Vector3.back));
        var art=Instantiate(media.figure,root.transform,false);
        var subject=root.AddComponent<PhoneCameraSubject>();
        subject.appearance=PhoneCameraSubject.Appearance.LiveAndPhoto;
        root.SetActive(true);
        var animator=art.GetComponentInChildren<Animator>();
        if(animator!=null){animator.applyRootMotion=false;animator.Play("Idle",0,.27f);animator.Update(0);animator.speed=0;}
        var presence=HasshakuPlacement.Fit(art,2.76f);
        presence.reactionEnabled=false; // Do not reveal a camera-only figure before opening the viewfinder.
        presence.Place(CameraWomanStart);
        phoneFigure=root;
        lookedThroughPhone=false;loweredCamera=false;shiftedCamera=false;
        cameraUntil=Time.time+36;
        quietUntil=Mathf.Max(quietUntil,Time.time+4.25f);
        Mark("n3.phone.figure.armed");
        EventId="N3-18";Stage="Normal corridor view";
#if UNITY_EDITOR
        if(phoneCameraPreview)
        {
            NightTwoScene.PreviewAim(Position,CameraWomanStart+Vector3.up*1.31f);
            var phone=scan.GetComponentInChildren<PhoneControls>(true);
            if(phone!=null){phone.applications.Open(PhoneApplications.Page.Camera);phone.SetOpen(true);}
        }
#endif
    }

    void UpdatePhoneFigure()
    {
        if(!story.Working||Floor!=3||Time.time>=cameraUntil||!Near(CameraApproach,4.25f)||
            Vector3.Distance(Position,phoneFigure.transform.position)<2.85f)
        {
            Destroy(phoneFigure);
            phoneFigure=null;
            Stage="Camera encounter ended";
            Mark("n3.phone.figure.ended");
            return;
        }
        var camera=scan.GetComponentInChildren<PhoneCameraApp>(true);
        if(camera!=null&&camera.IsLive)
        {
            if(!lookedThroughPhone)
            {
                lookedThroughPhone=true;
                var presence=phoneFigure.GetComponentInChildren<HasshakuPlacement>();
                if(presence!=null)presence.reactionEnabled=true;
                cameraUntil=Mathf.Min(cameraUntil,Time.time+23);
                Stage="Camera-only figure";
                Mark("n3.phone.figure.viewfinder");
            }
            else if(loweredCamera&&!shiftedCamera)
            {
                shiftedCamera=true;
                PlayerFearAudio.Scare();
                phoneFigure.transform.position=CameraWomanReappears;
                Stage="Figure changed position";
                Mark("n3.phone.figure.shifted");
            }
        }
        else if(lookedThroughPhone&&!scan.phoneOpen)
        {
            loweredCamera=true;
            Stage="Normal corridor view";
        }
    }
}
