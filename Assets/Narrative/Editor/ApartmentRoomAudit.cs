using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

internal static class ApartmentRoomAudit
{
    const string InspectionPrefix = "inspect.door.";
    static readonly Regex RoomMention = new Regex(@"\b(?:room|door)\s+([2-6]\d{2})\b", RegexOptions.IgnoreCase);

    internal static Transform FindDoor(Transform apartment, string room)
    {
        var corridor = apartment.Find("Floor " + room[0] + "/Residential Corridor");
        Require(corridor != null, "Missing corridor for room " + room);
        var matches = corridor.Cast<Transform>()
            .Where(door => door.name == "Apartment Door" && ReadDoorNumber(door) == room).ToArray();
        Require(matches.Length == 1, $"Expected one door marked {room}, found {matches.Length}.");
        return matches[0];
    }

    static string ReadDoorNumber(Transform door)
    {
        var labels = door.GetComponentsInChildren<TextMesh>(true).Select(label => label.text.Trim())
            .Where(text => Regex.IsMatch(text, @"^\d{3}$")).Distinct().ToArray();
        var paint = door.GetComponentsInChildren<Renderer>(true)
            .FirstOrDefault(renderer => renderer.name == "Painted Number");
        string paintedNumber = paint?.sharedMaterial?.mainTexture?.name;
        Require(labels.Length <= 1 && (paint == null || Regex.IsMatch(paintedNumber ?? "", @"^\d{3}$")),
            "Unreadable or conflicting numbers at door " + door.position);
        string textNumber = labels.SingleOrDefault();
        Require(paintedNumber == null || textNumber == null || paintedNumber == textNumber,
            $"Door at {door.position} has plate {textNumber} and painted number {paintedNumber}.");
        return paintedNumber ?? textNumber;
    }

    [MenuItem("Horror Game/Narrative/Validate Room Numbers")]
    internal static void ValidateOpenApartment()
    {
        var apartment = GameObject.Find("Apartment");
        Require(apartment != null, "Open the Apartment scene before validating room numbers.");
        Debug.Log(Validate(apartment.transform));
    }

    internal static string Validate(Transform apartment)
    {
        var directory = AssetDatabase.LoadAssetAtPath<BuildingDirectory>("Assets/Building/Apartments.asset");
        Require(directory != null, "Missing apartment directory asset.");
        var doors = directory.units.ToDictionary(unit => unit.number, unit => FindDoor(apartment, unit.number));
        var sceneDoors = apartment.GetComponentsInChildren<Transform>(true)
            .Where(door => door.name == "Apartment Door" && door.parent.name == "Residential Corridor").ToArray();
        Require(sceneDoors.Length == doors.Count, "The directory and corridor door counts differ.");
        foreach (var unit in directory.units)
            Require(doors[unit.number].parent.parent.name == "Floor " + unit.floor,
                "Directory floor does not match the door for room " + unit.number);

        var keys = apartment.GetComponentsInChildren<KeyPickup>(true);
        var interiors = apartment.GetComponentsInChildren<Transform>(true)
            .Where(room => Regex.IsMatch(room.name, @"^Room [2-6]\d{2}$")).ToArray();
        foreach (var room in interiors) ValidateInterior(room, doors, keys);
        foreach (var roomLock in apartment.GetComponentsInChildren<RoomAccessLock>(true))
            Require(doors.TryGetValue(roomLock.roomNumber, out var door) && door == roomLock.transform &&
                interiors.Any(room => room.name == "Room " + roomLock.roomNumber),
                $"Room {roomLock.roomNumber} has a lock on the wrong door or no matching interior.");

        var hooks = apartment.GetComponentsInChildren<NarrativeInteractable>(true)
            .Where(hook => hook.enabled && hook.signal != null && hook.signal.StartsWith(InspectionPrefix, StringComparison.Ordinal))
            .ToDictionary(hook => hook.signal);
        foreach (var hook in hooks.Values)
        {
            string room = hook.signal.Substring(InspectionPrefix.Length);
            Require(doors.TryGetValue(room, out var door) && hook.transform.IsChildOf(door),
                $"{hook.signal} is attached to the wrong door at {hook.transform.position}.");
        }
        var nights = AssetDatabase.FindAssets("t:NightDefinition")
            .Select(id => AssetDatabase.LoadAssetAtPath<NightDefinition>(AssetDatabase.GUIDToAssetPath(id)));
        foreach (var night in nights)
        {
            foreach (var beat in night.beats ?? Array.Empty<NarrativeBeat>())
                ValidateReferences(beat.id, beat.objective + " " + beat.guidance, beat.conditions, doors, hooks, keys);
            foreach (var job in night.management?.assignments ?? Array.Empty<PhoneManagementData.Assignment>())
                ValidateReferences(job.id, job.title + " " + job.location + " " + job.description,
                    job.requirements?.Select(check => check.interaction), doors, hooks, keys);
        }

        return $"Verified {doors.Count} corridor doors, {interiors.Length} interiors and their keys, and room references in the authored nights.";
    }

    static void ValidateInterior(Transform room, Dictionary<string, Transform> doors, KeyPickup[] keys)
    {
        string number = room.name.Substring("Room ".Length);
        Require(doors.TryGetValue(number, out var door) && room.parent == door.parent.parent,
            $"{room.name} is on the wrong floor or has no matching door.");
        var floor = room.Find("Room Floor")?.GetComponent<Renderer>();
        Require(floor != null, room.name + " is missing its floor mesh.");
        var bounds = floor.bounds;
        Require(Vector3.Dot(door.forward, bounds.center - door.position) > 0 &&
            Mathf.Abs(bounds.max.y - door.position.y) < .15f &&
            door.position.z >= bounds.min.z && door.position.z <= bounds.max.z,
            $"{room.name} is not behind the door marked {number}.");

        var roomLock = door.GetComponent<RoomAccessLock>();
        Require(roomLock != null && roomLock.roomNumber == number && roomLock.requiredKeyId == room.name &&
            roomLock.entrance != null && roomLock.entrance.transform.IsChildOf(door) &&
            roomLock.entrance.requiredKeyId == room.name &&
            (roomLock.gate == null || roomLock.gate.transform.IsChildOf(door) && roomLock.gate.requiredKeyId == room.name) &&
            door.GetComponentsInChildren<RoomDoorHandle>(true).All(handle => handle.roomLock == roomLock),
            $"{room.name} has a door, gate or handle wired to the wrong lock.");
        var key = keys.SingleOrDefault(candidate => candidate.keyId == room.name);
        var tag = key?.GetComponentsInChildren<Renderer>(true).FirstOrDefault(renderer => renderer.name == "Worn Room Tag");
        Require(key != null && key.label.StartsWith(number + " ", StringComparison.Ordinal) &&
            tag?.sharedMaterial?.mainTexture?.name == $"Mailbox {number} Paper",
            $"{room.name} is missing its matching labeled key.");
    }

    static void ValidateReferences(string id, string instructions, IEnumerable<StoryCondition> conditions,
        Dictionary<string, Transform> doors,
        Dictionary<string, NarrativeInteractable> hooks, KeyPickup[] keys)
    {
        var mentioned = RoomMention.Matches(instructions)
            .Cast<Match>().Select(match => match.Groups[1].Value).ToArray();
        foreach (string room in mentioned)
            Require(doors.ContainsKey(room), $"{id} mentions room {room}, which has no door on the corridor.");
        foreach (var condition in conditions ?? Array.Empty<StoryCondition>())
        {
            string target = condition.target ?? "";
            if (target.StartsWith(InspectionPrefix, StringComparison.Ordinal))
            {
                Require(hooks.ContainsKey(target), $"{id} has no inspection interaction for {target}.");
                string room = target.Substring(InspectionPrefix.Length);
                Require(mentioned.Length == 0 || mentioned.Contains(room),
                    $"{id} directs the player to a different room from {target}.");
            }
            if ((condition.kind == StoryEventKind.ItemCollected || condition.kind == StoryEventKind.ItemReturned) &&
                Regex.IsMatch(target, @"^Room [2-6]\d{2}$"))
                Require(keys.Any(key => key.keyId == target), $"{id} references a missing key for {target}.");
            if (condition.kind == StoryEventKind.DoorUnlocked && Regex.IsMatch(target, @"^[2-6]\d{2}$"))
                Require(doors.TryGetValue(target, out var door) && door.GetComponent<RoomAccessLock>() != null,
                    $"{id} requires unlocking room {target}, which has no functional lock.");
        }
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
