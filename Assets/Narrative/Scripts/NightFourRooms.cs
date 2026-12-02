using System;
using System.Collections;
using System.Linq;
using UnityEngine;

internal sealed partial class NightFourScene
{
    static readonly Vector3 CandlePoint=new(1.65f,8.74f,1.89f);
    static readonly Vector3 CircuitPoint=new(4.90f,9.88f,1.39f);
    GameObject infantCandle;
    bool candleActive;
    Light room402Lamp;
    Light local503Lamp;
    StairAccessDoor room402Door;
    bool NearYurisRoom=>Near(Room503,3.4f)||(Feet.x is >-6.0f and <-2.16f&&Feet.z is >3.55f and <6.55f&&
        Feet.y is >11.2f and <12.52f);

    void BindRoom402()
    {
        var label=SceneComponents<TextMesh>().FirstOrDefault(label=>label.text=="402");
        if(label==null)return;
        var door=label.transform.parent;
        var corridor=door.parent;
        var leaf=door.Find("Door Leaf");
        if(leaf==null)return;
        // Room 402 had a static doorfront. Open only its bay, leaving the existing 404 opening intact.
        var openingZ=door.position.z;
        var wallPieces=corridor.GetComponentsInChildren<MeshRenderer>(true).Where(renderer=>
            renderer.gameObject.activeSelf&&renderer.enabled&&renderer.gameObject.activeInHierarchy&&
            (renderer.name=="Tiled Wall"||renderer.name=="Plaster Wall"||renderer.name=="Skirting")&&
            renderer.bounds.center.x is >1.99f and <2.18f&&renderer.bounds.size.x<.3f&&
            renderer.bounds.min.z<openingZ-.12f&&renderer.bounds.max.z>openingZ+.12f).ToArray();
        if(wallPieces.Length==0)
        {
            wallPieces=corridor.GetComponentsInChildren<MeshRenderer>(true).Where(renderer=>
                renderer.gameObject.activeInHierarchy&&renderer.enabled&&
                renderer.bounds.center.x is >2.00f and <2.16f&&renderer.bounds.size.x<.4f&&renderer.bounds.size.z>3&&
                renderer.bounds.min.z<openingZ&&renderer.bounds.max.z>openingZ).ToArray();
        }
        foreach(var wall in wallPieces)
        {
            var b=wall.bounds;
            var material=wall.sharedMaterial;
            float left=openingZ-.45f,right=openingZ+.45f;
            WallSlice(b.min.z,left,b.min.y,b.max.y);
            WallSlice(right,b.max.z,b.min.y,b.max.y);
            if(b.max.y>10.87f)WallSlice(left,right,Mathf.Max(10.87f,b.min.y),b.max.y);
            wall.gameObject.SetActive(false);
            undo.Add(()=>{if(wall!=null)wall.gameObject.SetActive(true);});
            void WallSlice(float start,float end,float bottom,float top)
            {
                if(end-start<.008f||top-bottom<.008f)return;
                Solid("402 doorway surround",new Vector3(b.center.x,(bottom+top)*.5f,(start+end)*.5f),
                    new Vector3(b.size.x,top-bottom,end-start),material,true);
            }
        }
        var source=SceneComponents<Transform>().FirstOrDefault(item=>item.name=="Room 503");
        Material Surface(string name,Color color) =>
            source!=null&&source.Find(name)?.GetComponent<Renderer>() is Renderer renderer&&renderer!=null
            ? renderer.sharedMaterial : MaterialOf(color,.2f);
        var plaster=Surface("Room Wall",new Color(.43f,.41f,.35f));
        var floor=Surface("Room Floor",new Color(.23f,.22f,.18f));
        Solid("402 · floor",new Vector3(3.67f,8.63f,1.87f),new Vector3(3.15f,.14f,3.20f),floor,true);
        Solid("402 · ceiling",new Vector3(3.67f,11.43f,1.87f),new Vector3(3.15f,.10f,3.20f),plaster,true);
        foreach(float z in new[]{.26f,3.46f})Solid("402 · side wall",new Vector3(3.70f,10.05f,z),new Vector3(3.14f,2.70f,.12f),plaster,true);
        Solid("402 · exterior wall",new Vector3(5.22f,10.05f,1.87f),new Vector3(.14f,2.70f,3.20f),plaster,true);

        var pivot=Child("402 · door hinge",door.TransformPoint(new Vector3(-.43f,0,.05f))).transform;
        pivot.rotation=door.rotation;
        var movingParts=new[]{leaf,door.Find("Door Handle"),door.Find("Letter Slot")}.Where(part=>part!=null).ToArray();
        foreach(var part in movingParts)part.SetParent(pivot,true);
        var gate=door.Find("Security Gate");
        if(gate!=null)gate.gameObject.SetActive(false);
        undo.Add(()=>
        {
            foreach(var part in movingParts)if(part!=null&&door!=null)part.SetParent(door,true);
            if(gate!=null)gate.gameObject.SetActive(true);
        });
        room402Door=Child("402 · maintenance lock",door.position).AddComponent<StairAccessDoor>();
        room402Door.leaf=pivot;
        // The hinge transform carries the original door rotation; the swing happens in its local frame.
        var hingeFrame=Child("402 · hinge frame",pivot.position).transform;
        hingeFrame.rotation=door.rotation;
        pivot.SetParent(hingeFrame,true);
        room402Door.requiredKeyId="Maintenance";
        room402Door.openingAngle=-94;
        AddTarget("Unlock Room 402",door.position+Vector3.up*1.04f+Vector3.left*.20f,new Vector3(.18f,.78f,.54f),
            ()=>Working&&!room402Door.open,()=>
            {
                if(!BuildingKeys.Has("Maintenance")){story.Presentation.Notify("The B1 maintenance key is on the office key board.");return;}
                room402Door.Interact(scan);
            });
        AddTarget("Close Room 402",door.position+Vector3.up*.98f+Vector3.right*.51f+Vector3.back*.50f,new Vector3(.19f,.54f,.22f),
            ()=>Working&&room402Door.open,()=>room402Door.Interact(scan));
        var originalPanel=supply!=null?supply.parent:null;
        if(originalPanel==null&&mainPanel!=null)originalPanel=mainPanel;
        if(originalPanel!=null)
        {
            var sourceMaterial=originalPanel.GetComponentsInChildren<Renderer>().Select(renderer=>renderer.sharedMaterial)
                .FirstOrDefault(material=>material!=null);
            Surface402Panel(sourceMaterial);
        }
        else Surface402Panel(null);
        room402Lamp=MakeLight("402 · maintenance light",new Vector3(3.86f,11.28f,2.34f),new Color(.68f,.76f,.82f),1.25f,3.8f);
        AddTarget("Inspect Room 402 circuit",CircuitPoint,new Vector3(.32f,.40f,.47f),
            ()=>Working&&Has("power.restored")&&!Has("402.inspected"),()=>
            {
                Mark("402.inspected");
                story.Presentation.Notify("The local breaker tripped. Reset the switch below it.");
            });
        var localSwitch=Child("402 · breaker switch",CircuitPoint+Vector3.down*.21f).AddComponent<PowerSwitch>();
        var roomCircuit=ScriptableObject.CreateInstance<PowerCircuit>();
        roomCircuit.id="Night 4 Room 402";
        roomCircuit.startsEnabled=Has("402.done");
        undo.Add(()=>Destroy(roomCircuit));
        var circuitOwner=Child("402 · lighting circuit",room402Lamp.transform.position);
        circuitOwner.SetActive(false);
        var roomLighting=circuitOwner.AddComponent<LightCircuit>();
        roomLighting.circuit=roomCircuit;
        roomLighting.lights=new[]{room402Lamp};
        circuitOwner.SetActive(true);
        localSwitch.circuit=roomCircuit;
        localSwitch.lever=Solid("402 · switch lever",localSwitch.transform.position,new Vector3(.035f,.065f,.027f),
            MaterialOf(new Color(.14f,.14f,.13f),.35f)).transform;
        localSwitch.lever.SetParent(localSwitch.transform,true);
        AddTarget("Reset Room 402 breaker",localSwitch.transform.position,new Vector3(.25f,.18f,.33f),
            ()=>Working&&Has("402.inspected")&&!Done("402"),()=>
            {
                localSwitch.Interact(scan);
                if(room402Lamp.enabled)
                {
                    story.SetMaintenance("N4-402","Local breaker reset · circuit operational");
                    Mark("402.done");
                }
            });
    }

    void Surface402Panel(Material existing)
    {
        var metal=existing!=null?existing:MaterialOf(new Color(.27f,.29f,.26f),.38f);
        Solid("402 · metal breaker box",CircuitPoint+Vector3.right*.09f,new Vector3(.14f,.50f,.39f),metal);
        Solid("402 · breaker backing plate",CircuitPoint+Vector3.left*.001f+Vector3.down*.15f,new Vector3(.018f,.16f,.20f),
            MaterialOf(new Color(.09f,.095f,.087f),.3f));
        Solid("402 · conduit",CircuitPoint+new Vector3(.094f,.77f,0),new Vector3(.027f,1.02f,.032f),metal);
    }

    void BindRoom503()
    {
        var room=SceneComponents<Transform>().FirstOrDefault(item=>item.name=="Room 503");
        if(room!=null)
        {
            local503Lamp=room.GetComponentsInChildren<Light>().FirstOrDefault(item=>item.name=="Light");
            foreach(var name in new[]{"Small Slippers","Wooden Toy Train","Child Bunk Frame"})
            {
                var item=room.Find(name);
                if(item==null||!item.gameObject.activeSelf)continue;
                item.gameObject.SetActive(false);
                undo.Add(()=>{if(item!=null)item.gameObject.SetActive(true);});
            }
        }
        var paper=MaterialOf(new Color(.55f,.45f,.30f),.19f);
        var salt=MaterialOf(new Color(.89f,.88f,.83f),.23f);
        ProtectiveSalt.Room201(transform,salt);
        ProtectivePaper.BesideRoom201Note(transform);
        var entrance=new Vector3(-1.80f,12.99f,5.58f);
        var window=new Vector3(-5.91f,13.19f,5.60f);
        var saltPoint=new Vector3(-2.22f,11.619f,5.02f);
        protection=new[]
        {
            MakeCharm("503 · entrance charm",entrance,paper),
            Child("503 · window charms",window),ProtectiveSalt.Place(transform,saltPoint,.54f,salt,503)
        };
        for(int i=0;i<3;i++)
        {
            var charm=MakeCharm("Window paper "+(i+1),window+new Vector3(-.03f,i*.098f,-.19f+i*.18f),paper);
            charm.transform.SetParent(protection[1].transform,true);
        }
        string[] labels={"Take down the entrance charm","Remove the papers beside the window","Sweep away the protective salt"};
        Vector3[] targets={entrance+Vector3.right*.10f,window+Vector3.right*.21f,saltPoint+Vector3.up*.06f};
        for(int i=0;i<targets.Length;i++)
        {
            int index=i;
            AddTarget(labels[i],targets[i],i==2?new Vector3(.32f,.15f,.62f):new Vector3(.24f,.28f,.43f),
                ()=>CanRemove(index),()=>RemoveProtection(index));
        }
        var refusal=story.Binding("desk.telephone")?.transform;
        if(refusal!=null)
            AddTarget("Report the request about Room 503",refusal.position+new Vector3(.02f,.18f,.20f),new Vector3(.26f,.16f,.27f),
                ()=>Has("call.done")&&!Has("cleaned")&&!Has("refused")&&!Has("yuri.missing"),RefuseCleaning);
        AddTarget("Leave the protective materials in place",Room503+Vector3.up*.80f+Vector3.forward*.55f,new Vector3(.19f,.26f,.25f),
            ()=>Has("call.done")&&!Has("cleaned")&&!Has("refused")&&!Has("yuri.missing"),RefuseCleaning);

        var desk=room!=null?room.Find("Child Writing Desk"):null;
        if(desk!=null)
        {
            var items=MaterialOf(new Color(.16f,.21f,.22f),.23f);
            Solid("503 · university notebook",desk.position+new Vector3(.04f,.046f,.06f),new Vector3(.16f,.020f,.12f),items);
        }
    }

    GameObject MakeCharm(string name,Vector3 at,Material paper)
    {
        var charm=Solid(name,at,new Vector3(.005f,.141f,.065f),paper);
        var ink=MaterialOf(new Color(.12f,.069f,.052f),.27f);
        for(int line=0;line<7;line++)
        {
            var mark=Solid("Faded ink",at+new Vector3(.004f,.045f-line*.014f,0),
                new Vector3(.002f,.0025f,.013f+(line%3)*.008f),ink);
            mark.transform.SetParent(charm.transform,true);
        }
        return charm;
    }

    bool CanRemove(int index)
    {
        return Working&&Has("call.done")&&!Has("refused")&&!Has("yuri.missing")&&!Has("protection."+index)&&
            (index==0||Has("protection."+(index-1)));
    }

    void ApplyProtection()
    {
        if(protection==null)return;
        for(int i=0;i<protection.Length;i++)protection[i].SetActive(!Has("protection."+i)&&!Has("protection.destroyed"));
    }

    void OfferProtectionDecision()
    {
        if(Has("503.choice.seen"))return;
        Mark("503.choice.seen");
        Stage="Room 503 · Protective materials";
        if(room503Door?.entrance!=null)
        {
            room503Door.locked=false;
            room503Door.entrance.SetLocked(false);
            room503Door.entrance.open=true;
            if(room503Door.gate!=null){room503Door.gate.locked=false;room503Door.gate.open=true;}
        }
        story.Presentation.Objective("Check on Yuri","See what happened in Room 503, or report the request from the office.");
    }

    void RemoveProtection(int index)
    {
        if(!CanRemove(index))return;
        if(index==2&&Ready)
        {
            StartEvent("N4-CLEAN",FinishCleaning());
            return;
        }
        if(index==2)return;
        Mark("protection."+index);
        ApplyProtection();
        Sound("Paper pulled free",protection[index].transform.position,index==0?Drip:media?.knock,.38f,5);
        SetRainQuiet(true);
        if(index==1&&local503Lamp!=null)StartCoroutine(Flicker(local503Lamp,.62f,.16f));
    }

    IEnumerator FinishCleaning()
    {
        if(!Arm("clean"))yield break;
        Mark("protection.2");
        Mark("cleaned");
        ApplyProtection();
        story.SetTask("n4.clean",PhoneManagementData.TaskStatus.Completed);
        Sound("Low resonance in Room 503",Room503,media?.officeAppearance?.drone,.65f,8);
        Breach("clean");
        if(story.FatalSequenceActive)yield break;
        EndRule("clean");
        aftermathAt=Time.time+3;
    }

    void RefuseCleaning()
    {
        if(Has("cleaned")||Has("refused"))return;
        Mark("refused");
        story.SetTask("n4.clean",PhoneManagementData.TaskStatus.Reported);
        story.Send("Supervisor","I'm leaving the salt and papers where they are until I can speak to Yuri.",true);
        Say("refuse");
        Sound("Pressure behind Yuri's door",Room503+Vector3.left,Resources.Load<AudioClip>("Audio/Entity/Window Pressure"),.55f,11);
        aftermathAt=Time.time+3;
    }

    IEnumerator Disappear()
    {
        Stage="Yuri calls from inside the room";
        Mark("protection.destroyed");
        ApplyProtection();
        SetRainQuiet(true);
        var inside=Room503+new Vector3(-1.65f,.06f,-.26f);
        Sound("Faint crying inside the room",inside,media?.infant,.24f,8);
        if(yuri!=null){yuri.position=inside;ShowResident(yuri);}
        yield return new WaitForSeconds(1.1f);
        BeginScore(.95f);
        yield return Conversation("voice");
        if(local503Lamp!=null)StartCoroutine(Flicker(local503Lamp,.85f,.29f));
        var figure=SpawnPartialFigure(inside+new Vector3(-.36f,0,-.67f),Vector3.left,HasshakuPlacement.IndoorHeight,null,true,bend:true);
        yield return new WaitForSeconds(.50f);
        Stage="Impact and blackout";
        score.SetProximity(1);
        Sound("Room 503 collapse",inside,Resources.Load<AudioClip>("Audio/Entity/Room 503 Collapse"),.94f,12);
        yield return story.Presentation.Fade(1,.18f);
        if(figure!=null)Destroy(figure);
        if(yuri!=null)yuri.gameObject.SetActive(false);
        yield return new WaitForSeconds(.45f);
        yield return story.Presentation.Fade(0,.48f);
        score.Release();
        Mark("yuri.missing");
        Stage="Room 503 is empty";
        story.Presentation.Objective("","");
        yield return Conversation("gone");
        yield return Conversation(Has("cleaned")?"removed":"left");
        yield return new WaitForSeconds(2.4f);
        SetRainQuiet(false);
        story.Presentation.Objective("Return to the security office","Tell the supervisor what happened.");
    }

    IEnumerator InfantCry()
    {
        if(!Arm("candle"))yield break;
        Stage="Crying behind the door";
        var cry=Sound("Infant behind 402",CandlePoint+Vector3.right*1.1f+Vector3.up*.6f,media?.infant,NarrativeSfx.Level(.63f),11,true);
        candleActive=true;
        var wax=MaterialOf(new Color(.65f,.55f,.37f),.2f);
        var place=CandlePoint+Vector3.up*.08f+Vector3.forward*.45f;
        infantCandle=Solid("Candle",place,new Vector3(.047f,.080f,.047f),wax,false,PrimitiveType.Cylinder);
        infantCandle.SetActive(false);
        AddTarget("Place the candle beside the door",place+Vector3.up*.12f,new Vector3(.38f,.36f,.43f),()=>candleActive,
            ()=>{if(candleActive){candleActive=false;infantCandle.SetActive(true);Mark("candle.placed");}});
        for(float t=0;t<20&&candleActive&&Near(CandlePoint,4.0f);t+=Time.deltaTime)yield return null;
        candleActive=false;
        if(cry!=null)Destroy(cry.gameObject);
        if(Has("candle.placed"))
        {
            var flame=MakeLight("Candle flame",place+Vector3.up*.08f,new Color(1,.48f,.10f),.75f,.8f);
            yield return new WaitForSeconds(.92f);
            Destroy(flame.gameObject);
            Sound("Crying behind Aki",Eyes.position-Eyes.forward*.59f,media?.infant,.94f,7);
            Breach("candle");
        }
        if(!story.FatalSequenceActive)EndRule("candle");
    }
}
