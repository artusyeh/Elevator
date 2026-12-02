using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static partial class ApartmentBuilder
{
    [MenuItem("Horror Game/Phone/Install Camera App")]
    public static void InstallPhoneCameraApp()
    {
        phoneTheme=AssetDatabase.LoadAssetAtPath<PhoneUiTheme>("Assets/Phone/Modern UI Theme.asset");
        var root=PrefabUtility.LoadPrefabContents(PhonePath);
        try
        {
            var apps=root.GetComponent<PhoneApplications>();
            var display=root.GetComponent<PhonePresentation>().screen.transform;
            var pages=apps.pages.ToList();
            AddPhoneCameraPages(root,apps,display,pages);
            apps.pages=pages.ToArray();
            RaisePhoneSystemLayers(display);
            PrefabUtility.SaveAsPrefabAsset(root,PhonePath);
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
    }

    static void AddPhoneCameraPages(GameObject root,PhoneApplications apps,Transform display,List<PhoneApplications.ScreenPage> pages)
    {
        foreach(var old in pages.Where(p=>p.page is PhoneApplications.Page.Camera or PhoneApplications.Page.Gallery).ToArray())
        {
            if(old.root!=null)UnityEngine.Object.DestroyImmediate(old.root);
            pages.Remove(old);
        }
        var home=apps.home.transform;
        foreach(string name in new[]{"Camera App Shortcut","Camera App Name"})
        {
            var existing=home.Find(name);
            if(existing!=null)UnityEngine.Object.DestroyImmediate(existing.gameObject);
        }

        var tilePosition=new Vector2(130,15);
        var tile=Nav("Camera App Shortcut",home,new Vector2(140,140),tilePosition,PhoneNavigationButton.Action.Navigate,PhoneApplications.Page.Camera,new Color(.30f,.34f,.38f));
        Shape("Camera Symbol",tile.transform,new Vector2(94,94),Vector2.zero,phoneTheme.text,PhoneIcon.Symbol.Camera);
        Copy("Camera App Name",home,"Camera",new Vector2(180,80),new Vector2(tilePosition.x,-105),29,false,null,TextAnchor.MiddleCenter);

        var cameraPage=AppPage(display,"Camera · Live","Camera",pages,PhoneApplications.Page.Camera);
        var gallery=AppPage(display,"Camera · Gallery","Photos",pages,PhoneApplications.Page.Gallery);
        var frameSize=new Vector2(660,880);
        var framePosition=new Vector2(0,77);
        var live=PhoneRect("Live View",cameraPage,frameSize,framePosition).gameObject.AddComponent<RawImage>();
        live.raycastTarget=false;
        var flash=PhoneImage("Shutter Flash",cameraPage,frameSize,framePosition,new Color(1,1,1,0));
        flash.raycastTarget=false;
        Copy("Aim Hint",cameraPage,"Hold RMB to aim",new Vector2(540,48),new Vector2(0,-406),28,false,phoneTheme.muted,TextAnchor.MiddleCenter).raycastTarget=false;

        var zoom=Nav("Camera Zoom",cameraPage,new Vector2(126,92),new Vector2(227,-528),PhoneNavigationButton.Action.CameraZoom,color:phoneTheme.surface);
        var zoomText=Copy("Zoom Level",zoom.transform,"1×",new Vector2(118,75),Vector2.zero,44,false,null,TextAnchor.MiddleCenter);
        var shutter=Nav("Take Photo",cameraPage,new Vector2(146,146),new Vector2(0,-533),PhoneNavigationButton.Action.CapturePhoto,color:phoneTheme.text);
        shutter.GetComponent<PhoneIcon>().cornerRadius=.5f;
        Shape("Shutter Ring",shutter.transform,new Vector2(122,122),Vector2.zero,phoneTheme.background,PhoneIcon.Symbol.RoundedRect,.5f);
        Shape("Shutter Center",shutter.transform,new Vector2(102,102),Vector2.zero,phoneTheme.text,PhoneIcon.Symbol.RoundedRect,.5f);
        var openAlbum=Nav("Open Photos",cameraPage,new Vector2(126,92),new Vector2(-227,-528),PhoneNavigationButton.Action.Navigate,PhoneApplications.Page.Gallery,phoneTheme.surface);
        Shape("Gallery Symbol",openAlbum.transform,new Vector2(66,66),Vector2.zero,phoneTheme.text,PhoneIcon.Symbol.Photos);

        var image=PhoneRect("Captured Photo",gallery,frameSize,framePosition).gameObject.AddComponent<RawImage>();
        image.raycastTarget=false;
        var empty=Copy("Empty Camera Roll",gallery,"No photos yet",new Vector2(610,88),framePosition,46,false,phoneTheme.muted,TextAnchor.MiddleCenter);
        var count=Copy("Photo Position",gallery,"",new Vector2(240,86),new Vector2(0,-528),43,false,null,TextAnchor.MiddleCenter);
        var previous=Nav("Previous Photo",gallery,new Vector2(116,92),new Vector2(-214,-528),PhoneNavigationButton.Action.PreviousPhoto,color:phoneTheme.surface);
        var next=Nav("Next Photo",gallery,new Vector2(116,92),new Vector2(214,-528),PhoneNavigationButton.Action.NextPhoto,color:phoneTheme.surface);
        Shape("Previous Arrow",previous.transform,new Vector2(48,48),Vector2.zero,phoneTheme.text,PhoneIcon.Symbol.Back);
        Shape("Next Arrow",next.transform,new Vector2(48,48),Vector2.zero,phoneTheme.text,PhoneIcon.Symbol.Back).transform.localScale=new Vector3(-1,1,1);

        PhoneCameraApp app=root.GetComponent<PhoneCameraApp>();
        if(app==null)app=root.AddComponent<PhoneCameraApp>();
        var visual=root.GetComponent<PhonePresentation>().visual;
        var lens=visual.GetComponentsInChildren<Transform>(true).FirstOrDefault(child=>child.name=="Rear Camera Lens");
        if(lens==null)throw new InvalidOperationException("The existing phone's rear camera lens could not be found.");
        var config=new SerializedObject(app);
        void Assign(string name,UnityEngine.Object value)=>config.FindProperty(name).objectReferenceValue=value;
        Assign("rearLens",lens);
        Assign("liveImage",live);
        Assign("galleryImage",image);
        Assign("shutterFlash",flash);
        Assign("zoomLabel",zoomText);
        Assign("galleryCounter",count);
        Assign("emptyGallery",empty);
        Assign("takeButton",shutter.GetComponent<Button>());
        Assign("zoomButton",zoom.GetComponent<Button>());
        Assign("previousButton",previous.GetComponent<Button>());
        Assign("forwardButton",next.GetComponent<Button>());
        config.ApplyModifiedPropertiesWithoutUndo();
        foreach(var obj in new[]{tile.gameObject,home.Find("Camera App Name").gameObject,cameraPage.gameObject,gallery.gameObject})
            foreach(var child in obj.GetComponentsInChildren<Transform>(true))child.gameObject.layer=display.gameObject.layer;
        cameraPage.gameObject.SetActive(false);
        gallery.gameObject.SetActive(false);
    }
}
