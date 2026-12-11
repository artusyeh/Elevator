using UnityEngine.Rendering.Universal;

public sealed class LastHallwayPass : FullScreenPassRendererFeature
{
    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        var camera = LastHallway.ActiveCamera;
        if (camera != null && renderingData.cameraData.camera == camera)
            base.AddRenderPasses(renderer, ref renderingData);
    }
}
