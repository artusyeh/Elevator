using UnityEngine;
using UnityEngine.UI;
public sealed class PhoneBatteryAlerts : MonoBehaviour
{
    public GameObject banner;
    public Text label;
    public float duration=5;
    float remaining;
    PhoneIcon batteryIcon;
    void Awake()
    {
        var badge=new GameObject("Low Battery Icon",typeof(RectTransform),typeof(PhoneIcon));
        var rect=(RectTransform)badge.transform;
        rect.SetParent(banner.transform,false);
        rect.sizeDelta=new Vector2(33,33);
        rect.anchoredPosition=new Vector2(-222,0);
        batteryIcon=badge.GetComponent<PhoneIcon>();
        batteryIcon.symbol=PhoneIcon.Symbol.Battery;
        batteryIcon.color=new Color(.91f,.63f,.51f);
        batteryIcon.raycastTarget=false;
        label.rectTransform.sizeDelta=new Vector2(440,56);
        label.rectTransform.anchoredPosition=new Vector2(37,0);
        label.alignment=TextAnchor.MiddleLeft;
    }
    void Update()
    {
        var scan=InteractionScanner.Active;
        if(Time.timeScale<=0||(scan!=null&&(scan.menuOpen||scan.cutscenePlaying))){banner.SetActive(false);return;}
        if(remaining<=0){int level;if(PhoneBattery.TakeNotification(out level)){label.text="Phone battery low · "+level+"%";batteryIcon.SetBattery(level/100f);remaining=duration;}}
        banner.SetActive(remaining>0);remaining-=Time.unscaledDeltaTime;
    }
}
