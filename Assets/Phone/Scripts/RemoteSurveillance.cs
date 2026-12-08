using System.Linq;
using UnityEngine;
using UnityEngine.UI;

internal sealed class RemoteSurveillance : MonoBehaviour
{
    static RemoteSurveillance viewed;
    PhoneApplications apps;
    PhoneControls controls;
    CctvSystem cameras;
    GameObject tile,caption,panel;
    RawImage picture;
    Text nameplate,signal;
    int channel;

    internal static bool Available=>StoryDirector.Active is { } story&&story.state?.night==7&&
        (story.Working||story.CurrentId is "report" or "emergency" or "leave");
    internal static bool OpenAndViewing=>viewed!=null&&viewed.IsViewing;
    internal static CctvChannel ViewedChannel=>OpenAndViewing?viewed.Channel:null;
    CctvChannel Channel=>cameras?.channels?.ElementAtOrDefault(channel);
    bool IsViewing=>Available&&controls!=null&&controls.IsOpen&&apps.CurrentPage==PhoneApplications.Page.Surveillance;

    internal static int ChannelRequested(CctvSystem system)=>
        OpenAndViewing&&viewed.cameras==system&&ViewedChannel?.Powered==true&&!ViewedChannel.scriptedSignalLoss?viewed.channel:-1;

    void OnEnable()=>StoryDirector.Changed+=Refresh;
    void OnDisable()
    {
        StoryDirector.Changed-=Refresh;
        if(viewed==this)viewed=null;
    }

    internal void Bind(PhoneApplications value)
    {
        apps=value;
        controls=GetComponent<PhoneControls>();
        Refresh();
    }

    void Refresh()
    {
        if(apps==null)return;
        bool visible=Available;
        if(visible&&tile==null)MakePage();
        if(tile!=null)tile.SetActive(visible);
        if(caption!=null)caption.SetActive(visible);
        if(!visible&&apps.CurrentPage==PhoneApplications.Page.Surveillance)apps.GoHome();
    }

    void LateUpdate()
    {
        if(apps==null||!IsViewing||panel==null)
        {
            if(viewed==this)viewed=null;
            return;
        }
        if(viewed!=this||cameras==null)
        {
            viewed=this;
            cameras=FindFirstObjectByType<CctvSystem>();
        }
        var source=Channel;
        bool live=source!=null&&source.Powered&&!source.scriptedSignalLoss;
        nameplate.text=source!=null?$"CAM {source.cameraNumber:00}  ·  {source.location}":"No cameras";
        picture.texture=live?source.Texture:null;
        picture.enabled=live&&source.Texture!=null;
        signal.text=live?(source.Texture==null?"Connecting…":""):"Signal lost  ·  Switch camera";
    }

    void Step(int offset)
    {
        int total=cameras?.channels?.Length??0;
        if(total>0)channel=(channel+offset+total)%total;
    }

    void MakePage()
    {
        if(apps.home==null||apps.pages==null)return;
        var home=apps.home.transform;
        var original=home.Find("Camera App Shortcut");
        var text=home.Find("Camera App Name");
        var gallery=apps.pages.FirstOrDefault(page=>page.page==PhoneApplications.Page.Gallery).root;
        if(original==null||text==null||gallery==null)return;

        tile=Instantiate(original.gameObject,home,false);
        tile.name="Security App Shortcut";
        ((RectTransform)tile.transform).anchoredPosition=new Vector2(-230,-245);
        tile.GetComponent<PhoneNavigationButton>().page=PhoneApplications.Page.Surveillance;
        caption=Instantiate(text.gameObject,home,false);
        caption.name="Security App Name";
        ((RectTransform)caption.transform).anchoredPosition=new Vector2(-230,-365);
        caption.GetComponent<Text>().text="Security";

        panel=Instantiate(gallery,gallery.transform.parent,false);
        panel.name="Remote Surveillance";
        var evidence=panel.transform.Find("Evidence caption");
        if(evidence!=null)evidence.gameObject.SetActive(false);
        panel.SetActive(false);
        panel.transform.Find("App Title").GetComponent<Text>().text="Security";
        picture=panel.transform.Find("Captured Photo").GetComponent<RawImage>();
        picture.rectTransform.sizeDelta=new Vector2(690,590);
        picture.rectTransform.anchoredPosition=new Vector2(0,85);
        picture.uvRect=new Rect(0,0,1,1);
        nameplate=panel.transform.Find("Photo Position").GetComponent<Text>();
        nameplate.rectTransform.anchoredPosition=new Vector2(0,-370);
        nameplate.rectTransform.sizeDelta=new Vector2(485,84);
        nameplate.fontSize=37;
        nameplate.resizeTextForBestFit=true;
        nameplate.resizeTextMinSize=29;
        nameplate.resizeTextMaxSize=37;
        signal=panel.transform.Find("Empty Camera Roll").GetComponent<Text>();
        signal.text="Signal lost";
        ReplaceArrow("Previous Photo",-1);
        ReplaceArrow("Next Photo",1);
        apps.pages=apps.pages.Append(new PhoneApplications.ScreenPage{
            page=PhoneApplications.Page.Surveillance,root=panel
        }).ToArray();

        void ReplaceArrow(string name,int direction)
        {
            var item=panel.transform.Find(name);
            var nav=item.GetComponent<PhoneNavigationButton>();
            var button=item.GetComponent<Button>();
            button.onClick.RemoveListener(nav.Activate);
            Destroy(nav);
            button.onClick.AddListener(()=>Step(direction));
        }
    }
}
