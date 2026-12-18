Shader "Yard50/Miniature"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        // Actor height in viewport coordinates, clear half-band, strength and aspect.
        float4 _Miniature;

        half4 SampleScene(float2 uv)
        {
            return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);
        }

        float Defocus(float y)
        {
            #if UNITY_UV_STARTS_AT_TOP
                if (_ProjectionParams.x > 0) y = 1-y;
            #endif
            // Far scenery falls out of focus more gradually than the foreground.
            float d = y - _Miniature.x;
            float span = d > 0 ? .39 : .27;
            return smoothstep(0, span, abs(d)-_Miniature.y) * _Miniature.z;
        }

        half4 Blur(Varyings input, float2 axis)
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            float blur = Defocus(uv.y);
            half4 center = SampleScene(uv);
            UNITY_BRANCH if (blur < .018) return center;
            float2 stepUV = axis * (.0026 * blur);
            half3 sum = center.rgb;
            half weight = 1;
            UNITY_UNROLL
            for (int i=1; i<=7; i++)
            {
                half w = exp2(-.08015 * i*i);
                float2 offset = stepUV*i;
                sum += (SampleScene(uv+offset).rgb + SampleScene(uv-offset).rgb)*w;
                weight += 2*w;
            }
            return half4(sum/weight,center.a);
        }

        half4 Horizontal(Varyings input) : SV_Target { return Blur(input,float2(_Miniature.w,0)); }
        half4 Vertical(Varyings input) : SV_Target { return Blur(input,float2(0,1)); }
        half4 Composite(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            half alpha = smoothstep(0,.24,Defocus(input.texcoord.y));
            return half4(SampleScene(input.texcoord).rgb,alpha);
        }
        ENDHLSL

        Pass
        {
            Name "Miniature X"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Horizontal
            ENDHLSL
        }
        Pass
        {
            Name "Miniature Y"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Vertical
            ENDHLSL
        }
        Pass
        {
            Name "Miniature composite"
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Composite
            ENDHLSL
        }
    }
}
