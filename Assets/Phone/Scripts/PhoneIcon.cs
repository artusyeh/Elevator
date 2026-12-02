using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class PhoneIcon : MaskableGraphic
{
    // Keep the existing serialized values in the phone and narrative prefabs.
    public enum Symbol { RoundedRect,Chat,Building,Phone,Flashlight,Back,Signal,Wifi,Battery,Person,Tasks,Progress,Directory,Wrench,Rules,Report,Send,Plus,Check,TaskList,ServiceTool,Rulebook,Archive,Backspace,StatusBattery,Camera,Photos }
    public Symbol symbol;
    [Range(0,.5f)] public float cornerRadius=.22f;
    [Range(0,1)] public float batteryFill=1;
    static readonly Dictionary<string,Texture2D> Textures=new Dictionary<string,Texture2D>();

    public string AssetName => symbol switch
    {
        Symbol.Chat => "whatsapp",
        Symbol.Building => "building-2",
        Symbol.Phone => "phone",
        Symbol.Flashlight => "flashlight",
        Symbol.Back => "chevron-left",
        Symbol.Signal => "signal",
        Symbol.Wifi => "wifi",
        Symbol.Battery => batteryFill<=0 ? "battery" : batteryFill<=.25f ? "battery-low" :
            batteryFill<=.65f ? "battery-medium" : "battery-full",
        Symbol.StatusBattery => "battery",
        Symbol.Person => "user-round",
        Symbol.Tasks => "list-todo",
        Symbol.Progress => "clock",
        Symbol.Directory => "contact-round",
        Symbol.Wrench or Symbol.ServiceTool => "wrench",
        Symbol.Rules or Symbol.Rulebook => "book-open",
        Symbol.Report => "clipboard-pen-line",
        Symbol.Send => "send",
        Symbol.Plus => "plus",
        Symbol.Check => "check",
        Symbol.TaskList => "clipboard-list",
        Symbol.Archive => "archive",
        Symbol.Backspace => "delete",
        Symbol.Camera => "camera",
        Symbol.Photos => "images",
        _ => null
    };

    public override Texture mainTexture
    {
        get
        {
            string asset=AssetName;
            if(asset==null)return base.mainTexture;
            if(!Textures.TryGetValue(asset,out var texture))
            {
                texture=Resources.Load<Texture2D>("Phone/Icons/"+asset);
                Textures.Add(asset,texture);
            }
            return texture!=null ? texture : base.mainTexture;
        }
    }

    public void SetBattery(float amount)
    {
        amount=Mathf.Clamp01(amount);
        if(batteryFill==amount)return;
        string before=AssetName;
        batteryFill=amount;
        if(before!=AssetName)SetAllDirty();
        else if(symbol==Symbol.StatusBattery)SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertices)
    {
        vertices.Clear();
        var rect=GetPixelAdjustedRect();
        if(symbol==Symbol.RoundedRect)
        {
            DrawSurface(vertices,rect);
            return;
        }
        var texture=mainTexture;
        if(texture==base.mainTexture)return;

        float aspect=(float)texture.width/texture.height;
        float height=Mathf.Min(rect.height,rect.width/aspect);
        // The brand silhouette is close to the edge of its source canvas.
        if(symbol==Symbol.Chat)height*=.76f;
        var half=new Vector2(height*aspect,height)*.5f;
        var min=rect.center-half;
        var max=rect.center+half;
        AddQuad(vertices,min,max,Vector2.zero,Vector2.one);
        if(symbol==Symbol.StatusBattery&&batteryFill>0)
        {
            // The bounds and white sample are from the existing Lucide battery PNG.
            var size=max-min;
            var fillMin=min+Vector2.Scale(size,new Vector2(24,54)/144);
            var fillMax=min+Vector2.Scale(size,new Vector2(24+72*batteryFill,90)/144);
            var whiteStroke=new Vector2(12f/144,.5f);
            AddQuad(vertices,fillMin,fillMax,whiteStroke,whiteStroke);
        }
    }

    void AddQuad(VertexHelper vertices,Vector2 min,Vector2 max,Vector2 uvMin,Vector2 uvMax)
    {
        int first=vertices.currentVertCount;
        vertices.AddVert(new Vector2(min.x,min.y),color,uvMin);
        vertices.AddVert(new Vector2(min.x,max.y),color,new Vector2(uvMin.x,uvMax.y));
        vertices.AddVert(new Vector2(max.x,max.y),color,uvMax);
        vertices.AddVert(new Vector2(max.x,min.y),color,new Vector2(uvMax.x,uvMin.y));
        vertices.AddTriangle(first,first+1,first+2);
        vertices.AddTriangle(first+2,first+3,first);
    }

    void DrawSurface(VertexHelper vertices,Rect rect)
    {
        float radius=Mathf.Min(rect.width,rect.height)*cornerRadius;
        vertices.AddVert(rect.center,color,Vector2.zero);
        var corners=new[]{
            new Vector2(rect.xMax-radius,rect.yMax-radius),new Vector2(rect.xMin+radius,rect.yMax-radius),
            new Vector2(rect.xMin+radius,rect.yMin+radius),new Vector2(rect.xMax-radius,rect.yMin+radius)
        };
        for(int corner=0;corner<4;corner++)
        for(int side=0;side<=10;side++)
        {
            float angle=(corner*90+side*9)*Mathf.Deg2Rad;
            vertices.AddVert(corners[corner]+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius,color,Vector2.zero);
        }
        int ring=vertices.currentVertCount-1;
        for(int i=0;i<ring;i++)vertices.AddTriangle(0,i+1,(i+1)%ring+1);
    }
}
