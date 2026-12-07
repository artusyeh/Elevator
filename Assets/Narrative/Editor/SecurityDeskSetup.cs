using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class ApartmentBuilder
{
    const string DeskAudio="Assets/Narrative/Desk Audio/";
    const string ApartmentScene="Assets/Scenes/Apartment.unity";

    [MenuItem("Horror Game/Narrative/Install Security Desk")]
    public static void InstallSecurityDesk()
    {
        var scene=SceneManager.GetSceneByPath(ApartmentScene);
        bool openHere=!scene.isLoaded;
        if(openHere)scene=EditorSceneManager.OpenScene(ApartmentScene,OpenSceneMode.Additive);
        try
        {
            var ground=scene.GetRootGameObjects().Single(g=>g.name=="Apartment").transform.Find("Ground Floor");
            var room=ground.Find("Management Room");
            var lobby=ground.Find("Lobby");
            if(room.Find("Desk Duty")!=null)return;

            Plain("Radio Charcoal",new Color(.081f,.086f,.079f),.24f);
            Plain("Radio Faceplate",new Color(.245f,.241f,.201f),.36f,.21f);
            Plain("Radio Tuning Red",new Color(.49f,.051f,.031f),.32f);
            var lamp=Plain("Radio Warm Indicator",new Color(.43f,.18f,.044f),.34f);
            lamp.EnableKeyword("_EMISSION");
            lamp.SetColor("_EmissionColor",new Color(1f,.31f,.025f)*.65f);
            Plain("Ledger Cover Cloth",new Color(.112f,.16f,.144f),.16f);
            var parchment=Plain("Ledger Aged Leaf",new Color(.89f,.81f,.64f),.08f);
            parchment.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Narrative/Whiteboard/Note Paper.png"));
            Plain("Ledger Print Rules",new Color(.34f,.37f,.32f),.18f);
            Plain("Reception Worn Brass",new Color(.45f,.32f,.15f),.36f,.73f);

            var desk=room.Find("Workstation/Management Desk");
            float surface=BoundsOf(desk).max.y;
            var dutyRoot=G("Desk Duty",room);
            var duty=dutyRoot.gameObject.AddComponent<OfficeDeskDuty>();
            duty.demoDelivery=new OfficeVisit{id="test.delivery",kind=OfficeVisitorKind.Delivery,name="N. Tanaka",
                destination="404",purpose="Parcel",arrivalTime="22:43",departureTime="22:51"};
            duty.demoResident=new OfficeVisit{id="test.resident",kind=OfficeVisitorKind.Resident,name="Resident",
                destination="203",purpose="Could you check the light on the second floor?"};
            var legacy=room.Find("Workstation/Desk Items/Radio");
            if(legacy!=null)legacy.gameObject.SetActive(false);
            MakeOfficeRadio(dutyRoot,surface);
            duty.register=MakeVisitorRegister(dutyRoot,surface,duty);
            MakeReception(lobby,duty);
            duty.futureEntranceBuffer=G("Outside visitor arrival buffer",lobby);
            duty.futureEntranceBuffer.position=new Vector3(-1.51f,.04f,-.36f);
            duty.visitorWindowMark=G("Visitor at reception",lobby);
            duty.visitorWindowMark.SetPositionAndRotation(new Vector3(-1.53f,.04f,3.74f),Quaternion.Euler(0,-90,0));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Installed the radio, visitor register, wall-mounted reception intercom and service bell.");
        }
        finally { if(openHere)EditorSceneManager.CloseScene(scene,true); }
    }

    static Transform DeskBox(string name,Transform parent,Vector3 pos,Vector3 size,string material)
    {
        var o=GameObject.CreatePrimitive(PrimitiveType.Cube);
        o.name=name;
        o.transform.SetParent(parent,false);
        o.transform.localPosition=pos;
        o.transform.localScale=size;
        UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());
        o.GetComponent<Renderer>().sharedMaterial=M(material);
        return o.transform;
    }

    static AudioSource DeskSound(Transform parent,string file,float range,float loudness)
    {
        var source=parent.gameObject.AddComponent<AudioSource>();
        source.clip=file==null?null:DeskClip(file);
        source.playOnAwake=false;
        source.spatialBlend=1;
        source.dopplerLevel=0;
        source.rolloffMode=AudioRolloffMode.Linear;
        source.minDistance=.4f;
        source.maxDistance=range;
        source.volume=loudness;
        return source;
    }

    static AudioClip DeskClip(string file) =>
        AssetDatabase.LoadAssetAtPath<AudioClip>(DeskAudio+file+".wav") ??
        throw new InvalidOperationException("Missing desk audio: "+file);

    static void MakeOfficeRadio(Transform parent,float surface)
    {
        var root=G("Portable AM FM Radio",parent);
        root.SetPositionAndRotation(new Vector3(-3.415f,surface,4.235f),Quaternion.Euler(0,-90,0));
        var radio=root.gameObject.AddComponent<OfficeRadio>();
        B("Molded cabinet",root,new Vector3(0,.066f,0),new Vector3(.234f,.12f,.133f),"Radio Charcoal",true,.011f);
        B("Inset face",root,new Vector3(0,.064f,.068f),new Vector3(.218f,.095f,.006f),"Radio Faceplate",false,.0017f);
        foreach(float x in new[]{-.084f,.084f})
        {
            DeskBox("Rubber foot",root,new Vector3(x,.003f,0),new Vector3(.029f,.006f,.091f),"Black Rubber");
            DeskBox("Carry handle base",root,new Vector3(x,.129f,-.031f),new Vector3(.018f,.022f,.021f),"Radio Charcoal");
        }
        DeskBox("Carry handle grip",root,new Vector3(0,.142f,-.031f),new Vector3(.184f,.015f,.023f),"Radio Charcoal");
        for(int i=0;i<8;i++)
            DeskBox("Recessed speaker slot",root,new Vector3(.054f,.032f+i*.009f,.072f),
                new Vector3(i is 0 or 7?.077f:.09f,.0042f,.003f),"Black Rubber");
        DeskBox("Dial window",root,new Vector3(-.055f,.095f,.072f),new Vector3(.087f,.024f,.005f),"Black Rubber");
        radio.tuningNeedle=DeskBox("Tuning pointer",root,new Vector3(-.086f,.098f,.075f),new Vector3(.0018f,.012f,.0015f),"Radio Tuning Red");
        var face=Quaternion.Euler(0,180,0);
        for(int i=0;i<8;i++)
            DeskBox("Dial graduation",root,new Vector3(-.091f+i*.010f,.089f,.075f),
                new Vector3(.001f,i%2==0?.007f:.004f,.0015f),"Aged Plastic");
        Text("FM    78    86    94",root,new Vector3(-.055f,.103f,.076f),.0054f,face,new Color(.79f,.75f,.6f));
        var antenna=G("Telescopic aerial",root);
        antenna.localPosition=new Vector3(.093f,.126f,-.048f);
        Rod("Aerial base",antenna,Vector3.zero,new Vector3(0,.022f,0),.005f,"Radio Charcoal");
        Rod("Aerial lower shaft",antenna,new Vector3(0,.014f,0),new Vector3(-.076f,.061f,0),.0028f,"Stainless Steel");
        Rod("Aerial upper shaft",antenna,new Vector3(-.076f,.061f,0),new Vector3(-.171f,.118f,0),.0017f,"Stainless Steel");

        MakeDial(root,radio,RadioControl.Action.Power,-.089f,"PWR");
        MakeDial(root,radio,RadioControl.Action.Volume,-.054f,"VOL");
        MakeDial(root,radio,RadioControl.Action.Tune,-.019f,"TUNE");
        radio.powerLamp=DeskBox("Pilot light",root,new Vector3(-.088f,.118f,.062f),
            new Vector3(.009f,.006f,.004f),"Radio Tuning Red").GetComponent<Renderer>();
        radio.standby=M("Radio Tuning Red");
        radio.powered=M("Radio Warm Indicator");
        radio.officeCircuit=AssetDatabase.LoadAssetAtPath<PowerCircuit>("Assets/Building/Circuits/Security Room.asset");
        var speaker=G("Cabinet speaker",root);
        speaker.localPosition=new Vector3(.05f,.06f,.065f);
        radio.speaker=DeskSound(speaker,null,7.5f,.31f);
        radio.speaker.loop=true;
        speaker.gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency=280;
        speaker.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency=3100;
        radio.stations=new[]
        {
            new OfficeRadio.Station{label="Late-night talk",programme=DeskClip("Late Night Talk"),markerPosition=-.086f},
            new OfficeRadio.Station{label="Light music",programme=DeskClip("Night Keys"),markerPosition=-.056f},
            new OfficeRadio.Station{label="Weather bulletin",programme=DeskClip("Weather Bulletin"),markerPosition=-.026f}
        };
    }

    static void MakeDial(Transform root,OfficeRadio radio,RadioControl.Action action,float x,string label)
    {
        var dial=G(label,root);
        dial.localPosition=new Vector3(x,.049f,.075f);
        Rod("Knurled knob",dial,Vector3.zero,Vector3.forward*.009f,.012f,"Radio Charcoal");
        var tick=DeskBox("Knob index",dial,new Vector3(0,.006f,.0095f),new Vector3(.0018f,.006f,.0015f),"Aged Plastic");
        if(action==RadioControl.Action.Volume)
        {
            var pivot=G("Volume index",dial);
            tick.SetParent(pivot,false);
            radio.volumeDial=pivot;
        }
        var hit= dial.gameObject.AddComponent<BoxCollider>();
        hit.center=Vector3.forward*.006f;
        hit.size=new Vector3(.032f,.028f,.015f);
        var input=dial.gameObject.AddComponent<RadioControl>();
        input.radio=radio;
        input.control=action;
        Text(label,root,new Vector3(x,.028f,.075f),.0056f,Quaternion.Euler(0,180,0),new Color(.81f,.75f,.59f));
    }

    static VisitorRegisterBook MakeVisitorRegister(Transform parent,float surface,OfficeDeskDuty duty)
    {
        var root=G("Visitor Register Book",parent);
        root.SetPositionAndRotation(new Vector3(-3.427f,surface,3.313f),Quaternion.Euler(0,90,0));
        B("Clothbound hard cover",root,new Vector3(0,.006f,0),new Vector3(.263f,.012f,.205f),"Ledger Cover Cloth",false,.003f);
        B("Cloth spine",root,new Vector3(0,.006f,0),new Vector3(.022f,.015f,.207f),"Ledger Cover Cloth",false,.005f);
        MakeLedgerLeaf(root,-.061f,.119f,.192f,.0182f,-.65f);
        MakeLedgerLeaf(root,.061f,.120f,.189f,.0175f,.73f);
        var book=root.gameObject.AddComponent<VisitorRegisterBook>();
        book.duty=duty;
        book.pen=DeskSound(root,"Writing in Register",2.5f,.37f);
        var collider=root.gameObject.AddComponent<BoxCollider>();
        collider.center=new Vector3(0,.014f,0);
        collider.size=new Vector3(.262f,.029f,.204f);
        float[] columns={-.115f,-.079f,-.006f,.030f,.087f};
        float[] edges={-.119f,-.083f,-.010f,.025f,.083f,.120f};
        string[] headers={"TIME IN","VISITOR","ROOM","PURPOSE","TIME OUT"};
        var ink=new Color(.062f,.123f,.240f);
        var print=new Color(.18f,.20f,.15f);
        var type=AssetDatabase.LoadAssetAtPath<Font>("Assets/UI/Typography/BarlowSemiCondensed-Medium.ttf");
        var hand=AssetDatabase.LoadAssetAtPath<Font>("Assets/Narrative/Whiteboard/Kalam-Regular.ttf");
        BookText(root,type,"AOBA APARTMENTS   /   VISITOR REGISTER",-.114f,.074f,.011f,print);
        BookText(root,type,"NOV  /  NIGHT DESK",.045f,.055f,.007f,print);
        for(int i=0;i<headers.Length;i++)BookText(root,type,headers[i],columns[i],.034f,.007f,print);
        for(int i=0;i<8;i++)
            DeskBox("Printed horizontal rule",root,new Vector3(0,.0232f,.047f-i*.0172f),new Vector3(.239f,.00018f,.00043f),"Ledger Print Rules");
        foreach(float x in edges)
            DeskBox("Printed column rule",root,new Vector3(x,.0232f,-.0132f),new Vector3(.00043f,.00018f,.1204f),"Ledger Print Rules");
        var old=new[]{new[]{"18:12","K. Mori","502","Key return","18:19"},new[]{"20:05","T. Endo","604","Courier","20:11"}};
        book.liveRows=new VisitorRegisterBook.Row[4];
        for(int row=0;row<6;row++)
        {
            var cells=new TextMesh[5];
            for(int i=0;i<cells.Length;i++)
                cells[i]=BookText(root,hand,row<old.Length?old[row][i]:"",columns[i]+((row+i)%3-1)*.00067f,
                    .014f-row*.0172f+((row*2+i)%3-1)*.0006f,.0094f+(i%2)*.0006f,ink,((row+i)%5-2)*.8f);
            if(row>=old.Length)
                book.liveRows[row-old.Length]=new VisitorRegisterBook.Row{timeIn=cells[0],visitor=cells[1],destination=cells[2],purpose=cells[3],timeOut=cells[4]};
        }
        return book;
    }

    static void MakeLedgerLeaf(Transform root,float x,float w,float d,float y,float tilt)
    {
        var pages=B("Bound paper block",root,new Vector3(x,.015f,0),new Vector3(w,.010f,d),"Paper",false,.002f);
        pages.localRotation=Quaternion.Euler(0,tilt,0);
        var leaf=Q("Aged paper leaf",root,new Vector3(x,y+.0038f,0),new Vector2(w*.99f,d*.99f),
            M("Ledger Aged Leaf"),Quaternion.Euler(90,0,tilt));
        for(int i=0;i<3;i++)
        {
            var edge=DeskBox("Visible page edge",root,new Vector3(x,.013f+i*.0022f,-d/2-.00045f),
                new Vector3(w-.003f,.0003f,.0006f),"Ledger Aged Leaf");
            edge.localRotation=Quaternion.Euler(0,tilt,0);
        }
    }

    static TextMesh BookText(Transform root,Font font,string value,float x,float z,float size,Color color,float slant=0)
    {
        var label=G("Ledger lettering",root);
        label.localPosition=new Vector3(x,.0235f,z);
        label.localRotation=Quaternion.Euler(90,0,slant);
        var line=label.gameObject.AddComponent<TextMesh>();
        line.font=font;
        line.fontSize=64;
        line.characterSize=size/6;
        line.anchor=TextAnchor.MiddleLeft;
        line.color=color;
        line.text=value;
        label.GetComponent<Renderer>().sharedMaterial=font.material;
        return line;
    }

    static void MakeReception(Transform lobby,OfficeDeskDuty duty)
    {
        var sill=lobby.Find("Reception Sill").GetComponent<Renderer>().bounds;
        var outer=G("Reception Service Bell",lobby);
        outer.position=new Vector3(-1.923f,sill.max.y,3.735f);
        Rod("Rubber rim",outer,Vector3.zero,Vector3.up*.007f,.045f,"Black Rubber");
        Rod("Cast metal base",outer,Vector3.up*.006f,Vector3.up*.012f,.042f,"Reception Worn Brass");
        var dome=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        dome.name="Spun brass dome";
        dome.transform.SetParent(outer,false);
        dome.transform.localPosition=Vector3.up*.013f;
        dome.transform.localScale=new Vector3(.078f,.060f,.078f);
        UnityEngine.Object.DestroyImmediate(dome.GetComponent<Collider>());
        dome.GetComponent<Renderer>().sharedMaterial=M("Reception Worn Brass");
        Rod("Plunger",outer,Vector3.up*.037f,Vector3.up*.049f,.005f,"Reception Worn Brass");
        Rod("Press cap",outer,Vector3.up*.047f,Vector3.up*.053f,.009f,"Black Rubber");
        var bellHit=outer.gameObject.AddComponent<BoxCollider>();
        bellHit.center=Vector3.up*.024f;
        bellHit.size=new Vector3(.092f,.056f,.092f);
        var ring=outer.gameObject.AddComponent<ReceptionControl>();
        ring.visitorSide=true;
        ring.duty=duty;
        duty.bell=DeskSound(outer,"Reception Bell",8,.72f);

        var inside=G("Reception Intercom",lobby);
        inside.SetPositionAndRotation(new Vector3(-2.181f,1.43f,5.10f),Quaternion.LookRotation(Vector3.up,Vector3.left));
        inside.localScale=Vector3.one*1.45f;
        B("Intercom housing",inside,new Vector3(0,.025f,0),new Vector3(.127f,.05f,.076f),"Aged Plastic",true,.006f);
        for(int i=0;i<4;i++)
            DeskBox("Speaker slot",inside,new Vector3(-.019f,.051f,-.015f+i*.009f),new Vector3(.058f,.0014f,.0032f),"Radio Charcoal");
        DeskBox("Push to talk key",inside,new Vector3(.035f,.052f,0),new Vector3(.026f,.008f,.031f),"Radio Charcoal");
        inside.gameObject.AddComponent<ReceptionControl>().duty=duty;
    }
}
