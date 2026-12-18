using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// All pools in Yard50 lie on the same plane at y=0. A single small camera
// renders their common reflection before the main camera, without post FX.
sealed class YardReflection
{
    static readonly int Map = Shader.PropertyToID("_YardReflection");
    static readonly int Projection = Shader.PropertyToID("_YardMirrorVP");
    static readonly int Active = Shader.PropertyToID("_YardHasReflection");
    readonly Camera source, mirror;
    readonly RenderTexture texture;
    float nextRefresh;

    public YardReflection(Camera source)
    {
        this.source = source;
        var go = new GameObject("Puddle reflection") { hideFlags = HideFlags.HideAndDontSave };
        mirror = go.AddComponent<Camera>();
        mirror.depth = source.depth-1;
        mirror.useOcclusionCulling = false;
        mirror.clearFlags = CameraClearFlags.SolidColor;
        mirror.backgroundColor = new Color(.61f,.74f,.86f);
        mirror.allowMSAA = mirror.allowHDR = false;
        var data = mirror.GetUniversalAdditionalCameraData();
        data.SetRenderer(1);
        data.renderShadows = data.renderPostProcessing = false;
        data.requiresColorOption = data.requiresDepthOption = CameraOverrideOption.Off;
        texture = new RenderTexture(384,216,24,RenderTextureFormat.ARGB32)
        {
            name = "Yard puddles", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
        };
        mirror.targetTexture = texture;
        RenderPipelineManager.beginCameraRendering += Bind;
        RenderPipelineManager.endCameraRendering += Unbind;
    }

    public void Align()
    {
        // Reuse the last texture AND its projection between updates, even in the pause menu.
        mirror.enabled = !texture.IsCreated() || Time.time>=nextRefresh ||
            Mathf.Abs(source.fieldOfView-mirror.fieldOfView)>.1f || Mathf.Abs(source.aspect-mirror.aspect)>.01f;
        if (!mirror.enabled) return;
        nextRefresh = Time.time+.049f;
        var t = source.transform;
        var normal = Vector3.up;
        // Reflect the forward vector, then project world coordinates directly
        // into this camera instead of flipping the GPU's triangle winding.
        mirror.transform.SetPositionAndRotation(Vector3.Reflect(t.position,normal),
            Quaternion.LookRotation(Vector3.Reflect(t.forward,normal),normal));
        mirror.cullingMask = source.cullingMask;
        mirror.aspect = source.aspect;
        mirror.fieldOfView = source.fieldOfView;
        mirror.farClipPlane = source.farClipPlane;
        mirror.ResetProjectionMatrix();
        // Clip away the slab under the street without changing any physics layers.
        var plane = mirror.cameraToWorldMatrix.transpose * new Vector4(0,1,0,-.018f);
        mirror.projectionMatrix = mirror.CalculateObliqueMatrix(plane);
    }

    void Bind(ScriptableRenderContext context, Camera camera)
    {
        if (camera != source || !texture.IsCreated()) return;
        Shader.SetGlobalMatrix(Projection,mirror.projectionMatrix*mirror.worldToCameraMatrix);
        Shader.SetGlobalTexture(Map,texture);
        Shader.SetGlobalFloat(Active,1);
    }

    void Unbind(ScriptableRenderContext context, Camera camera)
    {
        if (camera != source) return;
        Shader.SetGlobalFloat(Active,0);
        Shader.SetGlobalTexture(Map,null);
    }

    public void Dispose()
    {
        RenderPipelineManager.beginCameraRendering -= Bind;
        RenderPipelineManager.endCameraRendering -= Unbind;
        if (mirror)
        {
            mirror.enabled = false;
            mirror.targetTexture = null;
            Object.Destroy(mirror.gameObject);
        }
        texture.Release();
        Object.Destroy(texture);
    }
}

