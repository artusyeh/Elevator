internal static class LateNpcDialogue
{
    internal const string NakamuraWarning="Then forget the fucking money.";

    internal static readonly DialogueEntry ItoArrival=Scene("n5.ito.arrival",
        ("Ito","One delivery. Same register as before?"));

    internal static readonly DialogueEntry ItoFarewell=Scene("n5.ito.farewell",
        ("Ito","Hey, can I ask you something?"),("Aki","Sure."),
        ("Ito","Is there a Room 000 in this building?"),("Aki","No. Why?"),
        ("Ito","I keep getting orders from that room. Always around two in the morning."),
        ("Ito","I cancelled the last one, but the app said it had already been delivered."),
        ("Aki","...Delivered by who?"),("Ito","It had my name on it."),
        ("Ito","Anyway, this is my last delivery here."),
        ("Ito","Take care of yourself, Aki."),("Ito","Seriously."));

    internal static readonly DialogueEntry NakamuraFarewell=Scene("n6.nakamura.farewell",
        ("Aki","Going somewhere?"),("Mr. Nakamura","I'm moving out."),("Aki","This late?"),
        ("Mr. Nakamura","I'm not spending another night in this building."),("Aki","Did something happen?"),
        ("Mr. Nakamura","Someone knocked on my door last night."),("Mr. Nakamura","I looked through the peephole."),
        ("Mr. Nakamura","It was me."),("Mr. Nakamura","Whatever's in this building, it's learning about us."),
        ("Mr. Nakamura","You should leave too."),("Aki","I've only got one more shift after tonight."),
        ("Mr. Nakamura",NakamuraWarning));

    internal static DialogueEntry Scene(string id,params (string speaker,string line)[] lines)
    {
        var entry=new DialogueEntry{id=id,category=DialogueCategory.Narrative,priority=26,oneTime=true,
            lines=new DialogueLine[lines.Length]};
        for(int i=0;i<lines.Length;i++)
            entry.lines[i]=new DialogueLine{speaker=lines[i].speaker,text=lines[i].line,pauseAfter=.25f};
        return entry;
    }
}
