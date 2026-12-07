using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed partial class NightFourScene
{
    static readonly Vector3 AwningPosition=new(-2.75f,3.12f,5.20f);
    static readonly Vector3 PuddlePoint=new(-.38f,.025f,19.65f);
    static readonly Vector3 CorridorLeak=new(-1.45f,5.83f,8.40f);
    static readonly Vector3 LightningFigure=new(4.45f,.04f,25.44f);
    static readonly Vector3 PassageView=new(.38f,.04f,24.32f);
    Transform vending,awning;
    GameObject puddlePhoto;
    ParticleSystem rain,impacts;
    Light lightning;
    AudioSource rainBed,awningRain,drain,windowRain,stormWind;
    Material rainMaterial,splashMaterial,wetTrack,waterFilm;
    AlleyAtmosphere.Fixture[] rainLamps=Array.Empty<AlleyAtmosphere.Fixture>();
    readonly Dictionary<Vector2Int,float> rainLightSamples=new();
    Vector3 machinePosition;
    Quaternion machineRotation;
    BoxCollider[] machineBoxes=Array.Empty<BoxCollider>();
    Vector3 machineHinge;
    float nextWeatherSample,nextThunder,puddleUntil,nextRipple;
    bool wetDeparture,rainQuiet;
    readonly float[,] roofHeights=new float[10,76];
    readonly Dictionary<Vector2Int,float> sideStreetRoofs=new();
    Vector3 awningRest;
    int roofDropIndex;
    static AudioClip RainClip(string name)=>Resources.Load<AudioClip>("Night 4/Audio/"+name);
    AudioClip Drip=>RainClip("Rain Drain")??RainClip("Rain Metal");
    AudioClip Metal=>Resources.Load<AudioClip>("Audio/Alley/Passage Metal 2")??media?.impact;
    AudioClip ElectricalBuzz=>Resources.Load<AudioClip>("Audio/Alley/Vending Compressor")??Metal;

    void BindStormAlley()
    {
        score.BindAlley(FindFirstObjectByType<AlleySoundscape>());
        var sceneObjects=SceneComponents<Transform>();
        rainLamps=SceneComponents<AlleyAtmosphere>().FirstOrDefault()?.streetLights??Array.Empty<AlleyAtmosphere.Fixture>();
        vending=sceneObjects.Where(item=>item.name=="Vending Machine").OrderBy(item=>Mathf.Abs(item.position.z-12.50f)).FirstOrDefault();
        awning=sceneObjects.FirstOrDefault(item=>item.name=="Deep Metal Awning"&&item.parent!=null&&item.parent.name=="Minato Sushi");
        if(vending!=null)
        {
            machinePosition=vending.position;machineRotation=vending.rotation;
            machineBoxes=vending.GetComponentsInChildren<BoxCollider>();
            var street=Surface(machinePosition+Vector3.left*.76f,.55f);
            machineHinge=new Vector3(machinePosition.x-.38f,street.y,machinePosition.z);
            undo.Add(()=>
            {
                if(vending!=null)vending.SetPositionAndRotation(machinePosition,machineRotation);
                foreach(var box in machineBoxes)if(box!=null)box.enabled=true;
            });
        }
        wetDeparture=story.CurrentId=="leave"||story.CurrentId=="home"||Has("yuri.missing");
        float fog=RenderSettings.fogDensity;
        Material sky=RenderSettings.skybox;
        if(sky!=null)
        {
            var stormSky=new Material(sky){name="Night IV overcast sky"};
            materials.Add(stormSky);
            stormSky.SetFloat("_CloudCover",1);
            stormSky.SetFloat("_StarVisibility",0);
            stormSky.SetFloat("_HorizonHaze",.69f);
            RenderSettings.skybox=stormSky;
        }
        RenderSettings.fogDensity=Mathf.Max(fog,.017f);
        undo.Add(()=>{if(gameObject.scene==SceneManagerActive()){RenderSettings.fogDensity=fog;RenderSettings.skybox=sky;}});
        foreach(var renderer in SceneComponents<Renderer>())
        {
            if(renderer.sharedMaterial==null||!renderer.sharedMaterial.HasProperty("_Smoothness"))continue;
            var name=renderer.sharedMaterial.name.ToLowerInvariant();
            if(!name.Contains("pavement")&&!name.Contains("asphalt")&&!name.Contains("concrete")&&!name.Contains("shutter"))continue;
            var original=new MaterialPropertyBlock();
            renderer.GetPropertyBlock(original);
            var wet=new MaterialPropertyBlock();
            renderer.GetPropertyBlock(wet);
            wet.SetFloat("_Smoothness",name.Contains("asphalt")?.83f:.57f);
            renderer.SetPropertyBlock(wet);
            undo.Add(()=>{if(renderer!=null)renderer.SetPropertyBlock(original);});
        }
        for(int i=0;i<5;i++)
        {
            var point=i==2?PuddlePoint:new Vector3(i%2==0?.69f:-1.16f,.015f,5+i*7.05f);
            GroundWater("Pooled stormwater",point,new Vector2(i==2?1.2f:.56f,i==2?1.75f:.82f),i*35);
        }
        SetupRainParticles();
        MapExposedStreet();
        AddWindowRunoff();
        nextThunder=Time.time+19;
        rainBed=Sound("Rain across wet pavement",Vector3.zero,RainClip("Rain Pavement"),wetDeparture?.37f:.57f,38,true,0,background:true);
        awningRain=Sound("Rain striking the sushi awning",AwningPosition,RainClip("Rain Metal"),.47f,10,true,background:true);
        drain=Sound("Runoff in the gutter",new Vector3(1.71f,.12f,15.7f),Drip,.36f,9,true,background:true);
        windowRain=Sound("Rain against the storefront glass",new Vector3(-2.37f,1.2f,22),RainClip("Rain Interior"),.38f,8,true,background:true);
        stormWind=Sound("Storm wind between buildings",new Vector3(.21f,2.4f,22.1f),
            Resources.Load<AudioClip>("Audio/Alley/Wind Between Walls"),.43f,29,true,background:true);
        if(awning!=null){awningRest=awning.localEulerAngles;undo.Add(()=>{if(awning!=null)awning.localEulerAngles=awningRest;});}
        lightning=MakeLight("Storm lightning",new Vector3(2,5.8f,23),new Color(.70f,.79f,1),0,20);
        if(vending!=null&&(Has("vending.damaged")||wetDeparture))
        {
            TipMachine(1);
            KillMachineLight();
            SettleMachineCollision();
        }
    }

    static UnityEngine.SceneManagement.Scene SceneManagerActive()=>UnityEngine.SceneManagement.SceneManager.GetActiveScene();

    void BindInteriorRain()
    {
        rainBed=Sound("Rain through the apartment walls",Vector3.zero,RainClip("Rain Interior")??RainClip("Rain Pavement"),.22f,25,true,0,background:true);
        if(rainBed!=null){var muffled=rainBed.gameObject.AddComponent<AudioLowPassFilter>();muffled.cutoffFrequency=850;}
        windowRain=Sound("Rain at the lobby window",new Vector3(.56f,1.8f,.31f),RainClip("Rain Interior"),.30f,12,true,background:true);
        if(windowRain!=null)windowRain.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency=1450;
        Sound("Leak at the office entrance",OfficeLeak+Vector3.up*2.25f,Drip,.17f,4,true,background:true);
        GroundWater("Ceiling leak puddle",OfficeLeak,new Vector2(.63f,.48f),18);
        GroundWater("Stairwell seepage",CorridorLeak,new Vector2(.41f,.55f),-28);
        SetupRainParticles();
    }

    void MapExposedStreet()
    {
        for(int x=0;x<roofHeights.GetLength(0);x++)
        for(int z=0;z<roofHeights.GetLength(1);z++)
        {
            var sample=new Vector3(-2.25f+x*.50f,8,z*.50f);
            if(Physics.Raycast(sample,Vector3.down,out var roof,8.6f,~0,QueryTriggerInteraction.Ignore))
                roofHeights[x,z]=Mathf.Max(0,roof.point.y);
        }
    }

    void AddWindowRunoff()
    {
        var glass=SceneComponents<MeshRenderer>().Where(renderer=>renderer.enabled&&
            renderer.name.IndexOf("Glass",StringComparison.OrdinalIgnoreCase)>=0&&renderer.bounds.size.y>.40f&&
            renderer.bounds.center.y is >.65f and <3.2f&&Mathf.Abs(renderer.bounds.center.x)<5.2f)
            .OrderBy(renderer=>renderer.bounds.center.z).Take(12);
        var water=MaterialOf(new Color(.15f,.18f,.21f),.96f,.16f);
        foreach(var window in glass)
        {
            Bounds b=window.bounds;
            bool side=b.size.x<b.size.z;
            Vector3 streetNormal=side?Vector3.left*Mathf.Sign(b.center.x):Vector3.back;
            Vector3 along=side?Vector3.forward:Vector3.right;
            Vector3 face=b.center+streetNormal*((side?b.extents.x:b.extents.z)+.004f);
            for(int i=1;i<=4;i++)
            {
                float length=b.size.y*(.17f+.10f*(i%3));
                var run=Solid("Rain streak on glass",face+along*((i-2.5f)*(side?b.size.z:b.size.x)*.15f)+
                    Vector3.up*((i%2-.5f)*b.size.y*.44f),
                    new Vector3(side?.002f:.007f,length,side?.007f:.002f),water);
                run.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
            }
        }
    }

    void TickWeather()
    {
        if(alley)
        {
            if(wetDeparture&&!Has("vending.damaged")&&vending!=null)Mark("vending.damaged");
            if(Time.time>=nextThunder&&sequence==null&&story.CurrentId is "arrival" or "home")
            {
                nextThunder=Time.time+UnityEngine.Random.Range(20,34);
                StartCoroutine(BackgroundThunder());
            }
            if(puddlePhoto!=null&&Time.time>=puddleUntil)Destroy(puddlePhoto);
        }
        if(Time.time<nextWeatherSample)return;
        nextWeatherSample=Time.time+(alley?.040f:.12f);
        if(alley)
        {
            for(int i=0;i<(wetDeparture?44:62);i++)
            {
                float x=Mathf.Abs(Feet.x)<2.6f&&Feet.z<32
                    ? UnityEngine.Random.Range(-2.24f,2.24f)
                    : Feet.x+UnityEngine.Random.Range(-6.1f,6.1f);
                float z=Feet.z+UnityEngine.Random.Range(-10,15);
                if(z< -4||z>88||Mathf.Abs(x+1.80f)<.65f&&Mathf.Abs(z-AwningPosition.z)<1.52f)continue;
                var at=new Vector3(x,UnityEngine.Random.Range(3.8f,6.0f),z);
                float roof=RoofHeight(x,z);
                if(at.y<roof+.08f)continue;
                float speed=UnityEngine.Random.Range(7.8f,11.8f);
                var tint=RainTint(new Vector3(x,2f,z));
                Drop(rain,at,new Vector3(UnityEngine.Random.Range(.20f,.68f),-speed,.24f),
                    UnityEngine.Random.Range(.008f,.018f),(at.y-roof)/speed,tint);
            }
            for(int i=0;i<8;i++)
            {
                var point=Feet+new Vector3(UnityEngine.Random.Range(-2.1f,2.1f),0,UnityEngine.Random.Range(-5,8));
                if(RoofHeight(point.x,point.z)>.42f)continue;
                point=Surface(point,.55f);
                Drop(impacts,point+Vector3.up*.018f,new Vector3(.18f,.68f,.12f),.019f,.15f,RainTint(point));
            }
            var awningEdge=new Vector3(-1.80f,3.01f,4.11f+(roofDropIndex++%13)*.173f);
            Drop(rain,awningEdge,new Vector3(.10f,-4.8f,0),.016f,.62f,new Color(.91f,.83f,.70f,.50f));
            Drop(rain,new Vector3(1.82f,.06f,15.4f+UnityEngine.Random.value*.18f),new Vector3(0,-.01f,1.15f),.014f,.48f);
            if(awning!=null&&EventId!="N4-04")
                awning.localEulerAngles=awningRest+Vector3.right*(Mathf.PerlinNoise(Time.time*.86f,4.1f)-.5f)*.27f;
            if(Near(PuddlePoint,9)&&Time.time>=nextRipple)
            {
                nextRipple=Time.time+.14f;
                var at=PuddlePoint+new Vector3(UnityEngine.Random.Range(-.45f,.45f),0,UnityEngine.Random.Range(-.60f,.60f));
                StartCoroutine(Ripple(Surface(at,.42f)+Vector3.up*.012f));
            }
            if(rainBed!=null)rainBed.volume=Mathf.Lerp(rainBed.volume,
                (Feet.x< -1.29f&&Mathf.Abs(Feet.z-AwningPosition.z)<1.7f?.28f:wetDeparture?.38f:.57f)*score.AmbientGain,.16f);
            if(awningRain!=null)awningRain.volume=.47f*score.AmbientGain;
            if(drain!=null)drain.volume=.36f*score.AmbientGain;
            if(windowRain!=null)windowRain.volume=.38f*score.AmbientGain;
            if(stormWind!=null)stormWind.volume=.43f*score.AmbientGain;
        }
        else
        {
            if(rainBed!=null)rainBed.volume=Mathf.Lerp(rainBed.volume,(rainQuiet?.067f:.22f)*score.AmbientGain,.22f);
            if(windowRain!=null)windowRain.volume=(rainQuiet?.105f:.30f)*score.AmbientGain;
            if(Time.frameCount%3==0)
            {
                if(Near(OfficeLeak,7))LeakDrop(OfficeLeak);
                if(Near(CorridorLeak,5))LeakDrop(CorridorLeak);
            }
        }
    }

    Color RainTint(Vector3 point)
    {
        var tile=new Vector2Int(Mathf.RoundToInt(point.x),Mathf.RoundToInt(point.z));
        if(!rainLightSamples.TryGetValue(tile,out float light))
        {
            light=.11f;
            foreach(var fixture in rainLamps)
            {
                if(fixture.light==null||!fixture.light.enabled)continue;
                float distance=(new Vector3(tile.x,1.65f,tile.y)-fixture.light.transform.position).sqrMagnitude;
                light=Mathf.Max(light,.56f*Mathf.Clamp01(1-distance/29));
            }
            rainLightSamples[tile]=light;
        }
        if(lightning!=null&&lightning.intensity>2)light=Mathf.Max(light,.53f);
        return new Color(.87f,.86f,.82f,light*UnityEngine.Random.Range(.58f,1.06f));
    }

    float RoofHeight(float x,float z)
    {
        if(x is >=-2.25f and <=2.25f&&z is >=0 and <=37.5f)
            return roofHeights[Mathf.RoundToInt((x+2.25f)*2),Mathf.RoundToInt(z*2)];
        var tile=new Vector2Int(Mathf.RoundToInt(x),Mathf.RoundToInt(z));
        if(sideStreetRoofs.TryGetValue(tile,out float height))return height;
        var position=new Vector3(tile.x,15,tile.y);
        height=Physics.Raycast(position,Vector3.down,out var roof,16,~0,QueryTriggerInteraction.Ignore)?Mathf.Max(0,roof.point.y):0;
        sideStreetRoofs[tile]=height;
        return height;
    }

    void LeakDrop(Vector3 at)
    {
        var contact=Surface(at+new Vector3(UnityEngine.Random.Range(-.022f,.022f),0,UnityEngine.Random.Range(-.022f,.022f)),.28f);
        Drop(rain,contact+Vector3.up*2.45f,Vector3.down*4.4f,.009f,.56f);
        StartCoroutine(LeakSplash(contact));
    }

    IEnumerator LeakSplash(Vector3 contact)
    {
        yield return new WaitForSeconds(.55f);
        Drop(impacts,contact+Vector3.up*.012f,Vector3.up*.36f,.010f,.13f);
    }

    void TickStormAlley()
    {
        if(story.CurrentId!="arrival"||wetDeparture)return;
        if(!Has("puddle.armed")&&Near(PuddlePoint,3f))ArmPuddle();
        float machineAhead=machinePosition.z-Feet.z;
        if(vending!=null&&!Has("vending.damaged")&&machineAhead>.9f&&machineAhead<8f&&
            Mathf.Abs(Feet.x)<2.4f&&Idle&&sequence==null&&!story.RuleEncounterActive)
        {
            StartEvent("N4-05",VendingCollapse());
            return;
        }
        if(!Ready)return;
        if(!Has("awning.done")&&Mathf.Abs(Feet.z-AwningPosition.z)<1.15f&&Feet.x< -1.04f)
            StartEvent("N4-04",AwningSteps());
        else if(!Has("lightning.done")&&Near(PassageView,2.25f)&&Vector3.Angle(Eyes.forward,LightningFigure+Vector3.up*.9f-Eyes.position)<58)
            StartEvent("N4-02",LightningSilhouette());
    }

    IEnumerator BackgroundThunder()
    {
        if(lightning==null)yield break;
        lightning.transform.position=new Vector3(6,9,Feet.z+14);
        yield return Flash(.74f);
        yield return new WaitForSeconds(1.4f);
        Sound("Distant rolling thunder",lightning.transform.position,RainClip("Thunder Strike")??RainClip("Thunder"),.31f,42,background:true);
    }

    IEnumerator LightningSilhouette()
    {
        Mark("lightning.done");
        Stage="The passage is empty";
        yield return new WaitForSeconds(.44f);
        var figure=SpawnPartialFigure(LightningFigure,Vector3.right,HasshakuPlacement.OutdoorHeight,null,true);
        lightning.transform.position=new Vector3(1.8f,4.7f,24.85f);
        Stage="Lightning in the side passage";
        BeginScore(.49f);
        yield return Flash(15);
        if(figure!=null)Destroy(figure);
        score.Reveal(.84f);
        Sound("Nearby thunder strike",LightningFigure+Vector3.up*4,RainClip("Thunder Strike")??RainClip("Thunder"),.88f,32);
        yield return new WaitForSeconds(.62f);
        score.Release();
    }

    IEnumerator Flash(float power)
    {
        if(lightning==null)yield break;
        lightning.intensity=power;
        yield return new WaitForSeconds(.075f);
        lightning.intensity=power*.07f;
        yield return new WaitForSeconds(.069f);
        lightning.intensity=power*.74f;
        yield return new WaitForSeconds(.13f);
        lightning.intensity=0;
    }

    void ArmPuddle()
    {
        var at=Surface(PuddlePoint,.7f)+Vector3.up*.014f;
        puddlePhoto=CapturedAlleyShadow.Place(transform,at,Vector3.forward,
            PhoneCameraSubject.Appearance.LiveAndPhoto,new Vector3(.70f,1,.50f),true)?.gameObject;
        if(puddlePhoto==null)return;
        puddlePhoto.GetComponent<PhoneCameraSubject>().Photographed+=()=>Mark("puddle.captured");
        puddleUntil=Time.time+48;
        Mark("puddle.armed");
    }

    IEnumerator AwningSteps()
    {
        Mark("awning.done");
        Stage="Footsteps cross the roof";
        Quaternion resting=awning!=null?awning.localRotation:Quaternion.identity;
        undo.Add(()=>{if(awning!=null)awning.localRotation=resting;});
        for(int step=0;step<5;step++)
        {
            var at=AwningPosition+new Vector3(.44f,.12f,-1.4f+step*.58f);
            Footstep(at,step,.86f);
            for(int i=0;i<14;i++)
                Drop(rain,at+new Vector3(.36f,0,UnityEngine.Random.Range(-.45f,.45f)),new Vector3(.18f,-6.5f,.2f),.016f,.49f);
            for(float t=0;t<.36f;t+=Time.deltaTime)
            {
                if(awning!=null)awning.localRotation=resting*Quaternion.Euler(Mathf.Sin(t*72)*Mathf.Exp(-t*8)*.28f,0,0);
                yield return null;
            }
        }
        if(awning!=null)awning.localRotation=resting;
        Say("awning");
    }

    IEnumerator VendingCollapse()
    {
        if(vending==null)yield break;
        Mark("vending.started");
        Stage="The vending machine loses power";
        var lights=vending.GetComponentsInChildren<Light>();
        foreach(var light in lights)StartCoroutine(Flicker(light,1.2f,.025f));
        Sound("Vending contactor arcs",machinePosition+Vector3.up*1.04f,ElectricalBuzz,.58f,12);
        for(float t=0;t<.9f;t+=Time.deltaTime)
        {
            vending.position=machinePosition+Vector3.forward*(Mathf.Sin(t*68)*t*.012f);
            yield return null;
        }
        vending.position=machinePosition;
        for(float wait=0;InMachineFallPath()&&wait<7;wait+=Time.deltaTime)yield return null;
        if(InMachineFallPath())yield break;
        EmitBurst(machinePosition+Vector3.up*1.25f,true);
        BeginScore(.58f);
        foreach(var box in machineBoxes)box.enabled=false;
        for(float time=0;time<.60f;time+=Time.deltaTime)
        {
            TipMachine(Mathf.Pow(time/.60f,2.18f));
            yield return null;
        }
        TipMachine(1);
        KillMachineLight();
        if(InMachineFallPath())StartCoroutine(WaitForMachineClearance());
        else SettleMachineCollision();
        Mark("vending.damaged");
        var impact=Sound("Vending machine strikes pavement",machineHinge+Vector3.left*.8f,
            Resources.Load<AudioClip>("Audio/Vending Machine Fall"),1f,32);
        // Keep the heavy crash strong near the machine, then fade with distance.
        if(impact!=null)impact.minDistance=6f;
        score.Reveal(.8f);
        EmitBurst(machineHinge+Vector3.left*.75f,false);
        DropDrinks();
        yield return new WaitForSeconds(.73f);
        EmitBurst(machineHinge+Vector3.left*.95f,true);
        Say("vending");
        score.Release();
    }

    void TipMachine(float amount)
    {
        if(vending==null)return;
        var fall=Quaternion.AngleAxis(amount*90,Vector3.forward);
        vending.SetPositionAndRotation(machineHinge+fall*(machinePosition-machineHinge),fall*machineRotation);
    }

    bool InMachineFallPath()=>scan!=null&&Feet.x>machineHinge.x-2.24f&&Feet.x<machinePosition.x+.55f&&
        Mathf.Abs(Feet.z-machinePosition.z)<.91f&&Mathf.Abs(Feet.y-machineHinge.y)<1.2f;

    IEnumerator WaitForMachineClearance()
    {
        while(InMachineFallPath())yield return null;
        SettleMachineCollision();
    }

    void SettleMachineCollision()
    {
        if(vending==null)return;
        foreach(var box in machineBoxes)box.enabled=true;
        if(machineBoxes.Length==0)
        {
            var fallback=vending.gameObject.AddComponent<BoxCollider>();
            fallback.center=new Vector3(0,.95f,0);
            fallback.size=new Vector3(1.04f,1.9f,.73f);
            machineBoxes=new[]{fallback};
            undo.Add(()=>{if(fallback!=null)Destroy(fallback);});
        }
        Physics.SyncTransforms();
    }

    void KillMachineLight()
    {
        if(vending==null)return;
        foreach(var light in vending.GetComponentsInChildren<Light>(true))light.enabled=false;
        foreach(var renderer in vending.GetComponentsInChildren<Renderer>())
        {
            var block=new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor("_EmissionColor",Color.black);
            renderer.SetPropertyBlock(block);
        }
    }

    void DropDrinks()
    {
        Color[] labels={new(.34f,.14f,.09f),new(.19f,.34f,.14f),new(.14f,.23f,.37f),new(.38f,.35f,.16f)};
        var cap=MaterialOf(new Color(.40f,.43f,.44f),.51f,.7f);
        for(int i=0;i<labels.Length;i++)
        {
            var prop=Solid("Spilled drink can",machineHinge+Vector3.left*.90f+Vector3.up*.14f,new Vector3(.066f,.058f,.066f),
                MaterialOf(labels[i],.54f,.20f),false,PrimitiveType.Cylinder);
            foreach(var offset in new[]{-.060f,.060f})
            {
                var rim=Solid("Crimped aluminium rim",prop.transform.position+Vector3.up*offset,new Vector3(.067f,.004f,.067f),
                    cap,false,PrimitiveType.Cylinder);
                rim.transform.SetParent(prop.transform,true);
            }
            StartCoroutine(ScatterCan(prop.transform,i));
        }
    }

    IEnumerator ScatterCan(Transform can,int index)
    {
        var start=can.position+Vector3.left*.23f;
        var end=Surface(start+new Vector3(-.34f-index*.13f,0,-.86f+index*.37f),.56f)+Vector3.up*.043f;
        for(float t=0;t<1.25f;t+=Time.deltaTime)
        {
            float travel=Mathf.SmoothStep(0,1,t/1.25f);
            can.position=Vector3.Lerp(start,end,travel)+Vector3.up*Mathf.Abs(Mathf.Sin(t*10))*Mathf.Exp(-t*4)*.24f;
            can.rotation=Quaternion.Euler(83,20+index*27,t*375);
            yield return null;
        }
        can.position=end;
    }

    void SetRainQuiet(bool quiet)
    {
        rainQuiet=quiet;
    }

    AudioSource Sound(string title,Vector3 point,AudioClip audio,float volume,float range,bool loop=false,float spatial=1,bool background=false)
    {
        if(audio==null)return null;
        if(!background)PlayerFearAudio.ReactToCue(title);
        var source=Child(title,point).AddComponent<AudioSource>();
        source.playOnAwake=false;
        source.spatialBlend=spatial;
        source.rolloffMode=AudioRolloffMode.Linear;
        source.minDistance=background?.82f:Mathf.Min(2f,range*.5f);
        source.maxDistance=range;
        source.dopplerLevel=0;
        source.volume=loop||background?volume:NarrativeSfx.Level(volume);
        source.loop=loop;
        source.clip=audio;
        if(background||spatial<=0)GameOptions.Route(source,loop?"Ambient":"Effects");
        else NarrativeSfx.RouteIfSpatial(source);
        source.Play();
        if(!loop)Destroy(source.gameObject,audio.length+.12f);
        return source;
    }

    void Footstep(Vector3 point,int step,float level)
    {
        var clips=media?.figureFootsteps;
        var clip=clips!=null&&clips.Length!=0?clips[step%clips.Length]:AlleyStudy.AkiFootsteps.BootClip;
        var source=Sound("Heavy spatial footstep",point,clip,level,13);
        if(source!=null)source.pitch=.87f+(step%3)*.035f;
    }

    void BeginScore(float strength)
    {
        var cue=alley?media?.alleyAppearance:media?.officeAppearance;
        if(cue==null)return;
        score.Begin(cue);
        score.SetProximity(strength);
    }

    Light MakeLight(string name,Vector3 point,Color color,float intensity,float range)
    {
        var light=Child(name,point).AddComponent<Light>();
        light.type=LightType.Point;
        light.shadows=LightShadows.None;
        light.color=color;
        light.intensity=intensity;
        light.range=range;
        return light;
    }

    Material MaterialOf(Color color,float smoothness,float metallic=0)
    {
        var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.SetColor("_BaseColor",color);
        material.SetFloat("_Smoothness",smoothness);
        material.SetFloat("_Metallic",metallic);
        materials.Add(material);
        return material;
    }

    GameObject Solid(string name,Vector3 at,Vector3 dimensions,Material material,bool collision=false,PrimitiveType type=PrimitiveType.Cube)
    {
        var prop=GameObject.CreatePrimitive(type);
        prop.name=name;
        prop.transform.SetParent(transform,false);
        prop.transform.position=at;
        prop.transform.localScale=dimensions;
        prop.GetComponent<Renderer>().sharedMaterial=material;
        prop.GetComponent<Collider>().enabled=collision;
        return prop;
    }

    GameObject FlatOval(string name,Vector3 at,Vector2 size,Material material,float yaw=0)
    {
        var prop=Solid(name,at,new Vector3(size.x,.0019f,size.y),material,false,PrimitiveType.Sphere);
        prop.transform.rotation=Quaternion.Euler(0,yaw,0);
        prop.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
        return prop;
    }

    void GroundWater(string name,Vector3 at,Vector2 size,float yaw)
    {
        if(waterFilm==null)waterFilm=CreateWaterFilm();
        var root=Child(name,Surface(at,.30f));
        var rotation=Quaternion.Euler(0,yaw,0);
        const int samples=9;
        var vertices=new Vector3[samples*samples];
        var uv=new Vector2[vertices.Length];
        var indices=new int[(samples-1)*(samples-1)*6];
        int triangle=0;
        for(int z=0;z<samples;z++)
        for(int x=0;x<samples;x++)
        {
            int index=z*samples+x;
            var coordinate=new Vector2(x/(float)(samples-1),z/(float)(samples-1));
            var sample=root.transform.position+rotation*new Vector3((coordinate.x-.5f)*size.x,0,(coordinate.y-.5f)*size.y);
            var contact=Surface(sample,.10f);
            if(Mathf.Abs(contact.y-root.transform.position.y)>.055f)contact.y=root.transform.position.y;
            vertices[index]=contact-root.transform.position+Vector3.up*.004f;
            uv[index]=coordinate;
            if(x==samples-1||z==samples-1)continue;
            indices[triangle++]=index;
            indices[triangle++]=index+samples;
            indices[triangle++]=index+1;
            indices[triangle++]=index+1;
            indices[triangle++]=index+samples;
            indices[triangle++]=index+samples+1;
        }
        var mesh=new Mesh{name="Ground-conforming water film",vertices=vertices,uv=uv,triangles=indices};
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        root.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=root.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=waterFilm;
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        undo.Add(()=>Destroy(mesh));
    }

    Material CreateWaterFilm()
    {
        const int size=64;
        var texture=new Texture2D(size,size,TextureFormat.RGBA32,true)
            {name="Soft stormwater edge",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        var pixels=new Color32[size*size];
        for(int y=0;y<size;y++)
        for(int x=0;x<size;x++)
        {
            float u=x/(float)(size-1),v=y/(float)(size-1);
            float contour=new Vector2((u-.5f)*2,(v-.5f)*2).magnitude+
                (Mathf.PerlinNoise(7*u,7*v)-.5f)*.36f+(Mathf.PerlinNoise(17*u,17*v)-.5f)*.10f;
            float opacity=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f,.98f,contour));
            pixels[y*size+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(opacity*220));
        }
        texture.SetPixels32(pixels);
        texture.Apply(true,true);
        undo.Add(()=>Destroy(texture));
        var material=MaterialOf(new Color(.16f,.16f,.15f,.46f),.96f);
        material.SetTexture("_BaseMap",texture);
        material.SetFloat("_Surface",1);
        material.SetFloat("_Blend",1);
        material.SetFloat("_ZWrite",0);
        material.SetInt("_SrcBlend",(int)BlendMode.One);
        material.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
        material.SetOverrideTag("RenderType","Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        material.renderQueue=(int)RenderQueue.Transparent-8;
        return material;
    }

    Vector3 Surface(Vector3 point,float maxHeight)
    {
        if(Physics.Raycast(point+Vector3.up*maxHeight,Vector3.down,out var hit,maxHeight*2.7f,~PhoneCameraSubject.Mask,QueryTriggerInteraction.Ignore))
            return hit.point;
        return point;
    }

    IEnumerator Flicker(Light lamp,float seconds,float dimmest)
    {
        if(lamp==null)yield break;
        float baseline=lamp.intensity;
        undo.Add(()=>{if(lamp!=null)lamp.intensity=baseline;});
        for(float t=0;t<seconds;t+=Time.deltaTime)
        {
            lamp.intensity=baseline*Mathf.Lerp(dimmest,1,Mathf.PerlinNoise(t*77.5f,.2f));
            yield return null;
        }
        lamp.intensity=baseline;
    }

    void SetupRainParticles()
    {
        rainMaterial=ParticleMaterial(false);
        splashMaterial=ParticleMaterial(true);
        rain=Particles("World rain",rainMaterial,1350,true);
        impacts=Particles("Water impacts",splashMaterial,250,false);
    }

    Material ParticleMaterial(bool round)
    {
        var material=new Material(Resources.Load<Shader>("Narrative/Storm Droplet"));
        material.SetFloat("_Shape",round?1:0);
        materials.Add(material);
        return material;
    }

    ParticleSystem Particles(string label,Material material,int limit,bool stretch)
    {
        var ps=Child(label,Vector3.zero).AddComponent<ParticleSystem>();
        ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=ps.main;
        main.simulationSpace=ParticleSystemSimulationSpace.World;
        main.maxParticles=limit;
        main.playOnAwake=false;
        main.gravityModifier=stretch?0:.45f;
        main.startColor=Color.white;
        var emission=ps.emission;emission.enabled=false;
        var shape=ps.shape;shape.enabled=false;
        var renderer=ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial=material;
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        renderer.renderMode=stretch?ParticleSystemRenderMode.Stretch:ParticleSystemRenderMode.Billboard;
        renderer.lengthScale=4.1f;
        renderer.velocityScale=.0045f;
        renderer.maxParticleSize=.030f;
        renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>{ParticleSystemVertexStream.Position,
            ParticleSystemVertexStream.Color,ParticleSystemVertexStream.UV});
        ps.Play();
        return ps;
    }

    static void Drop(ParticleSystem system,Vector3 position,Vector3 velocity,float size,float life,Color? color=null)
    {
        if(system==null)return;
        system.Emit(new ParticleSystem.EmitParams{position=position,velocity=velocity,startSize=size,startLifetime=life,
            startColor=color??Color.white},1);
    }

    void EmitBurst(Vector3 at,bool sparks)
    {
        for(int i=0;i<(sparks?28:32);i++)
        {
            var direction=UnityEngine.Random.insideUnitSphere;
            direction.y=Mathf.Abs(direction.y)*1.2f;
            Drop(impacts,at,direction*(sparks?3.5f:1.9f),sparks?.038f:.025f,sparks?.27f:.24f,
                sparks?new Color(1,.61f,.16f):Color.white);
        }
        if(sparks)
        {
            var flash=MakeLight("Electrical spark",at,new Color(1,.49f,.12f),4.0f,2.6f);
            Destroy(flash.gameObject,.10f);
        }
    }

    IEnumerator Ripple(Vector3 point)
    {
        if(wetTrack==null)wetTrack=MaterialOf(new Color(.19f,.23f,.25f),.93f,.24f);
        var ripple=FlatOval("Water ripple",point,new Vector2(.020f,.020f),wetTrack);
        for(float t=0;t<.32f;t+=Time.deltaTime)
        {
            float size=Mathf.Lerp(.018f,.114f,t/.32f);
            ripple.transform.localScale=new Vector3(size,.0015f,size*.9f);
            yield return null;
        }
        Destroy(ripple);
    }

    GameObject MakeTracks(Vector3 from,Vector3 to,bool cameraOnly,GameObject group=null,int count=7)
    {
        var owner=group!=null?group:Child("Wet upward bootprints",from);
        if(group==null&&cameraOnly)owner.SetActive(false);
        if(wetTrack==null)wetTrack=MaterialOf(new Color(.17f,.23f,.26f),.96f,.16f);
        var forward=Vector3.ProjectOnPlane(to-from,Vector3.up).normalized;
        if(forward.sqrMagnitude<.1f)forward=Vector3.forward;
        var side=Vector3.Cross(Vector3.up,forward);
        float yaw=Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg;
        for(int i=0;i<count;i++)
        {
            var step=Vector3.Lerp(from,to,count>1?(float)i/(count-1):0)+side*(i%2==0?.093f:-.092f);
            step=Surface(step,.38f)+Vector3.up*.007f;
            var toe=FlatOval("Wet boot sole",step+forward*.058f,new Vector2(.096f,.145f),wetTrack,yaw);
            var heel=FlatOval("Wet boot heel",step-forward*.079f,new Vector2(.074f,.077f),wetTrack,yaw);
            toe.transform.SetParent(owner.transform,true);
            heel.transform.SetParent(owner.transform,true);
        }
        if(group==null&&cameraOnly){owner.AddComponent<PhoneCameraSubject>();owner.SetActive(true);}
        return owner;
    }

    void ArmStairCamera()
    {
        if(Has("stair.camera.seen"))return;
        stairCameraPrints=MakeTracks(StairLanding+Vector3.left*.8f,StairLanding+new Vector3(-1.65f,0,.51f),true);
        var shadow=CapturedAlleyShadow.Place(stairCameraPrints.transform,StairLanding+new Vector3(-1.19f,.011f,.20f),
            Vector3.left,PhoneCameraSubject.Appearance.LiveAndPhoto,new Vector3(.52f,1,.52f));
        stairCameraUntil=Time.time+51;
        stairCameraPrints.GetComponent<PhoneCameraSubject>().Photographed+=()=>Mark("stair.camera.captured");
        Mark("stair.camera.seen");
    }

    GameObject SpawnPartialFigure(Vector3 at,Vector3 direction,float height,Camera viewer=null,bool showOnlyClothing=false,bool bend=false)
    {
        if(media?.figure==null)return null;
        var owner=Child("Hasshaku-sama · obscured appearance",at);
        owner.SetActive(false);
        var figure=Instantiate(media.figure,owner.transform,false);
        figure.transform.rotation=Quaternion.LookRotation(direction);
        var placement=HasshakuPlacement.Fit(figure,height);
        var rendererSet=figure.GetComponentsInChildren<Renderer>(true);
        if(showOnlyClothing)
        {
            bool IsClothing(Renderer renderer)=>renderer.name.IndexOf("dress",StringComparison.OrdinalIgnoreCase)>=0||
                renderer.name.IndexOf("skirt",StringComparison.OrdinalIgnoreCase)>=0||
                renderer.name.IndexOf("hat",StringComparison.OrdinalIgnoreCase)>=0||
                renderer.name.StartsWith("Hair",StringComparison.OrdinalIgnoreCase);
            if(rendererSet.Any(IsClothing))
                foreach(var renderer in rendererSet)renderer.enabled=IsClothing(renderer);
        }
        DisableCollisions(figure);
        if(viewer!=null)
        {
            var subject=owner.AddComponent<PhoneCameraSubject>();
            subject.appearance=PhoneCameraSubject.Appearance.PhotographOnly;
            subject.additionalViewers=new[]{viewer};
        }
        owner.SetActive(true);
        foreach(var animator in figure.GetComponentsInChildren<Animator>())
        {
            if(bend&&animator.HasState(0,Animator.StringToHash("Base Layer.BendDown")))
            {
                animator.applyRootMotion=false;
                animator.Play("Base Layer.BendDown",0,.86f);
                animator.Update(0);
                animator.keepAnimatorStateOnDisable=true;
            }
            animator.enabled=false;
        }
        placement.Place(at,alley);
        return owner;
    }
}
