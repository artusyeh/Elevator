using System.Linq;
using UnityEngine;

internal sealed partial class NightFiveScene
{
    Material numberPaint;
    Transform doorwayHousehold;
    Vector3 doorwayHouseholdOriginal;

    void ClearDoorwayFurniture()
    {
        doorwayHousehold=FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(item=>
            item.name=="Entrance 505"&&Mathf.Abs(item.position.y-Doorway.y)<.25f);
        if(doorwayHousehold==null)return;
        doorwayHouseholdOriginal=doorwayHousehold.position;
        // Keep the stool, papers and slippers; place the small group in the vacant
        // wall bay before 503, leaving the supernatural opening and both gates clear.
        var point=doorwayHousehold.position;point.z=3.70f;doorwayHousehold.position=point;
    }

    void SwingRoomZero(Transform hinge,BoxCollider leaf,bool open)
    {
        var rotation=Quaternion.RotateTowards(hinge.localRotation,Quaternion.Euler(0,open?-89:0,0),95*Time.deltaTime);
        var world=hinge.parent.rotation*rotation;
        var centre=hinge.position+world*leaf.transform.localPosition;
        var body=player.GetComponent<CharacterController>();
        if(body!=null&&Physics.ComputePenetration(leaf,centre,world,body,body.transform.position,
            body.transform.rotation,out _,out float depth)&&depth>.005f)return;
        hinge.localRotation=rotation;
    }

    void RoomZeroNumber(Transform parent)
    {
        // Reuse the actual middle zero from 503's painted number, including its wear,
        // colour, material, dimensions and mounting height. No replacement font.
        var reference=yuriDoor!=null?yuriDoor.transform.position:Doorway;
        var source=FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(item=>
                item.name=="Painted Number"&&item.enabled&&item.sharedMaterial?.mainTexture?.name=="503")
            .OrderBy(item=>(item.transform.position-(reference+Vector3.up*1.8f)).sqrMagnitude).FirstOrDefault();
        if(source==null)
        {
            var original=yuriDoor!=null?yuriDoor.GetComponentsInChildren<TextMesh>(true)
                .FirstOrDefault(label=>label.text.Trim()=="503"):null;
            var number=original!=null?Instantiate(original,parent,false):new GameObject().AddComponent<TextMesh>();
            number.name="Painted 000 fallback";
            number.transform.SetParent(parent,false);
            number.transform.SetLocalPositionAndRotation(new Vector3(0,1.79f,-.046f),Quaternion.identity);
            number.text="000";
            number.anchor=TextAnchor.MiddleCenter;
            number.fontSize=48;
            number.characterSize=.014f;
            number.color=new Color(.71f,.66f,.54f);
            return;
        }
        numberPaint??=new Material(source.sharedMaterial);
        numberPaint.mainTextureScale=new Vector2(source.sharedMaterial.mainTextureScale.x/3,source.sharedMaterial.mainTextureScale.y);
        numberPaint.mainTextureOffset=source.sharedMaterial.mainTextureOffset+new Vector2(source.sharedMaterial.mainTextureScale.x/3,0);
        var filter=source.GetComponent<MeshFilter>();
        float width=filter.sharedMesh.bounds.size.x*source.transform.lossyScale.x;
        float height=source.bounds.center.y-reference.y;
        for(int i=0;i<3;i++)
        {
            var digit=Instantiate(source.gameObject,parent,false);
            digit.name="Painted 000 digit "+i;
            digit.transform.localPosition=new Vector3((i-1)*width/3,height,-.046f);
            var originalRotation=yuriDoor!=null?yuriDoor.transform.rotation:parent.rotation;
            digit.transform.localRotation=Quaternion.Inverse(originalRotation)*source.transform.rotation;
            var scale=source.transform.lossyScale;scale.x/=3;
            digit.transform.localScale=scale;
            digit.GetComponent<MeshRenderer>().sharedMaterial=numberPaint;
            foreach(var collider in digit.GetComponentsInChildren<Collider>())collider.enabled=false;
        }
    }

    void BindAdditionalWork()
    {
        var pumps=GameObject.Find("Twin Booster Pumps")?.transform;
        if(pumps!=null)
            Target("Inspect the B1 booster pumps",pumps.position+Vector3.up*.65f-Vector3.forward*.52f,
                ()=>story.WorkInteractionsAvailable&&Has("basement.assigned")&&!Has("basement.inspected"),()=>
                {
                    Mark("basement.inspected");
                    story.AddRecord("B1 booster pumps","Both pump housings and their pipe connections have been inspected after the storm.");
                    story.Presentation.Notify("Photograph both booster pumps, then return upstairs.");
                });
    }

    void UpdateAdditionalWork()
    {
        if(!story.WorkInteractionsAvailable)return;
        if(Has("office.protected")&&!Has("basement.assigned"))
        {
            story.Send("Supervisor","The water-pressure alarm has come back. Please borrow the Maintenance key and inspect the twin booster pumps in the B1 water-pump room. Photograph both pumps and their pipe connections before coming back upstairs.",messageId:"n5.basement.assignment");
            story.SetManagementNotice("B1 water-pressure alarm","New authorized inspection: B1 water-pump room. Borrow the Maintenance key from the office.");
            Mark("basement.assigned");
        }
        if(Has("basement.checked")&&Has("basement.inspected")&&story.Has("photo.evidence.n5.basement")&&
           Feet.y>=-.15f&&!Has("basement.returned"))
            Mark("basement.returned");
        if(Has("welfare.done")&&!Has("502.assigned"))
        {
            Mark("502.assigned");
            story.Send("Supervisor","Someone called about 502 again. It's meant to be empty, but I've unlocked it. Go in and see if anyone's left anything.",messageId:"n5.502.assignment");
        }
    }

    void ReceiveProtection()
    {
        Mark("materials.received");
        story.AddRecord("Mrs. Sato's protective materials","Mrs. Sato gave Aki salt and a paper charm for the security office entrance.");
        Mark("sato.done");
    }

    void FinishProtection()
    {
        if(!Has("salt.placed")||!Has("charm.placed")||Has("office.protected"))return;
        Mark("office.protected");
        story.PlayDialogue("n5.protected");
    }
}
