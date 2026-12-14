using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static partial class ApartmentBuilder
{
    static string[] FinalizedNightOneRegulations()=>NightRegulations.For(1)
        .SelectMany(rule=>new[]{rule.title,rule.text}).ToArray();

    [MenuItem("Horror Game/Narrative/Refresh Revised Regulations")]
    public static void ApplyRevisedRuleCopy()
    {
        AuthorNightOneFinalRules();
        var second=AssetDatabase.LoadAssetAtPath<ShiftBoardContent>("Assets/Narrative/Whiteboard/Night 2 Whiteboard.asset");
        var third=AssetDatabase.LoadAssetAtPath<ShiftBoardContent>("Assets/Narrative/Whiteboard/Night 3 Whiteboard.asset");
        var fourth=AssetDatabase.LoadAssetAtPath<ShiftBoardContent>("Assets/Narrative/Whiteboard/Night 4 Whiteboard.asset");
        var altered=AssetDatabase.LoadAssetAtPath<ShiftBoardContent>(StoryResources+"Night 4 Altered Board.asset");
        AuthorNightTwoBoard(second);
        AuthorThirdNightBoard(third);
        BuildFourthNightBoards(fourth,altered);
        foreach(var board in new[]{second,third,fourth,altered})
        {
            EditorUtility.SetDirty(board);
            AssetDatabase.SaveAssetIfDirty(board);
        }
    }

    [MenuItem("Horror Game/Narrative/Apply Final Night 1 Rules")]
    public static void AuthorNightOneFinalRules()
    {
        string[] rules=FinalizedNightOneRegulations();
        var phone=AssetDatabase.LoadAssetAtPath<PhoneContent>("Assets/Phone/Prototype Content.asset");
        var board=AssetDatabase.LoadAssetAtPath<ShiftBoardContent>("Assets/Narrative/Whiteboard/Night 1 Whiteboard.asset");
        var document=AssetDatabase.LoadAssetAtPath<NarrativeDocument>("Assets/Narrative/Documents/Night Regulations.asset");
        var dialogue=AssetDatabase.LoadAssetAtPath<DialogueLibrary>(NightOneDialoguePath);
        int ruleCount=rules.Length/2;
        var entries=new ShiftBoardContent.Entry[ruleCount+1];
        entries[0]=new ShiftBoardContent.Entry
        {
            text="13 NOV   /   NIGHT HANDOVER",
            area=new Rect(56,30,1075,66),
            letteringSize=50,
            ink=ShiftBoardContent.Ink.Blue
        };
        for(int i=0;i<ruleCount;i++)
            entries[i+1]=new ShiftBoardContent.Entry
            {
                text=(i+1)+". "+rules[i*2+1],
                area=new Rect(55,125+i*102,1090,92),
                letteringSize=36,
                tilt=i%2==0?-.3f:.2f
            };
        board.entries=entries;
        phone.regulations=rules;
        document.body=string.Join("\n\n",Enumerable.Range(0,ruleCount).Select(i=>(i+1)+". "+rules[i*2+1]));
        if(dialogue.Find("n1.alley.cat")==null)
            dialogue.entries=dialogue.entries.Append(new DialogueEntry
            {
                id="n1.alley.cat",
                category=DialogueCategory.Reaction,
                priority=12,
                oneTime=true,
                lines=new[]{new DialogueLine{speaker="Aki",text="Shit... just a cat.",seconds=2}}
            }).ToArray();

        foreach(var asset in new UnityEngine.Object[]{phone,board,document,dialogue})
        {
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }
        ApplyNightOnePhoneRules(rules);
    }

    static void ApplyNightOnePhoneRules(string[] rules)
    {
        var root=PrefabUtility.LoadPrefabContents(PhonePath);
        try
        {
            var page=root.GetComponent<PhoneApplications>().pages.First(p=>p.page==PhoneApplications.Page.Regulations);
            var content=page.root.GetComponentInChildren<ScrollRect>(true).content;
            var titles=content.Cast<RectTransform>().Where(r=>r.name=="Rule Title").OrderByDescending(r=>r.anchoredPosition.y).ToList();
            var bodies=content.Cast<RectTransform>().Where(r=>r.name=="Rule Text").OrderByDescending(r=>r.anchoredPosition.y).ToList();
            var lines=content.Cast<RectTransform>().Where(r=>r.name=="Divider").OrderByDescending(r=>r.anchoredPosition.y).ToList();
            int count=rules.Length/2;
            void Extend(System.Collections.Generic.List<RectTransform> rows)
            {
                if(rows.Count==0)throw new InvalidOperationException("The existing Regulations page has no template rows.");
                while(rows.Count<count)
                {
                    var last=rows[rows.Count-1];
                    var next=UnityEngine.Object.Instantiate(last,content,false);
                    next.name=last.name;
                    next.anchoredPosition=last.anchoredPosition-Vector2.up*300;
                    rows.Add(next);
                }
            }
            Extend(titles);
            Extend(bodies);
            if(lines.Count>0)Extend(lines);
            for(int i=0;i<count;i++)
            {
                titles[i].GetComponent<Text>().text=(i+1).ToString("00")+"  "+rules[i*2];
                bodies[i].GetComponent<Text>().text=rules[i*2+1];
            }
            content.sizeDelta=new Vector2(content.sizeDelta.x,Mathf.Max(content.sizeDelta.y,count*300+20));
            PrefabUtility.SaveAsPrefabAsset(root,PhonePath);
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
    }
}
