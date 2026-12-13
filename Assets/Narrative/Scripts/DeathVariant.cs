using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

[Flags]
public enum DeathLocation { Alley=1, Lift=2, Stairs=4, Corridor=8, Office=16, Room=32 }
public enum DeathCamera { FirstPerson, ThirdPerson, Fixed, Surveillance, Distant }

[Serializable]
public struct DeathKey
{
    [Range(0,1)] public float time;
    public Vector3 offset, rotation;
    public float arch, reach, knees, twist, asymmetry, brace;

    public DeathKey(float time,float side,float height,float depth,float pitch,float roll,
        float arch=0,float reach=0,float knees=0,float twist=0,float asymmetry=0,float brace=0)
    {
        this.time=time;
        offset=new Vector3(side,height,depth);
        rotation=new Vector3(pitch,0,roll);
        this.arch=arch;
        this.reach=reach;
        this.knees=knees;
        this.twist=twist;
        this.asymmetry=asymmetry;
        this.brace=brace;
    }

    internal static DeathKey Blend(DeathKey before,DeathKey a,DeathKey b,DeathKey after,float t)
    {
        float duration=b.time-a.time;
        float Channel(float p,float x,float y,float n)
        {
            float delta=(y-x)/duration;
            float previous=before.time<a.time?(x-p)/(a.time-before.time):0;
            float next=after.time>b.time?(n-y)/(after.time-b.time):0;
            float m0=Slope(previous,delta)*duration;
            float m1=Slope(delta,next)*duration;
            float t2=t*t,t3=t2*t;
            return (2*t3-3*t2+1)*x+(t3-2*t2+t)*m0+(-2*t3+3*t2)*y+(t3-t2)*m1;
        }
        Vector3 Vector(Vector3 p,Vector3 x,Vector3 y,Vector3 n)=>new(
            Channel(p.x,x.x,y.x,n.x),Channel(p.y,x.y,y.y,n.y),Channel(p.z,x.z,y.z,n.z));
        return new DeathKey {
            time=Mathf.Lerp(a.time,b.time,t),offset=Vector(before.offset,a.offset,b.offset,after.offset),
            rotation=Vector(before.rotation,a.rotation,b.rotation,after.rotation),
            arch=Channel(before.arch,a.arch,b.arch,after.arch),reach=Channel(before.reach,a.reach,b.reach,after.reach),
            knees=Channel(before.knees,a.knees,b.knees,after.knees),twist=Channel(before.twist,a.twist,b.twist,after.twist),
            asymmetry=Channel(before.asymmetry,a.asymmetry,b.asymmetry,after.asymmetry),brace=Channel(before.brace,a.brace,b.brace,after.brace)
        };
    }

    static float Slope(float a,float b)=>a*b>0?2*a*b/(a+b):0;
}

[Serializable]
public sealed class DeathVariant
{
    public string id, title, encounter, eventPreview;
    public int night;
    public DeathLocation locations;
    public DeathCamera camera;
    [Range(1,10)] public float seconds=4;
    [Range(0,1)] public float impactAt=.76f, blackoutAt=.84f;
    public Vector3 cameraOffset=new Vector3(1.35f,1.35f,-2.35f);
    public AudioClip impact, texture;
    public string skeletalClip;
    public string impactResource, textureResource;
    public bool pool, blood, tendrils, elevatorDoors, cutLights, mirror, entityScore, shadow, reserved, needsReview;
    public bool InProductionPool=>pool&&!reserved&&!needsReview;
    public DeathKey[] keys=Array.Empty<DeathKey>();

    internal DeathKey Sample(float time)
    {
        if(keys==null||keys.Length==0)return default;
        for(int i=1;i<keys.Length;i++)
            if(time<=keys[i].time)
            {
                float t=Mathf.InverseLerp(keys[i-1].time,keys[i].time,time);
                if(keys[i].time<=keys[i-1].time)return keys[i];
                return DeathKey.Blend(keys[Mathf.Max(0,i-2)],keys[i-1],keys[i],keys[Mathf.Min(keys.Length-1,i+1)],t);
            }
        return keys[keys.Length-1];
    }
}

public static class DeathVariants
{
    const DeathLocation Open=DeathLocation.Alley|DeathLocation.Corridor|DeathLocation.Office|DeathLocation.Room;
    const DeathLocation Inside=DeathLocation.Corridor|DeathLocation.Office|DeathLocation.Room;
    const string Slam="Audio/Heavy Door Slam", Metal="Audio/Metal Stinger", Bang="Audio/Elevator Banging";
    const string Thud="Audio/Extinguisher Floor Impact", Pressure="Audio/Entity/Window Pressure";
    static DeathKey K(float t,float x=0,float y=0,float z=0,float pitch=0,float roll=0,float arch=0,float reach=0,float knees=0,
        float twist=0,float asymmetry=0,float brace=0)=>new(t,x,y,z,pitch,roll,arch,reach,knees,twist,asymmetry,brace);

    public static readonly DeathVariant[] All={
        new(){id="G01",title="Sudden Collapse",locations=Inside|DeathLocation.Alley|DeathLocation.Stairs,camera=DeathCamera.FirstPerson,seconds=2.4f,pool=true,
            impactAt=.58f,impactResource=Thud,keys=new[]{K(0),K(.32f,y:-.15f,pitch:18,knees:24),K(.70f,x:.12f,y:-.63f,pitch:43,roll:60,reach:52,knees:72),K(1,x:.19f,y:-.67f,pitch:53,roll:79,knees:55)}},
        new(){id="G02",title="Dragged Into Darkness",locations=Open,camera=DeathCamera.FirstPerson,seconds=5.1f,pool=true,
            impactAt=.35f,impactResource=Thud,textureResource=Pressure,shadow=true,
            keys=new[]{K(0),K(.22f,y:-.15f,z:-.09f,pitch:-15,reach:42),K(.43f,y:-.57f,z:-.34f,pitch:-73,reach:82,knees:32),K(.64f,x:.13f,y:-.67f,z:-.76f,pitch:-82,roll:14,reach:51,knees:48),K(1,y:-.67f,z:-2.25f,pitch:-85,reach:18,knees:12)}},
        new(){id="G03",title="Supernatural Suspension",locations=Open,camera=DeathCamera.ThirdPerson,seconds=6.1f,pool=true,skeletalClip="Narrative/Deaths/Aki Suspension",
            impactAt=.78f,blackoutAt=.90f,impactResource=Metal,textureResource=Pressure,blood=true,shadow=true,
            cameraOffset=new Vector3(1.15f,.68f,-2.16f),keys=new[]{K(0),K(.17f,y:.02f,pitch:-4,reach:12,knees:6,asymmetry:9),
                K(.36f,x:-.10f,y:.50f,pitch:-9,roll:9,arch:14,reach:54,knees:39,twist:12,asymmetry:-24),
                K(.51f,x:.08f,y:.69f,pitch:-13,roll:-8,arch:6,reach:38,knees:27,twist:-14,asymmetry:22),
                K(.65f,x:.14f,y:.74f,pitch:2,arch:-11,reach:50,knees:38,twist:17,asymmetry:-17),
                K(.78f,x:.09f,y:.77f,pitch:-21,arch:37,reach:75,knees:46,asymmetry:13),
                K(.96f,y:.14f,pitch:23,roll:-22,reach:19,knees:61,asymmetry:-8)}},
        new(){id="G04",title="Body Distortion",locations=Inside,camera=DeathCamera.Fixed,seconds=4.2f,pool=true,skeletalClip="Narrative/Deaths/Aki Distortion",
            impactAt=.82f,blackoutAt=.91f,impactResource=Metal,textureResource=Pressure,shadow=true,
            keys=new[]{K(0),K(.23f,y:-.05f,roll:-6,arch:12,reach:16,knees:16,twist:-20,asymmetry:12),
                K(.41f,x:.08f,y:-.13f,pitch:-8,roll:-15,arch:25,reach:34,knees:40,twist:35,asymmetry:-21),
                K(.61f,x:.16f,y:-.26f,pitch:-17,roll:16,arch:-30,reach:52,knees:55,twist:-37,asymmetry:18),
                K(.79f,x:.14f,y:-.13f,pitch:-12,roll:-13,arch:42,reach:58,knees:32,twist:32,asymmetry:-22),
                K(.96f,x:.21f,y:-.54f,pitch:29,roll:-37,arch:4,reach:21,knees:63,brace:.72f)}},
        new(){id="G05",title="The Shadow Takes Her",locations=Inside,camera=DeathCamera.FirstPerson,seconds=5.5f,pool=true,shadow=true,cutLights=true,
            impactAt=.72f,impactResource=Pressure,keys=new[]{K(0),K(.34f,x:-.13f,z:-.19f,pitch:8,reach:28,knees:22),K(.62f,x:.13f,y:-.26f,z:-.47f,roll:-19,reach:53,knees:54),K(.93f,y:-.64f,z:-.72f,pitch:69,reach:63,knees:68)}},
        new(){id="G06",title="Environmental Consumption",locations=Inside,camera=DeathCamera.FirstPerson,seconds=9,pool=true,tendrils=true},
        new(){id="G07",title="Supernatural Impact",locations=Open,camera=DeathCamera.ThirdPerson,seconds=3.1f,pool=true,blood=true,needsReview=true,
            impactAt=.52f,impactResource=Thud,textureResource=Metal,keys=new[]{K(0),K(.20f,y:.05f,pitch:-9,reach:40),K(.54f,y:.34f,z:-1.18f,pitch:-45,roll:-24,reach:58,knees:44),K(.93f,y:-.63f,z:-1.22f,pitch:-76,roll:37,knees:22)}},
        new(){id="A01",title="Hasshaku-sama’s First Attack",encounter="n3.alley",eventPreview="N3-02",night=3,locations=DeathLocation.Alley,
            camera=DeathCamera.FirstPerson,seconds=7.3f,impactAt=.77f,blackoutAt=.91f,impactResource=Metal,entityScore=true,blood=true,shadow=true,
            keys=new[]{K(0),K(.19f,z:-.18f,pitch:10,reach:28,knees:28,twist:-11,asymmetry:17),
                K(.39f,y:.39f,pitch:-12,roll:-12,reach:56,knees:63,twist:15,asymmetry:-26),
                K(.58f,y:.95f,z:.19f,pitch:-24,roll:11,arch:20,reach:46,knees:39,asymmetry:19),
                K(.77f,y:1.05f,z:.31f,pitch:-25,roll:-10,arch:29,reach:73,knees:52,twist:-9,asymmetry:-10),
                K(.94f,y:.26f,z:.49f,pitch:36,roll:-30,knees:60,reach:21,asymmetry:14)}},
        new(){id="A02",title="Disappearance Into the Passage",locations=DeathLocation.Alley,camera=DeathCamera.Distant,seconds=4.6f,
            impactAt=.64f,impactResource=Slam,textureResource=Pressure,shadow=true,reserved=true,
            keys=new[]{K(0),K(.30f,x:.15f,pitch:10,reach:41),K(.60f,x:.97f,y:-.44f,roll:-62,reach:72,knees:44),K(.86f,x:2.1f,y:-.68f,roll:-88,reach:39,knees:34)}},
        new(){id="E01",title="Elevator Door Attack",encounter="n3.banging",eventPreview="N3-09",night=3,locations=DeathLocation.Lift,
            camera=DeathCamera.FirstPerson,seconds=5.1f,impactAt=.27f,blackoutAt=.92f,impactResource=Bang,elevatorDoors=true,cutLights=true,blood=true,
            cameraOffset=new Vector3(.54f,1.43f,1.05f),keys=new[]{K(0),K(.20f,y:-.05f,z:.10f,pitch:7,reach:29,knees:14,twist:-13),
                K(.42f,x:.08f,y:-.18f,z:-.12f,pitch:13,roll:-9,reach:62,knees:36,twist:-32,asymmetry:18,brace:.95f),
                K(.57f,x:.11f,y:-.34f,z:-.20f,pitch:25,roll:-19,reach:54,knees:62,twist:-35,brace:.74f),
                K(.68f,x:-.04f,y:-.48f,z:.12f,pitch:37,roll:29,reach:32,knees:64,twist:19,asymmetry:-17),
                K(.93f,x:-.15f,y:-.58f,z:.29f,pitch:63,roll:46,reach:16,knees:49,brace:.28f)}},
        new(){id="E02",title="Something Above the Cabin",locations=DeathLocation.Lift,camera=DeathCamera.FirstPerson,seconds=4.2f,pool=true,needsReview=true,
            impactAt=.70f,impactResource=Bang,textureResource=Pressure,cutLights=true,shadow=true,
            keys=new[]{K(0),K(.28f,pitch:-19,reach:23,knees:15),K(.54f,y:.13f,arch:27,reach:63,knees:49),K(.77f,y:.72f,pitch:-38,roll:21,reach:66,knees:39)}},
        new(){id="E03",title="Mirror Replacement",encounter="n4.mirror",eventPreview="N4-07",night=4,locations=DeathLocation.Lift,
            camera=DeathCamera.FirstPerson,seconds=6.5f,impactAt=.68f,blackoutAt=.93f,impactResource=Metal,textureResource=Pressure,mirror=true,
            cameraOffset=new Vector3(.56f,.91f,-1.19f),keys=new[]{K(0),K(.25f,z:.04f,reach:27,twist:6,asymmetry:-10),
                K(.49f,z:.17f,pitch:13,reach:72,knees:20,twist:-13,asymmetry:16),
                K(.69f,z:.52f,y:-.19f,pitch:37,roll:-22,reach:52,knees:53,twist:19),
                K(.90f,z:.70f,y:-.57f,pitch:58,roll:-44,reach:22,knees:57)}},
        new(){id="E04",title="Elevator Descent",locations=DeathLocation.Lift,camera=DeathCamera.FirstPerson,seconds=3.4f,pool=true,
            impactAt=.76f,impactResource=Bang,elevatorDoors=true,cutLights=true,keys=new[]{K(0),K(.31f,y:.10f,reach:36,knees:19),K(.64f,x:.11f,y:-.28f,roll:16,reach:77,knees:62),K(.84f,y:-.65f,pitch:54,roll:50,knees:74)}},
        new(){id="S01",title="The Endless Fall",encounter="n4.prints",eventPreview="N4-09",night=4,locations=DeathLocation.Stairs,
            camera=DeathCamera.FirstPerson,seconds=5.1f,impactAt=.80f,blackoutAt=.92f,impactResource=Thud,textureResource=Bang,
            keys=new[]{K(0),K(.18f,z:.14f,pitch:12,reach:41,knees:29,asymmetry:12,brace:.42f),
                K(.38f,z:.47f,y:-.21f,pitch:42,roll:19,reach:75,knees:50,twist:11,asymmetry:20,brace:.69f),
                K(.59f,z:1.03f,y:-.24f,pitch:82,roll:30,reach:50,knees:73,twist:-17),
                K(.77f,z:1.73f,y:-.33f,pitch:111,roll:32,reach:28,knees:57,asymmetry:-14),
                K(.96f,z:2.14f,y:-.53f,pitch:103,roll:48,reach:12,knees:54)}},
        new(){id="S02",title="Something on the Landing",locations=DeathLocation.Stairs,camera=DeathCamera.FirstPerson,seconds=3.3f,pool=true,
            impactAt=.70f,impactResource=Thud,shadow=true,keys=new[]{K(0),K(.25f,pitch:9,reach:21),K(.48f,z:-.52f,y:.19f,pitch:-44,roll:17,reach:72,knees:38),K(.86f,z:-1.14f,y:-.62f,pitch:-91,roll:33,knees:42)}},
        new(){id="S03",title="The Empty Step",locations=DeathLocation.Stairs,camera=DeathCamera.FirstPerson,seconds=4.2f,reserved=true,
            impactResource=Metal,keys=new[]{K(0),K(.34f,z:.31f,pitch:19,reach:29),K(.64f,z:.57f,y:-.49f,pitch:63,reach:77,knees:61),K(.88f,z:.89f,y:-.72f,pitch:104,reach:29,knees:43)}},
        new(){id="C01",title="Do Not Turn Around",encounter="n2.steps",eventPreview="N2-09",night=2,locations=DeathLocation.Corridor,
            camera=DeathCamera.FirstPerson,seconds=2.15f,impactAt=.39f,blackoutAt=.81f,impactResource=Metal,shadow=true,
            keys=new[]{K(0),K(.18f,z:.07f,roll:-9,arch:9,reach:34,asymmetry:-20),K(.36f,z:-.17f,pitch:-8,roll:-13,reach:62,asymmetry:22),
                K(.56f,x:.13f,y:-.39f,pitch:24,roll:39,reach:48,knees:64,brace:.47f),K(.87f,y:-.61f,pitch:52,roll:72,knees:59)}},
        new(){id="C02",title="Do Not Look Up",encounter="n4.po",eventPreview="N4-11",night=4,locations=DeathLocation.Corridor,
            camera=DeathCamera.FirstPerson,seconds=3.8f,impactAt=.70f,blackoutAt=.83f,impactResource=Metal,entityScore=true,shadow=true,
            keys=new[]{K(0),K(.25f,pitch:-13,reach:39,asymmetry:-20),K(.49f,y:.09f,z:.08f,pitch:-24,roll:-11,reach:66,knees:35,asymmetry:14),
                K(.69f,y:.20f,z:.12f,pitch:-39,roll:-22,reach:73,knees:51,asymmetry:-10),
                K(.90f,y:-.28f,z:-.24f,pitch:24,roll:33,reach:46,knees:61,brace:.40f)}},
        new(){id="C03",title="The Darkness Closes In",encounter="n4.dark",eventPreview="N4-10",night=4,locations=DeathLocation.Corridor,
            camera=DeathCamera.FirstPerson,seconds=4.8f,impactAt=.71f,impactResource=Slam,textureResource=Pressure,shadow=true,cutLights=true,
            keys=new[]{K(0),K(.26f,x:-.18f,z:-.23f,reach:40,knees:26),K(.51f,x:.10f,y:-.17f,z:-.43f,roll:22,reach:67,knees:46),K(.82f,y:-.64f,z:-.83f,pitch:-75,roll:28,reach:38,knees:72)}},
        new(){id="C04",title="Taken by the Wall",locations=DeathLocation.Corridor|DeathLocation.Room,camera=DeathCamera.FirstPerson,seconds=5.6f,
            impactResource=Pressure,shadow=true,reserved=true,keys=new[]{K(0),K(.34f,x:.17f,pitch:7,reach:51),K(.60f,x:.55f,y:-.24f,roll:-35,reach:72,knees:33),K(.92f,x:1.29f,y:-.56f,roll:-71,reach:35,knees:57)}},
        new(){id="C05",title="The Wrong Door",locations=DeathLocation.Room,camera=DeathCamera.FirstPerson,seconds=4.2f,reserved=true,
            impactResource=Slam,shadow=true,keys=new[]{K(0),K(.33f,z:.22f,pitch:12,reach:50),K(.68f,z:1.14f,y:-.36f,pitch:57,reach:59,knees:42),K(.91f,z:1.42f,y:-.62f,pitch:79,knees:66)}},
        new(){id="O01",title="CCTV Witness",encounter="n3.officefeed",eventPreview="N3-13",night=3,
            locations=DeathLocation.Office,camera=DeathCamera.Surveillance,seconds=5.3f,pool=true,
            impactAt=.73f,blackoutAt=.92f,impactResource=Metal,textureResource="Audio/CCTV Broken",cutLights=true,
            cameraOffset=new Vector3(1.7f,2.05f,-1.55f),keys=new[]{K(0),K(.27f,z:.05f,pitch:8,roll:-5,reach:25,asymmetry:11),
                K(.46f,x:-.07f,y:-.07f,z:-.19f,pitch:-11,roll:9,reach:47,knees:24,twist:-16,asymmetry:-14),
                K(.64f,x:-.35f,y:-.24f,z:-.47f,pitch:-21,roll:30,reach:64,knees:53,twist:21),
                K(.90f,x:-.80f,y:-.59f,z:-.91f,pitch:-72,roll:27,knees:61,reach:20,brace:.39f)}},
        new(){id="O02",title="Office Impact",locations=DeathLocation.Office,camera=DeathCamera.FirstPerson,seconds=3.1f,pool=true,blood=true,
            impactAt=.51f,blackoutAt=.90f,impactResource=Thud,keys=new[]{K(0),K(.25f,x:.10f,roll:-9,reach:34,asymmetry:13),
                K(.51f,x:.48f,y:.11f,pitch:8,roll:-25,reach:53,knees:34,twist:14,asymmetry:22),
                K(.63f,x:.28f,y:-.20f,z:.15f,pitch:29,roll:-18,reach:37,knees:49,twist:-10),
                K(.93f,x:.24f,y:-.57f,z:.31f,pitch:62,roll:-43,reach:19,knees:52,brace:.46f)}},
        new(){id="O03",title="Behind the Chair",locations=DeathLocation.Office,camera=DeathCamera.FirstPerson,seconds=4.4f,pool=true,shadow=true,cutLights=true,
            impactAt=.77f,impactResource=Slam,keys=new[]{K(0),K(.32f,pitch:11,arch:13),K(.60f,z:-.14f,pitch:-14,roll:-18,reach:42),K(.87f,z:-.42f,y:-.61f,pitch:-61,roll:50,reach:68,knees:59)}},
        new(){id="O04",title="Protection Failure",locations=DeathLocation.Office,camera=DeathCamera.Surveillance,seconds=6.9f,
            impactAt=.79f,impactResource=Metal,entityScore=true,cutLights=true,shadow=true,reserved=true,
            keys=new[]{K(0),K(.32f,z:-.12f,reach:35),K(.55f,y:-.22f,z:-.42f,pitch:-17,reach:61,knees:39),K(.76f,y:.31f,z:-.6f,pitch:-39,roll:25,reach:81,knees:65),K(.94f,y:-.61f,z:-.83f,pitch:-74,roll:51,knees:38)}},
        new(){id="H01",title="Chase Capture",encounter="n5.basement",eventPreview="N5-BASEMENT",night=5,
            locations=Open|DeathLocation.Stairs,camera=DeathCamera.FirstPerson,seconds=4.8f,
            impactAt=.40f,impactResource=Metal,entityScore=true,shadow=true,
            keys=new[]{K(0),K(.25f,z:.21f,pitch:17,reach:35,knees:21),K(.52f,y:.17f,z:-.25f,pitch:-27,roll:-29,reach:76,knees:48),K(.84f,y:-.65f,z:-.83f,pitch:-82,roll:45,reach:27,knees:51)}}
    };

    internal static string FallClip(string id,string attack)=>id switch
    {
        "E01" or "E04"=>"Wall Slide",
        "E03"=>"Mirror Recoil",
        "S01" or "S02"=>"Stair Pitch",
        "C01"=>"From Behind",
        "G02"=>"Dragged",
        "G06"=>"Entangled",
        "O01" or "O02"=>"Desk Brace",
        "C02"=>"Overhead",
        "H01" when attack is "CeilingDrop" or "OverheadGrab"=>"Overhead",
        "H01" when attack is "CrawlLunge" or "WallInterception"=>"Low Lunge",
        "H01" or "A01" or "G05" or "O03"=>"Hit Back",
        _=>"Fold"
    };

    internal static DeathVariant Find(string id,HorrorProfile profile=null)=>
        profile?.deathOverrides?.FirstOrDefault(item=>item!=null&&item.id==id)??Array.Find(All,item=>item.id==id);

    internal static DeathLocation Where(StoryDirector story,InteractionScanner scan)
    {
        if(SceneManager.GetActiveScene().name=="Alley")return DeathLocation.Alley;
        if(scan==null)return DeathLocation.Corridor;
        var lift=story.Binding("lift")?.elevator;
        if(lift!=null&&lift.IsInside(scan.transform))return DeathLocation.Lift;
        if(story.IsInArea("office.zone"))return DeathLocation.Office;
        var at=scan.transform.position;
        if(at.x< -2.29f&&at.z>9f)return DeathLocation.Stairs;
        if(Mathf.Abs(at.x)>1.7f&&at.z<9.6f)return DeathLocation.Room;
        return DeathLocation.Corridor;
    }

    internal static DeathVariant Pick(StoryDirector story,HorrorProfile profile,string requested,string encounter,string previous,bool directPreview=false)
    {
        var location=Where(story,InteractionScanner.Active);
        var selected=Find(requested,profile)??All.FirstOrDefault(item=>item.encounter==encounter&&encounter!=null);
        if(selected!=null&&(selected.locations&location)!=0&&
            (directPreview||!selected.needsReview&&!selected.reserved&&(!string.IsNullOrEmpty(selected.encounter)||Fits(selected,InteractionScanner.Active))))return selected;
        if(encounter=="room-000")return Find("G06",profile);
        var available=All.Select(item=>Find(item.id,profile)).Where(item=>item.InProductionPool&&
            (item.locations&location)!=0&&Fits(item,InteractionScanner.Active)).ToArray();
        if(available.Length>1)available=available.Where(item=>item.id!=previous).ToArray();
        return available.Length==0?Find(location==DeathLocation.Lift?"E04":"G01",profile):available[UnityEngine.Random.Range(0,available.Length)];
    }

    static bool Fits(DeathVariant variant,InteractionScanner scanner)
    {
        if(scanner==null||scanner.eyes==null)return true;
        var up=Vector3.up;
        var heading=Vector3.ProjectOnPlane(scanner.eyes.transform.forward,up).normalized;
        if(heading.sqrMagnitude<.01f)heading=scanner.transform.forward;
        var side=Vector3.Cross(up,heading);
        var floor=scanner.transform.position;
        switch(variant.id)
        {
            case "G02": return Open(floor+up*.62f,-heading,1.10f,.28f)&&Open(floor+up*1.06f,-heading,.66f,.25f);
            case "G03": return Open(floor+up*1.66f,up,.65f,.20f)&&Open(floor+up*1.1f,side,.65f,.23f);
            case "G04": return Open(floor+up*1.12f,side,.55f,.24f);
            case "O02": return !Open(floor+up*1.04f,side,1.45f,.26f)||!Open(floor+up*1.04f,heading,1.45f,.26f);
            case "S02": return Open(floor+up*1.12f,-heading,.83f,.23f);
            default: return true;
        }

        bool Open(Vector3 from,Vector3 direction,float distance,float radius)
        {
            foreach(var hit in Physics.SphereCastAll(from,radius,direction,distance,~0,QueryTriggerInteraction.Ignore))
                if(hit.collider!=null&&!hit.collider.transform.IsChildOf(scanner.transform))return false;
            return true;
        }
    }
}
