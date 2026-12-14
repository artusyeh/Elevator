using UnityEngine;

public sealed class ElevatorFloorDisplay : MonoBehaviour
{
    internal const int LowerBasementFloor=-2;
    public Renderer[] segments;
    public Renderer upArrow, downArrow;
    public Renderer basementPrefix;
    static readonly int[] masks={0,6,91,79,102,109,125};
    Vector3[] digitPositions;
    Vector3 prefixPosition;
    int shownFloor=-1,shownDirection=-99;
    public void Show(int floor,int direction)
    {
        if(shownFloor==floor&&shownDirection==direction)return;
        bool basement=floor is 0 or LowerBasementFloor;
        if(basementPrefix!=null&&shownFloor!=floor)
        {
            if(digitPositions==null)
            {
                prefixPosition=basementPrefix.transform.localPosition;
                digitPositions=new Vector3[segments.Length];
                for(int i=0;i<segments.Length;i++)
                    if(segments[i]!=null)digitPositions[i]=segments[i].transform.localPosition;
            }
            // The left strokes of 2 need room beside the B on the same display plane.
            basementPrefix.transform.localPosition=prefixPosition+Vector3.left*.012f;
            for(int i=0;i<segments.Length;i++)
                if(segments[i]!=null)segments[i].transform.localPosition=digitPositions[i]+
                    (basement?Vector3.right*.022f:Vector3.zero);
            basementPrefix.enabled=basement;
        }
        shownFloor=floor;
        shownDirection=direction;
        int mask=masks[floor==LowerBasementFloor?2:Mathf.Clamp(floor,1,6)];
        for(int i=0;i<segments.Length;i++)
            if(segments[i]!=null)segments[i].enabled=(mask&(1<<i))!=0;
        if(upArrow!=null)upArrow.enabled=direction>0;
        if(downArrow!=null)downArrow.enabled=direction<0;
    }
}
