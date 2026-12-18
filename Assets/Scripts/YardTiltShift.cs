using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

// Queued only for the yard camera. The scene is filtered before grading and UI.
sealed class YardTiltShift : ScriptableRenderPass
{
    static readonly int Parameters = Shader.PropertyToID("_Miniature");
    readonly Material material;

    sealed class CompositeData
    {
        public TextureHandle blurred;
        public Material material;
    }

    public YardTiltShift(Shader shader)
    {
        renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
        requiresIntermediateTexture = true;
        material = CoreUtils.CreateEngineMaterial(shader);
    }

    public void Setup(float center, float halfBand, float strength, float aspect)
    {
        material.SetVector(Parameters,new Vector4(center,halfBand,strength,1f/aspect));
    }

    public override void RecordRenderGraph(RenderGraph graph,ContextContainer data)
    {
        var resources = data.Get<UniversalResourceData>();
        if (resources.isActiveTargetBackBuffer) return;
        TextureHandle color = resources.activeColorTexture;
        var desc = graph.GetTextureDesc(color);
        // Prefilter before the wide taps, so fine leaves don't turn into a grid.
        desc.width = Mathf.Max(1,desc.width/2);
        desc.height = Mathf.Max(1,desc.height/2);
        desc.filterMode = FilterMode.Bilinear;
        desc.name = "Yard miniature half size";
        desc.clearBuffer = false;
        desc.msaaSamples = MSAASamples.None;
        desc.bindTextureMS = false;
        TextureHandle half = graph.CreateTexture(desc);
        desc.name = "Yard miniature horizontal";
        TextureHandle horizontal = graph.CreateTexture(desc);
        graph.AddBlitPass(color,half,Vector2.one,Vector2.zero,passName:"Yard prefilter");
        graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(half,horizontal,material,0),"Yard horizontal");
        graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(horizontal,half,material,1),"Yard vertical");

        // Blend only outside the focus band; the player keeps the original resolution.
        using var builder = graph.AddRasterRenderPass<CompositeData>("Yard miniature composite",out var pass);
        pass.blurred = half;
        pass.material = material;
        builder.UseTexture(half);
        builder.SetRenderAttachment(color,0,AccessFlags.ReadWrite);
        builder.SetRenderFunc(static (CompositeData p,RasterGraphContext ctx) =>
            Blitter.BlitTexture(ctx.cmd,p.blurred,new Vector4(1,1,0,0),p.material,2));
    }

    public void Dispose() => CoreUtils.Destroy(material);
}
