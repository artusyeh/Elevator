using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public static partial class NightOnePlaytest
{
    static Button MenuButton(string name)
    {
        return UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(button=>
            button.name==name&&button.transform.IsChildOf(GameShell.Active.transform));
    }
    static void ChooseMenu(string name)
    {
        var item=MenuButton(name);
        Check(item.IsInteractable(),"Available menu option "+name);
        item.onClick.Invoke();
    }
    static IEnumerator AwaitNewNight()
    {
        yield return Until(()=>Director!=null&&Director.Opening&&!GameTransitions.Busy,"Chapter entry",30);
        Director.SkipOpening();
        yield return Until(()=>Director.CurrentId=="arrival"&&!Director.Opening,"Arrival begins");
    }

    static IEnumerator RunPresentation(string stage)
    {
        var folder=Path.GetDirectoryName(StoryDirector.CheckpointPath);
        yield return Until(()=>GameShell.Active!=null&&UnityEngine.Object.FindFirstObjectByType<MenuBackdrop>()?.Ready==true,
            "Live main menu startup",35);
        var menu=UnityEngine.Object.FindFirstObjectByType<MenuBackdrop>();
        Check(menu.view!=null&&!string.IsNullOrEmpty(menu.CurrentShot),"Startup opens the real-time title scene");
        if(stage=="visual")
        {
            yield return VerifyPresentationArt(menu,folder);
            yield break;
        }
        if(stage=="continue")
        {
            Check(Mathf.Abs(GameOptions.Current.master-.43f)<.01f&&GameOptions.Current.reducedFlashing,
                "Settings survive a separate Unity process");
            Check(GameProgress.TryRead(out var save)&&save.currentNight==1&&save.highestCompletedNight==0,"The second process sees Night I without mid-night task data");
            ChooseMenu("Continue");
            yield return AwaitNewNight();
            var checkpointField=typeof(StoryDirector).GetField("temporaryCheckpoint",
                System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            var checkpoint=checkpointField.GetValue(Director) as string;
            var arrival=string.IsNullOrEmpty(checkpoint)?null:JsonUtility.FromJson<NightState>(checkpoint);
            Check(Director.state.workChecks.Count==0&&Director.state.officeDesk.signedIn.Count==0&&
                string.IsNullOrEmpty(Director.state.dockId)&&Director.state.keys.Count==0&&
                (arrival==null||arrival.stepId=="arrival"&&arrival.workChecks.Count==0),"Continue starts a clean authored night");
            var battery=UnityEngine.Object.FindFirstObjectByType<PhoneBattery>();
            battery.SetCharge(14);
            BuildingKeys.Collect("Stairwell");
            BuildingPower.SetMain(false);
            Director.state.officeDesk.radioOn=true;
            Director.state.officeDesk.radioChannel=2;
            GameShell.Active.OpenPause();
            ChooseMenu("Restart Night");
            Check(GameShell.Active.CurrentPage=="Confirm","Restart Night asks before discarding the attempt");
            ChooseMenu("Confirm");
            yield return AwaitNewNight();
            Check(Director.state.workChecks.Count==0&&Mathf.Abs(GameOptions.Current.master-.43f)<.01f&&
                BuildingPower.MainSupply&&!BuildingKeys.IsCollected("Stairwell")&&!Director.state.officeDesk.radioOn&&
                UnityEngine.Object.FindFirstObjectByType<PhoneBattery>().Charge>99,
                "Restart Night resets equipment, radio, power and battery while keeping preferences");
            UnityEngine.Object.FindFirstObjectByType<PhoneBattery>().SetCharge(19);
            GameShell.Active.OpenPause();
            ChooseMenu("Return to Main Menu");
            ChooseMenu("Confirm");
            yield return Until(()=>!GameTransitions.Busy&&UnityEngine.Object.FindFirstObjectByType<MenuBackdrop>()?.Ready==true,
                "Return to title inside the second process",35);
            ChooseMenu("Continue");
            yield return AwaitNewNight();
            Check(UnityEngine.Object.FindFirstObjectByType<PhoneBattery>().Charge>99,
                "Continue also restores the authored phone battery in the same process");
            yield break;
        }

        Check(!MenuButton("Continue").interactable,"Continue is disabled on first launch");
        ChooseMenu("Controls");
        Check(GameObject.Find("Input icon")?.GetComponent<Image>().sprite!=null,"Controls uses the original input icon artwork");
        ChooseMenu("Back");
        ChooseMenu("Credits");ChooseMenu("Back");
        ChooseMenu("Exit Game");
        Check(GameShell.Active.CurrentPage=="Confirm","Exit has a confirmation");
        ChooseMenu("Back");
        ChooseMenu("Settings");
        var knob=GameObject.Find("Master volume").GetComponent<Slider>();
        knob.value=.43f;
        yield return .3f;
        Check(PresentationTheme.Current.mixer.GetFloat("Master",out float gain)&&Mathf.Abs(gain-20*Mathf.Log10(.43f))<.1f,
            "The volume control changes the real AudioMixer parameter");
        foreach(var bus in new[]{"Music","Effects","Ambient","Dialogue"})
            Check(PresentationTheme.Current.mixer.GetFloat(bus,out _),bus+" has an exposed AudioMixer bus");
        ChooseMenu("Display section");
        GameObject.Find("Brightness").GetComponent<Slider>().value=.17f;
        var volume=GameObject.Find("Display Brightness").GetComponent<UnityEngine.Rendering.Volume>();
        Check(volume.profile.TryGet<UnityEngine.Rendering.Universal.ColorAdjustments>(out var color)&&
            Mathf.Abs(color.postExposure.value-.17f)<.01f,"The brightness slider updates URP exposure");
        ChooseMenu("Controls section");
        GameObject.Find("Mouse sensitivity").GetComponent<Slider>().value=1.33f;
        ChooseMenu("Accessibility section");ChooseMenu("Reduced flashing");
        yield return .3f;
        Check(GameOptions.Current.reducedFlashing&&Mathf.Abs(GameOptions.Current.sensitivity-1.33f)<.01f,
            "Control and accessibility values apply and are written");
        ChooseMenu("Back");
        foreach(var shot in new[]{"elevator","apartment","alley","office","elevator-late"})
        {
            menu.Preview(shot);
            yield return Until(()=>menu.Ready&&menu.CurrentShot==shot,"Render "+shot,30);
            yield return .35f;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"Menu "+shot+".png"));
            yield return .25f;
        }
        foreach(LoadingStyle style in Enum.GetValues(typeof(LoadingStyle)))
        {
            GameTransitions.Preview(style);
            yield return .45f;
            Check(GameTransitions.Busy,"Transition preview "+style);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"Transition "+style+".png"));
            yield return Until(()=>!GameTransitions.Busy,"Finish transition "+style);
        }
        ChooseMenu("New Game");
        yield return AwaitNewNight();
        var entrance=UnityEngine.Object.FindObjectsByType<SceneEntrance>(FindObjectsSortMode.None).First(item=>item.destination=="Apartment");
        entrance.Travel();
        yield return WaitStep("handover.board",25);
        yield return Until(()=>!GameTransitions.Busy,"Enter Apartment");
        var index=Array.FindIndex(Director.definition.beats,beat=>beat.id=="work");
        Director.JumpToBeat(index);
        yield return WaitStep("work");
        yield return .4f;
        yield return Ride(2);
        var light=UnityEngine.Object.FindObjectsByType<NarrativeInteractable>(FindObjectsSortMode.None)
            .Single(target=>target.signal=="inspect.light.2");
        Use(light,new Vector3(0,2.94f,5.5f));
        Check(Director.state.workChecks.Count>0&&!File.Exists(StoryDirector.CheckpointPath),"Ordinary work saves to memory without creating a mid-night file");
        yield return ReloadWorkCheckpoint();
        Check(Director.state.workChecks.Count>0,"Session checkpoint restores ordinary work within the current attempt");
        GameShell.Active.OpenPause();
        Check(GameShell.Paused&&Time.timeScale==0&&AudioListener.pause,"Pause suspends simulation and audio");
        var clock=Director.state.beatSeconds;
        yield return .3f;
        Check(Mathf.Approximately(clock,Director.state.beatSeconds),"Paused gameplay cannot advance the current beat");
        ChooseMenu("Return to Main Menu");
        Check(GameShell.Active.CurrentPage=="Confirm","Leaving shows the lost-progress confirmation");
        ChooseMenu("Confirm");
        yield return Until(()=>!GameTransitions.Busy&&UnityEngine.Object.FindFirstObjectByType<MenuBackdrop>()?.Ready==true,
            "Return to startup",35);
        Check(MenuButton("Continue").interactable&&Director==null,"Title Continue survives leaving while the current attempt is discarded");
        var file=Path.Combine(folder,"Chapters.json");
        File.Copy(file,file+".bak",true);
        File.WriteAllText(file,"{");
        Check(GameProgress.TryRead(out var recovered)&&recovered.currentNight==1,"Malformed chapter data recovers from the previous valid record");
        File.Copy(file+".bak",file,true);
    }

    static IEnumerator VerifyPresentationArt(MenuBackdrop menu,string folder)
    {
        var theme=PresentationTheme.Current;
        foreach(var (reached,completed,expected) in new[]{
            (1,0,"elevator"),(2,1,"elevator"),(3,2,"elevator-mid"),(4,3,"elevator-mid"),
            (5,4,"elevator-late"),(7,6,"elevator-late"),(7,7,"elevator-after")})
        {
            var choices=Enumerable.Range(0,60).Select(i=>MenuBackdrop.ChooseId(theme,reached,completed,(i+.5f)/60)).ToArray();
            Check(choices.Distinct().Count()==4&&choices.First()==expected&&choices.Count(id=>id==expected)==30,
                "Four weighted locations with the correct elevator at Night "+reached+" after "+completed+" completed");
        }
        SetGameViewSize(1600,900);
        GameObject figure=null;
        foreach(var shot in theme.backgrounds.OrderBy(item=>item.scene))
        {
            menu.Preview(shot.id);
            yield return Until(()=>menu.Ready&&menu.CurrentShot==shot.id,"Render "+shot.id,35);
            if(!string.IsNullOrEmpty(shot.revealObject))
                typeof(MenuBackdrop).GetField("enteredAt",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                    .SetValue(menu,Time.unscaledTime-shot.revealDelay-shot.revealSeconds*.5f);
            yield return .74f;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"Menu "+shot.id+".png"));
            yield return .30f;
            Check(menu.CurrentShot==shot.id&&menu.view.isActiveAndEnabled,"Dedicated live camera visible for "+shot.id);
            if(shot.id=="elevator-after")figure=GameObject.Find("Elevator presence");
            if(shot.id=="office"&&figure!=null)Check(!figure.activeSelf,"Switching from the elevator to the office conceals the figure");
        }
        menu.Preview("elevator-late");
        yield return Until(()=>menu.Ready&&menu.CurrentShot=="elevator-late","Late elevator character check");
        typeof(MenuBackdrop).GetField("enteredAt",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
            .SetValue(menu,Time.unscaledTime-8f);
        yield return .30f;
        figure=GameObject.Find("Elevator presence");
        Check(figure!=null,"The later elevator variation enables the actual character behind its doors");
        var peek=figure.GetComponent<MenuElevatorPeek>();
        Check(peek!=null&&peek.head.position.y<2.11f&&peek.eyes.bounds.center.x>peek.doorGap.position.x,
            "The character bends below the header and peers from inside the cabin");
        var animator=figure.GetComponentInChildren<Animator>(true);
        Check(animator!=null&&!animator.enabled&&!animator.isHuman&&animator.runtimeAnimatorController.animationClips.Length==5,
            "The Generic rig is available and its animation playback is disabled in the menu");
        var fixedBody=figure.transform.position;
        var fixedEyes=peek.eyes.bounds.center;
        var fixedHead=peek.head.rotation;
        yield return .50f;
        Check(figure.activeSelf&&Vector3.Distance(fixedBody,figure.transform.position)<.0001f&&
            Vector3.Distance(fixedEyes,peek.eyes.bounds.center)<.0001f&&Quaternion.Angle(fixedHead,peek.head.rotation)<.01f,
            "The face and body hold still throughout the elevator reveal");
        var dress=figure.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(renderer=>renderer.name=="Dress");
        var bend=animator.runtimeAnimatorController.animationClips.Single(clip=>clip.name=="BendDown");
        Check(dress.sharedMesh.blendShapeCount>=25&&
            UnityEditor.AnimationUtility.GetCurveBindings(bend).Any(binding=>binding.propertyName.StartsWith("blendShape.Rig clearance")),
            "The Blender dress corrections exist as playable Unity morph curves");
        var skin=figure.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(renderer=>renderer.name=="Body");
        Check(dress.sharedMaterial?.GetTexture("_BaseMap")?.name=="Hasshaku Ivory Weave"&&
            dress.sharedMaterial.GetTextureScale("_BaseMap").x==16&&
            skin.sharedMaterial?.GetTexture("_BaseMap")?.name=="Hasshaku Skin Baked",
            "The Unity material uses the source ivory weave and authored skin color");
        VerifyCharacterGeometry();
        menu.Preview("office");
        yield return Until(()=>menu.Ready&&menu.CurrentShot=="office","Office for alternate resolution");
        Check(!figure.activeSelf,"Switching from the elevator to the office conceals the figure");
        var choice=MenuButton("Settings");
        var events=UnityEngine.EventSystems.EventSystem.current;
        UnityEngine.EventSystems.ExecuteEvents.Execute(choice.gameObject,new UnityEngine.EventSystems.PointerEventData(events),
            UnityEngine.EventSystems.ExecuteEvents.pointerEnterHandler);
        yield return .065f;
        var stroke=choice.GetComponent<InkSelection>().impression;
        float sweep=stroke.material.GetFloat("_Sweep");
        Check(sweep>0&&sweep<1,"Mouse focus paints a partial moving reveal on a fixed texture");
        ScreenCapture.CaptureScreenshot(Path.Combine(folder,"Ink selection.png"));
        yield return .23f;
        Check(stroke.material.GetFloat("_Sweep")>.99f,"The focused brush completes quickly");
        events.SetSelectedGameObject(MenuButton("Controls").gameObject);
        yield return .22f;
        Check(stroke.color.a<.01f,"Keyboard navigation fades the previous brush");
        ChooseMenu("Settings");
        yield return .55f;
        ScreenCapture.CaptureScreenshot(Path.Combine(folder,"Settings audio.png"));
        yield return .30f;
        ChooseMenu("Accessibility section");
        yield return .42f;
        Check(events.currentSelectedGameObject==MenuButton("Accessibility section").gameObject,
            "Settings keeps ink focus on the category that is open");
        ScreenCapture.CaptureScreenshot(Path.Combine(folder,"Settings accessibility.png"));
        yield return .30f;
        ChooseMenu("Back");
        foreach(LoadingStyle style in Enum.GetValues(typeof(LoadingStyle)))
        {
            GameTransitions.Preview(style,4,3);
            yield return style==LoadingStyle.Brush||style==LoadingStyle.NightMarks ? .62f : 1.20f;
            Check(GameTransitions.Busy,"Preview of the actual "+style+" loading artwork");
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"Loading "+style+".png"));
            yield return Until(()=>!GameTransitions.Busy,"The loading preview closes");
        }
        SetGameViewSize(1024,768);
        yield return .4f;
        ScreenCapture.CaptureScreenshot(Path.Combine(folder,"Final office 4x3.png"));
        yield return .3f;
        ChooseMenu("Settings");
        yield return .55f;
        ScreenCapture.CaptureScreenshot(Path.Combine(folder,"Final settings 4x3.png"));
        yield return .3f;
        Check(MenuButton("Restore Defaults").IsInteractable(),"Settings and Restore Defaults remain usable at the alternate Game view size");
    }
    static void VerifyCharacterGeometry()
    {
        var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(HasshakuImport.PrefabPath);
        var copy=(GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab);
        try
        {
            var animator=copy.GetComponentInChildren<Animator>();
            var geometry=copy.GetComponentsInChildren<SkinnedMeshRenderer>();
            var body=geometry.Single(renderer=>renderer.name=="Body");
            var hair=geometry.Single(renderer=>renderer.name=="Hair - dense inner curtain surface");
            foreach(var action in animator.runtimeAnimatorController.animationClips)
            {
                action.SampleAnimation(animator.gameObject,action.length*.65f);
                var bodyBounds=HasshakuImport.BakedBounds(body);
                var hairBounds=HasshakuImport.BakedBounds(hair);
                Check(hairBounds.min.y>bodyBounds.min.y+.6f&&
                    Mathf.Abs(hairBounds.max.y-bodyBounds.max.y)<.4f,"The hair follows the head in "+action.name);
            }
            animator.runtimeAnimatorController.animationClips.Single(clip=>clip.name=="Idle").SampleAnimation(animator.gameObject,0);
            Check(Mathf.Abs(HasshakuImport.BakedBounds(body).min.y)<.04f,"The imported character stands at the prefab origin");
        }
        finally{UnityEngine.Object.DestroyImmediate(copy);}
    }
    static void SetGameViewSize(int width,int height)
    {
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|
            System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.FlattenHierarchy;
        var assembly=typeof(UnityEditor.Editor).Assembly;
        var sizes=assembly.GetType("UnityEditor.GameViewSizes");
        var groupType=assembly.GetType("UnityEditor.GameViewSizeGroupType");
        var sizeType=assembly.GetType("UnityEditor.GameViewSizeType");
        var size=assembly.GetType("UnityEditor.GameViewSize");
        var viewType=assembly.GetType("UnityEditor.GameView");
        if(sizes==null||groupType==null||sizeType==null||size==null||viewType==null)return;
        var instance=sizes.GetProperty("instance",flags)?.GetValue(null);
        if(instance==null)return;
        var group=sizes.GetMethod("GetGroup",flags)?.Invoke(instance,new[]{Enum.Parse(groupType,"Standalone")});
        if(group==null)return;
        var newSize=Activator.CreateInstance(size,flags,null,new object[]{Enum.Parse(sizeType,"FixedResolution"),width,height,"Presentation QA"},null);
        var groupClass=group.GetType();
        groupClass.GetMethod("AddCustomSize",flags)?.Invoke(group,new[]{newSize});
        var index=(int)groupClass.GetMethod("GetBuiltinCount",flags).Invoke(group,null)+
            (int)groupClass.GetMethod("GetCustomCount",flags).Invoke(group,null)-1;
        var view=UnityEditor.EditorWindow.GetWindow(viewType);
        viewType.GetProperty("selectedSizeIndex",flags)?.SetValue(view,index);
    }
}
