using System.Linq;
using UnityEngine;
using UnityEngine.UI;

internal sealed class ResidentsPhonePage : MonoBehaviour
{
    PhoneApplications apps;
    GameObject tile,caption;

    internal static bool Available=>StoryDirector.Active is { } story&&story.state?.night==5&&story.Has("n5.welfare.done");

    void OnEnable()=>StoryDirector.Changed+=Refresh;
    void OnDisable()=>StoryDirector.Changed-=Refresh;
    internal void Bind(PhoneApplications value){apps=value;Refresh();}

    void Refresh()
    {
        if(apps==null)return;
        bool visible=Available;
        if(visible&&tile==null)MakePage();
        if(tile!=null)tile.SetActive(visible);
        if(caption!=null)caption.SetActive(visible);
        if(!visible&&apps.CurrentPage==PhoneApplications.Page.Residents)apps.GoHome();
    }

    void MakePage()
    {
        var home=apps.home.transform;
        var cameraTile=home.Find("Camera App Shortcut");
        var cameraName=home.Find("Camera App Name");
        var gallery=apps.pages?.FirstOrDefault(page=>page.page==PhoneApplications.Page.Gallery).root;
        if(cameraTile==null||cameraName==null||gallery==null)return;
        tile=Instantiate(cameraTile.gameObject,home,false);
        tile.name="Residents App Shortcut";
        ((RectTransform)tile.transform).anchoredPosition=new Vector2(-230,-245);
        tile.GetComponent<PhoneNavigationButton>().page=PhoneApplications.Page.Residents;
        var icon=tile.transform.Find("Camera Symbol")?.GetComponent<PhoneIcon>();
        if(icon!=null){icon.symbol=PhoneIcon.Symbol.Directory;icon.SetVerticesDirty();}
        caption=Instantiate(cameraName.gameObject,home,false);
        caption.name="Residents App Name";
        ((RectTransform)caption.transform).anchoredPosition=new Vector2(-230,-365);
        caption.GetComponent<Text>().text="Residents";

        var panel=Instantiate(gallery,gallery.transform.parent,false);
        panel.name="Residents";
        panel.SetActive(false);
        var heading=panel.transform.Find("App Title").GetComponent<Text>();
        heading.text="Residents";
        foreach(Transform child in panel.transform)
            if(child.name is not ("App Background" or "Back" or "App Title" or "Divider"))
                child.gameObject.SetActive(false);
        var listing=Instantiate(heading,panel.transform,false);
        listing.name="Occupancy";
        var rect=(RectTransform)listing.transform;
        rect.anchoredPosition=new Vector2(0,255);
        rect.sizeDelta=new Vector2(640,450);
        listing.alignment=TextAnchor.UpperLeft;
        listing.fontSize=38;
        listing.text="AOBA APARTMENTS\n\nROOM 503\nVacant\n\nROOM 000\nYuri — Inside\nAki — Expected";
        apps.pages=apps.pages.Append(new PhoneApplications.ScreenPage{
            page=PhoneApplications.Page.Residents,root=panel
        }).ToArray();
        panel.transform.SetSiblingIndex(gallery.transform.GetSiblingIndex()+1);
    }
}
