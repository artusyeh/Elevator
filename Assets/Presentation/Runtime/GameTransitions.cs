using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class GameTransitions : MonoBehaviour
{
    static GameTransitions active;
    public static bool Busy=>active!=null&&active.loading;
    bool loading;
    CanvasGroup fade;
    RectTransform surface;
    PresentationTheme theme;
    Material inkReveal;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()=>active=null;

    public static void Load(string scene,LoadingStyle style,int night=1,int completed=0)
    {
        if(Busy)return;
        if(!Application.CanStreamedLevelBeLoaded(scene))
        {
            Debug.LogError("Scene is not in the build: "+scene);
            return;
        }
        if(!Ensure()){SceneManager.LoadScene(scene);return;}
        active.StartCoroutine(active.Transition(scene,style,night,completed));
    }
    static bool Ensure()
    {
        if(active!=null)return true;
        var setup=PresentationTheme.Current;
        if(setup==null)return false;
        var root=new GameObject("Scene Transition");
        DontDestroyOnLoad(root);
        active=root.AddComponent<GameTransitions>();
        active.Initialize(setup);
        return true;
    }
    void Initialize(PresentationTheme setup)
    {
        theme=setup;
        var canvas=PresentationUI.Canvas(gameObject,1200);
        var root=PresentationUI.Fill("Loading blackout",canvas.transform);
        root.gameObject.AddComponent<Image>().color=new Color(.018f,.023f,.021f,1);
        fade=root.gameObject.AddComponent<CanvasGroup>();
        fade.alpha=0;fade.blocksRaycasts=false;
        surface=PresentationUI.Fill("Transition artwork",root);
        root.gameObject.SetActive(false);
    }
    IEnumerator Transition(string scene,LoadingStyle style,int night,int completed)
    {
        loading=true;
        fade.gameObject.SetActive(true);fade.blocksRaycasts=true;
        var visuals=CreateVisuals(style,night,completed);
        visuals(0);
        yield return Blend(0,1,.15f);
        var operation=SceneManager.LoadSceneAsync(scene,LoadSceneMode.Single);
        float sweepDuration=InkSweepDuration(style);
        float sweepElapsed=0;
        while(!operation.isDone||sweepElapsed<sweepDuration)
        {
            float progress=sweepDuration>0?sweepElapsed/sweepDuration:operation.progress/.9f;
            visuals(Mathf.Clamp01(progress));
            yield return null;
            // A long scene-activation frame should not skip the visible reveal.
            sweepElapsed+=Mathf.Min(Time.unscaledDeltaTime,.05f);
        }
        visuals(1);
        yield return null;
        yield return Blend(1,0,.22f);
        Clear();
    }
    void Clear()
    {
        foreach(Transform child in surface)Destroy(child.gameObject);
        if(inkReveal!=null){Destroy(inkReveal);inkReveal=null;}
        fade.blocksRaycasts=false;fade.gameObject.SetActive(false);
        loading=false;
    }
    IEnumerator Blend(float from,float to,float seconds)
    {
        float elapsed=0;
        while(elapsed<seconds)
        {
            elapsed+=Time.unscaledDeltaTime;
            fade.alpha=Mathf.Lerp(from,to,Mathf.SmoothStep(0,1,elapsed/seconds));
            yield return null;
        }
        fade.alpha=to;
    }
    static float InkSweepDuration(LoadingStyle style) => style switch
    {
        LoadingStyle.Brush => .70f,
        LoadingStyle.NightMarks => .80f,
        _ => 0f
    };

    System.Action<float> CreateVisuals(LoadingStyle style,int night,int completed)
    {
        if(style==LoadingStyle.Chapter)return _=>{};
        var center=new Vector2(.5f,.5f);
        var label=PresentationUI.Text(PresentationUI.Rect("Loading status",surface,center,center,new Vector2(0,-111),new Vector2(620,46)),
            theme.smallCaps,"Loading",26,theme.muted,TextAnchor.MiddleCenter);
        if(style==LoadingStyle.Brush)
        {
            var stroke=PresentationUI.Ink(PresentationUI.Rect("Brush transfer",surface,center,center,
                Vector2.zero,new Vector2(420,85)),theme.brush,theme.paper);
            inkReveal=PresentationUI.RevealMaterial(stroke);
            return progress=>
            {
                if(inkReveal!=null)inkReveal.SetFloat("_Sweep",progress);
                else stroke.canvasRenderer.SetAlpha(progress);
            };
        }
        if(style==LoadingStyle.Indicator)
        {
            var digits=PresentationUI.Rect("Floor indicator",surface,center,center,new Vector2(0,8),new Vector2(140,110));
            var segments=MakeSegments(digits);
            return progress=>
            {
                int value=Mathf.Clamp(1+Mathf.FloorToInt(progress*5),1,6);
                int[] flags={0,6,91,79,102,109,125};
                for(int i=0;i<segments.Length;i++)segments[i].color=(flags[value]&(1<<i))!=0?new Color(.65f,.22f,.12f):new Color(.12f,.053f,.034f);
            };
        }
        if(style==LoadingStyle.NightMarks)
        {
            float[] lengths={93,80,98,87,94,77,100};
            float[] angles={-10,-3,-13,-8,-2,-15,-7};
            var marks=new RawImage[lengths.Length];
            for(int i=0;i<marks.Length;i++)
            {
                var rect=PresentationUI.Rect("Night "+(i+1),surface,center,center,new Vector2((i-3)*43,10+(i%3-1)*4),
                    new Vector2(31+(i%2)*3,lengths[i]));
                marks[i]=PresentationUI.Ink(rect,theme.scratch,i<completed?theme.paper:i+1==night?theme.ink:new Color(.21f,.23f,.22f));
                // Each mark uses its own slice of the sheet, so they share one left-to-right sweep.
                marks[i].uvRect=new Rect((float)i/marks.Length,0,1f/marks.Length,1);
                if(i==0)inkReveal=PresentationUI.RevealMaterial(marks[i]);
                else if(inkReveal!=null)marks[i].material=inkReveal;
                rect.localRotation=Quaternion.Euler(0,0,angles[i]);
            }
            return progress=>
            {
                if(inkReveal!=null)inkReveal.SetFloat("_Sweep",progress);
                else for(int i=0;i<marks.Length;i++)marks[i].canvasRenderer.SetAlpha(Mathf.Clamp01(progress*marks.Length-i));
                label.color=new Color(theme.muted.r,theme.muted.g,theme.muted.b,.55f+.45f*progress);
            };
        }
        var darkness=PresentationUI.Ink(PresentationUI.Rect("Dark opening",surface,center,center,Vector2.zero,new Vector2(0,406)),
            null,new Color(.003f,.004f,.003f,.90f));
        var edgeColor=new Color(theme.paper.r*.58f,theme.paper.g*.61f,theme.paper.b*.57f,.46f);
        var left=PresentationUI.Ink(PresentationUI.Rect("Left edge of door",surface,center,center,Vector2.zero,new Vector2(18,420)),theme.seam,edgeColor);
        var right=PresentationUI.Ink(PresentationUI.Rect("Right edge of door",surface,center,center,Vector2.zero,new Vector2(18,420)),theme.seam,edgeColor);
        left.uvRect=new Rect(0,0,.5f,1); right.uvRect=new Rect(.5f,0,.5f,1);
        return progress=>
        {
            float opening=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,1,progress));
            float edge=2+18*opening;
            darkness.rectTransform.sizeDelta=new Vector2(edge*2,386+46*opening);
            left.rectTransform.anchoredPosition=new Vector2(-edge,-2*opening);
            right.rectTransform.anchoredPosition=new Vector2(edge,3*opening);
        };
    }

    RawImage[] MakeSegments(RectTransform parent)
    {
        var center=new Vector2(.5f,.5f);
        var segments=new RawImage[7];
        Vector2[] at={new Vector2(0,48),new Vector2(23,25),new Vector2(23,-23),new Vector2(0,-48),
            new Vector2(-23,-23),new Vector2(-23,25),Vector2.zero};
        for(int i=0;i<7;i++)
        {
            bool horizontal=i==0||i==3||i==6;
            segments[i]=PresentationUI.Ink(PresentationUI.Rect("Indicator segment "+i,parent,center,center,at[i],
                horizontal?new Vector2(42,7):new Vector2(7,38)),null,theme.ink);
        }
        return segments;
    }
    public static string Roman(int night)=>new[]{"I","II","III","IV","V","VI","VII"}[Mathf.Clamp(night,1,7)-1];
#if UNITY_EDITOR
    public static void Preview(LoadingStyle style,int night=2,int completed=1)
    {
        if(!Busy&&Ensure())active.StartCoroutine(active.PreviewRoutine(style,night,completed));
    }
    IEnumerator PreviewRoutine(LoadingStyle style,int night,int completed)
    {
        loading=true;fade.gameObject.SetActive(true);fade.blocksRaycasts=true;
        var draw=CreateVisuals(style,night,completed);
        draw(0);
        yield return Blend(0,1,.15f);
        float duration=InkSweepDuration(style);
        if(duration==0)duration=1.7f;
        for(float elapsed=0;elapsed<duration;elapsed+=Mathf.Min(Time.unscaledDeltaTime,.05f))
        {
            draw(elapsed/duration);
            yield return null;
        }
        draw(1);
        yield return null;
        yield return Blend(1,0,.22f);Clear();
    }
#endif
}
