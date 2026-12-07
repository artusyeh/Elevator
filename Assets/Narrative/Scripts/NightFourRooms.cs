using System;
using System.Collections;
using System.Linq;
using UnityEngine;

internal sealed partial class NightFourScene
{
    static readonly Vector3 CandlePoint=new(1.65f,8.74f,1.89f);
    GameObject infantCandle;
    bool candleActive;
    Light local503Lamp;
    RoomAccessLock room402Access;
    RoomCircuitPanel room402Panel;
    bool NearYurisRoom=>Near(Room503,3.4f)||(Feet.x is >-6.0f and <-2.16f&&Feet.z is >3.55f and <6.55f&&
        Feet.y is >11.2f and <12.52f);

    void BindRoom402()
    {
        room402Access=SceneComponents<RoomAccessLock>().FirstOrDefault(door=>door.roomNumber=="402");
        var room=SceneComponents<Transform>().FirstOrDefault(part=>part.name=="Room 402");
        if(room402Access==null||room==null)return;
        var panel=room.GetComponentInChildren<RoomCircuitPanel>(true);
        if(panel==null)return;
        room402Panel=panel;
        panel.Available=()=>Working&&Has("power.restored")&&!Done("402");
        panel.Inspected=()=>Has("402.inspected");
        panel.Inspect=()=>
            {
                Mark("402.inspected");
                story.Presentation.Notify("A wire has come loose at the terminal. I can reconnect it.");
            };
        panel.ResetBreaker=()=>
            {
                story.SetMaintenance("N4-402","Loose connection secured · circuit operational");
                Mark("402.done");
                Say("402.reconnected");
            };
        BuildingPower.SetCircuit(panel.circuit,Has("402.done"));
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
        var entrancePaper=ProtectivePaper.BesideRoom503Door(transform,room503Door!=null?room503Door.transform.position:Room503);
        var entrance=entrancePaper.position;
        var window=new Vector3(-5.91f,13.19f,5.60f);
        var saltPoint=new Vector3(-2.22f,11.619f,5.02f);
        protection=new[]
        {
            entrancePaper.gameObject,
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
            (index<2||Has("protection.0")&&Has("protection.1")&&Ready);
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
        story.Presentation.Objective("Check on Yuri",Has("refused")?
            "Room 503 · See if she's still there.":"Room 503 · Report the request from its task details if it seems suspicious.");
    }

    void RemoveProtection(int index)
    {
        if(!CanRemove(index))return;
        if(index==2)
        {
            StartEvent("N4-CLEAN",FinishCleaning());
            return;
        }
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
        story.Send("Supervisor",Has("protection.0")||Has("protection.1")?
            "I stopped the work in 503. Can you confirm who sent the request?":
            "I'm leaving the salt and papers where they are until I can speak to Yuri.",true);
        story.Presentation.Notify("Suspicious request reported. Check on Yuri in Room 503.");
        Say("refuse");
        Sound("Pressure behind Yuri's door",Room503+Vector3.left,Resources.Load<AudioClip>("Audio/Entity/Window Pressure"),.55f,11);
        aftermathAt=Time.time+3;
    }

    internal bool ReportSuspiciousRequest()
    {
        if(!Working||!Has("call.done")||Has("cleaned")||Has("refused")||Has("yuri.missing"))return false;
        RefuseCleaning();
        return true;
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
        if(figure!=null)score.Reveal(.54f);
        yield return new WaitForSeconds(.50f);
        Stage="Impact and blackout";
        score.SetProximity(1);
        Sound("Room 503 collapse",inside,Resources.Load<AudioClip>("Audio/Entity/Room 503 Collapse"),1f,17);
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
