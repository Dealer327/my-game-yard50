Shader "Yard50/Arcade FX"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 position : SV_POSITION; half4 color : COLOR; };
            Varyings Vert(float3 p : POSITION, half4 c : COLOR)
            {
                Varyings v;
                v.position = TransformObjectToHClip(p);
                v.color = c;
                return v;
            }
            half4 Frag(Varyings v) : SV_Target { return v.color; }
            ENDHLSL
        }
    }
}
