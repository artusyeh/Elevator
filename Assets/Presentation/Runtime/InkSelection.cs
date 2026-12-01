using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class InkSelection : MonoBehaviour,IPointerEnterHandler,ISelectHandler,IDeselectHandler
{
    public RawImage impression;
    Material reveal;
    bool selected;
    float progress,opacity;
    Color color;
    void Initialize()
    {
        color=impression.color;
        reveal=PresentationUI.RevealMaterial(impression);
        impression.color=new Color(color.r,color.g,color.b,0);
    }
    public void OnPointerEnter(PointerEventData e)
    {
        if(EventSystem.current!=null&&GetComponent<Selectable>().IsInteractable())
            EventSystem.current.SetSelectedGameObject(gameObject);
    }
    public void OnSelect(BaseEventData e){selected=true;}
    public void OnDeselect(BaseEventData e){selected=false;}
    void Start()=>Initialize();
    void Update()
    {
        float dt=Time.unscaledDeltaTime;
        if(selected)progress=Mathf.MoveTowards(progress,1,dt/.19f);
        opacity=Mathf.MoveTowards(opacity,selected?1:0,dt/(selected?.065f:.14f));
        if(!selected&&opacity==0)progress=0;
        float sweep=1-(1-progress)*(1-progress);
        if(reveal!=null)reveal.SetFloat("_Sweep",sweep);
        impression.color=new Color(color.r,color.g,color.b,color.a*opacity);
    }
    void OnDestroy(){if(reveal!=null)Destroy(reveal);}
}
