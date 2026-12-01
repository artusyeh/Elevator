using System;
using UnityEngine;

public sealed class OfficeRadio : MonoBehaviour
{
    [Serializable]public sealed class Station
    {
        public string label;
        public AudioClip programme;
        public float markerPosition;
    }

    public AudioSource speaker;
    public Station[] stations;
    public Transform tuningNeedle;
    public Renderer powerLamp;
    public Material standby, powered;
    public Transform volumeDial;
    public PowerCircuit officeCircuit;

    OfficeDeskState boundState;
    OfficeDeskState State => StoryDirector.Active?.state?.officeDesk;
    public int Channel => Mathf.Clamp(State?.radioChannel??0,0,stations.Length-1);
    public int Volume => Mathf.Clamp(State?.radioVolume??2,1,4);
    public bool IsOn => State?.radioOn==true;
    public string StationLabel => stations[Channel].label;

    void OnEnable()=>BuildingPower.Changed+=Apply;
    void OnDisable()=>BuildingPower.Changed-=Apply;
    void Update(){if(State!=boundState)Apply();}

    public void Operate(RadioControl.Action action)
    {
        var state=State;
        if(state==null)return;
        switch(action)
        {
            case RadioControl.Action.Power:state.radioOn=!state.radioOn;break;
            case RadioControl.Action.Tune:state.radioChannel=(Channel+1)%stations.Length;break;
            case RadioControl.Action.Volume:state.radioVolume=Volume%4+1;break;
        }
        Apply();
        StoryDirector.Active.SaveCheckpoint();
    }

    void Apply()
    {
        boundState=State;
        bool playing=IsOn&&BuildingPower.IsPowered(officeCircuit);
        speaker.volume=Volume*.155f;
        var station=stations[Channel];
        GameOptions.Route(speaker,station.label=="Light music"?"Music":"Ambient");
        if(speaker.clip!=station.programme)
        {
            speaker.Stop();
            speaker.clip=station.programme;
        }
        if(playing&&!speaker.isPlaying&&speaker.clip!=null)speaker.Play();
        if(!playing&&speaker.isPlaying)speaker.Stop();
        if(powerLamp!=null)powerLamp.sharedMaterial=playing?powered:standby;
        if(tuningNeedle!=null)
        {
            var at=tuningNeedle.localPosition;
            at.x=station.markerPosition;
            tuningNeedle.localPosition=at;
        }
        if(volumeDial!=null)volumeDial.localRotation=Quaternion.AngleAxis((Volume-2)*45,Vector3.forward);
    }
}
