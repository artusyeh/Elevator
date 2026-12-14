using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Shared by the existing chapter authoring commands and targeted asset updates.
public static class LateCampaignCorrections
{
    public static void Apply()
    {
        foreach(int number in new[]{5,6,7})
        {
            var night=AssetDatabase.LoadAssetAtPath<NightDefinition>($"Assets/Narrative/Resources/Narrative/Night {number}.asset");
            ApplyNight(night);
            EditorUtility.SetDirty(night);
            EditorUtility.SetDirty(night.management);
            EditorUtility.SetDirty(night.dialogue);
            AssetDatabase.SaveAssetIfDirty(night);
            AssetDatabase.SaveAssetIfDirty(night.management);
            AssetDatabase.SaveAssetIfDirty(night.dialogue);
        }
    }

    public static void ApplyNight(NightDefinition night)
    {
        var jobs=night.management.assignments.ToList();
        if(night.nightNumber==5)
        {
            var protection=jobs.First(job=>job.id=="n5.protection");
            protection.description="Mrs. Sato supplied salt and a paper charm. Lay the salt on the floor outside the 1F security office, then attach the paper beside its entrance. Both placements are required; photograph the completed salt line.";
            protection.checksInAnyOrder=true;
            protection.requirements=Checks("n5.salt.placed","n5.charm.placed","n5.office.protected");
            Upsert(Job("n5.basement","Inspect the B1 equipment and booster pumps","B1 · Water-pump room",
                "Borrow the Maintenance key and check the main breaker. Enter the water-pump room off the B1 service corridor, inspect the twin booster pumps, take one photo of both pumps and their connecting pipes, then return to 1F.",
                "n5.basement.assigned",new[]{"n5.basement.checked","n5.basement.inspected","photo.evidence.n5.basement",
                    "n5.basement.returned"},true));
            Upsert(Job("n5.vacant","Investigate vacant Room 502","5F · Room 502",
                "Management unlocked 502. Open the door, check what's been left inside, then come back out to the hallway.",
                "n5.502.assigned",new[]{"n5.502.payoff"}));
            Upsert(Job("n5.anomaly","Follow up on the voice","5F · Near Room 503",
                "That sounded like Yuri. It came from somewhere just past 503. I should see where it came from.",
                "n5.502.payoff",new[]{"n5.doorway.physical"},source:"Aki"));
            var room=night.dialogue.entries.First(entry=>entry.id=="n5.room");
            room.lines=new[]{new DialogueLine{speaker="From down the hall",text="Aki? Over here."},
                new DialogueLine{speaker="Aki",text="Yuri? Where are you?"}};
        }
        if(night.nightNumber==6)
        {
            jobs.First(job=>job.id=="n6.office").description="Inspect the salt and paper charms outside the security office. After checking the corridor outside 503, return inside the office and check its reception window. Photograph the salt line from the lobby side.";
            Upsert(Job("n6.404","Check on the scraping in 404","4F / Room 404",
                "The neighbor heard scraping inside 404 again. The family still hasn't come back. Find out what's making the noise.",
                "n6.window.seen",new[]{"n6.404.reveal"},true,source:"Neighbor, via day staff"));
        }
        if(night.nightNumber==7)
        {
            var surveillance=jobs.First(job=>job.id=="n7.record");
            surveillance.description="Operate a monitor at the security office desk and verify a live feed in the phone's Surveillance app. Photograph the deteriorating salt line outside the office before submitting your final report.";
            surveillance.checksInAnyOrder=true;
            surveillance.requirements=Checks("n7.desk.checked","n7.remote.checked","n7.cctv.checked");
            var emergency=night.beats.First(beat=>beat.id=="emergency");
            emergency.title=emergency.objective="Escape the building";
            emergency.guidance="Retrieve the entrance override key from the former guard's box in Room 602, return downstairs, and operate the entrance release.";
            Upsert(Job("n7.request601","Investigate the request from 601","6F · Room 601",
                "Check the unauthorized request at Room 601. Knock and listen from the corridor, then record what answers.",
                "n7.601.request",new[]{"n7.room601.voice"}));
            Upsert(Job("n7.vacant","Document vacant Room 404","4F · Room 404",
                "Borrow the 404 key from the office key board. Unlock the outer gate, enter vacant Room 404, then inspect and photograph the ceiling scratches. Return the key before submitting the report.",
                null,new[]{"n7.404.checked"}));
        }
        night.management.assignments=jobs.ToArray();
        void Upsert(PhoneManagementData.Assignment job)
        {
            int index=jobs.FindIndex(existing=>existing.id==job.id);
            if(index<0)jobs.Add(job);else jobs[index]=job;
        }
    }

    static PhoneManagementData.Assignment Job(string id,string title,string location,string description,
        string reveal,string[] signals,bool anyOrder=false,string source="Supervisor")=>new(){id=id,title=title,location=location,
        description=description,revealSignal=reveal,requiredForCloseout=true,checksInAnyOrder=anyOrder,
        status=PhoneManagementData.TaskStatus.Pending,reportSource=source,requirements=Checks(signals)};
    static WorkRequirement[] Checks(params string[] signals)=>signals.Select(signal=>new WorkRequirement{
        id=signal,interaction=new StoryCondition{kind=StoryEventKind.Signal,target=signal}}).ToArray();
}
