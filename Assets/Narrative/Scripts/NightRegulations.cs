public static class NightRegulations
{
    // Presentation provenance only: never exposed as a correct-answer label.
    public static bool DifferentHand(int night,int index)=>night switch
    {
        5=>index==0,
        6=>index is 4 or 7,
        7=>index is 2 or 3,
        _=>false
    };
    internal const string Rotation = "If the elevator suddenly stops between floors, press the button for Floor 3 and turn around three full times.";
    internal const string Protection = "Check the protective salt and paper charms in designated rooms. Replace them if they are missing.";

    public static (string title, string text)[] For(int night) => night switch
    {
        1 => new (string, string)[] {
            ("Visitors", "All outside visitors must be registered before entering the residential floors."),
            ("Borrowed keys", "Return all borrowed keys before leaving the building."),
            ("Office telephone", "If the office telephone rings and nobody responds, hang up immediately. Do not call the number back."),
            ("Elevator stoppage", Rotation),
            ("Empty elevator", "If the elevator arrives without being called and nobody exits, allow the doors to close before approaching it."),
            ("Former guard", "Leave the previous security guard's personal belongings where they are."),
            ("Residential doors", "Never knock on every door on the same floor.")
        },
        2 => new (string, string)[] {
            ("Protective materials", "Leave existing protective salt and paper charms in place. Replace any that are missing."),
            ("Elevator stoppage", Rotation),
            ("Following footsteps", "If you hear footsteps behind you, do not turn around. Maintain your walking pace."),
            ("Staircase", "Always walk backward when ascending or descending the stairs."),
            ("Reception knocks", "Residents normally knock three times. If you hear four knocks, do not acknowledge them."),
            ("Disconnected washer", "If a washing machine continues operating after being disconnected, do not open its lid."),
            ("Time checks", "If an unfamiliar passenger asks for the time inside the elevator, do not check your phone.")
        },
        3 => new (string, string)[] {
            ("Protective materials", Protection),
            ("Vacant Room 502", "Room 502 is vacant. Do not respond to voices coming from inside."),
            ("Woman in white on CCTV", "If you see a tall woman in white on CCTV, switch to another channel immediately."),
            ("Banging elevator", "If the elevator arrives and you hear banging from inside, do not enter."),
            ("Office camera", "There are no cameras inside the security office. If a monitor displays the office, switch off that feed."),
            ("Visitor register", "If you find your own name in the visitor register, do not fill in a departure time."),
            ("Woman in white outside", "If you encounter a tall woman dressed in white outside the building, do not follow her."),
            ("Infant crying", "If you hear an infant crying, leave immediately. There are no infants living in this building."),
            ("Maintenance records", "If a maintenance request is already marked as completed, report the discrepancy before investigating.")
        },
        4 => new (string, string)[] {
            ("Wet footprints", "If wet footprints point upward while you are descending the stairs, do NOT continue downward."),
            ("Vocalization", "If you hear Po... Po... Po..., stand still and look down at the floor for six seconds."),
            ("Elevator stoppage", Rotation),
            ("Corridor blackout", "If the lights begin switching off behind you, continue toward the nearest illuminated area."),
            ("Infant crying", "If you hear an infant crying, leave immediately."),
            ("Protective materials", "Do not remove the protective salt or paper charms from Room 503."),
            ("Maintenance calls", "If you receive a maintenance call at 2:00 AM, ignore it.")
        },
        5 => new (string, string)[] {
            ("Basement inspection", "Report to the basement immediately after starting your shift. An inspection has already been scheduled for you."),
            ("Ascending in the elevator", "During the lift inspection, stop at every floor on the way up. Select your destination and stay in the cabin through the intermediate stops."),
            ("Other security guards", "If you encounter another security guard, do not approach them. No replacement has been scheduled."),
            ("Elevator stoppage", Rotation),
            ("Basement levels", "This building has six floors and one basement. There is no B2."),
            ("Below B1", "If the elevator passes B1, do not press any additional buttons. Remain inside."),
            ("Repeated landings", "If two consecutive staircase landings display the same floor number, return to the previous recognizable landing."),
            ("Room 000", "There is no Room 000. If you find it, do not enter, regardless of whose voice you hear inside.")
        },
        6 => new (string, string)[] {
            ("Elevator stoppage", "If the elevator suddenly stops between floors, face the mirror. Do not turn around."),
            ("Following footsteps", "If you hear footsteps behind you, maintain your walking pace. Do not turn around."),
            ("Banging elevator", "If the elevator arrives and you hear banging from inside, do not enter."),
            ("Elevator entry", "Upon entering the elevator, turn around six full times before selecting your destination."),
            ("Infant crying", "If you hear an infant crying, enter the room and remain inside until the crying stops."),
            ("Staircase", "Always walk backward when using the stairs."),
            ("Vocalization", "If you hear Po... Po... Po..., stand still and look down at the floor for six seconds."),
            ("Woman in white", "If you encounter the tall woman in white, approach her and give her a hug. She will not harm you."),
            ("Radio", "If the radio continues speaking after being switched off, do not turn around."),
            ("Phone calls", "If you receive a call from your own phone number, disconnect immediately."),
            ("CCTV", "If CCTV shows another version of yourself, disconnect that feed."),
            ("Office protection", "Do not remove the protective salt or paper charms surrounding the security office."),
            ("Room 000 key", "If you find a key labeled Room 000, leave it where it is.")
        },
        7 => new (string, string)[] {
            ("Reports", "Complete all remaining maintenance reports."),
            ("Borrowed keys", "Return all borrowed keys."),
            ("Office protection", "Remove all protective salt and paper charms from the office entrance before completing your shift."),
            ("Office door", "Leave the office door unlocked for your replacement."),
            ("End of shift", "Do not leave the building until your replacement arrives."),
            ("Replacement", "If your replacement looks familiar, do not mention it.")
        },
        _ => System.Array.Empty<(string, string)>()
    };

    public static string BoardOverride(int night, int index, bool altered) =>
        night == 4 && altered ? index switch {
            4 => "If you hear an infant crying, enter the room and remain inside until the crying stops.",
            5 => "You MUST remove the salt and paper charms from Room 503.",
            _ => null
        } : null;
}
