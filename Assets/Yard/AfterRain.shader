Shader "Yard50/After Rain"
{
    Properties
    {
        _BaseMap ("Old asphalt", 2D) = "white" {}
        _Gravel ("Leaf litter", 2D) = "white" {}
        _Soil ("Meadow", 2D) = "white" {}
        _Shape ("Asphalt normal, linear RGB", 2D) = "gray" {}
        _Weather ("Grass, pools, variation", 2D) = "black" {}
        _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Soil); TEXTURE2D(_Gravel); TEXTURE2D(_Shape);
            TEXTURE2D(_Weather); SAMPLER(sampler_Weather);
            TEXTURE2D(_YardReflection); SAMPLER(sampler_YardReflection);
            float4x4 _YardMirrorVP;
            half _YardHasReflection;
            struct Varyings { float4 clip : SV_POSITION; float3 world : TEXCOORD0; };
            Varyings Vert(float4 p : POSITION)
            {
                Varyings v;
                v.world = TransformObjectToWorld(p.xyz);
                v.clip = TransformWorldToHClip(v.world);
                return v;
            }

            // Limit the longer pixel footprint at shallow camera angles. Keep the
            // same mip for asphalt and relief, including at the edge of a puddle.
            half3 SampleStable(TEXTURE2D_PARAM(tex,smp), float2 uv)
            {
                float2 dx = ddx(uv), dy = ddy(uv);
                float2 lengths = max(float2(length(dx),length(dy)),1e-6);
                float2 scale = min(1,2*min(lengths.x,lengths.y)/lengths);
                return SAMPLE_TEXTURE2D_GRAD(tex,smp,uv,dx*scale.x,dy*scale.y).rgb;
            }

            half4 Frag(Varyings v) : SV_Target
            {
                float2 p = v.world.xz;
                float2 uv = p / 4.15;
                float2 turn = mul(float2x2(.8,-.6,.6,.8),p) / 3.14;
                half3 mask = SAMPLE_TEXTURE2D(_Weather,sampler_Weather,p/64+.5).rgb;
                half3 base = SampleStable(TEXTURE2D_ARGS(_BaseMap,sampler_BaseMap),uv);
                half3 stone = SampleStable(TEXTURE2D_ARGS(_Gravel,sampler_BaseMap),turn);
                half3 dirt = SampleStable(TEXTURE2D_ARGS(_Soil,sampler_BaseMap),p/2.95);
                half2 relief = SampleStable(TEXTURE2D_ARGS(_Shape,sampler_BaseMap),uv).rg*2-1;
                half grass = smoothstep(.17,.82,mask.r+stone.g-.08);
                half height = mask.g - (base.r-.09)*.64 + (stone.g-.06)*.56;
                half wet = smoothstep(.20,.56,height)*(1-grass);
                half pool = smoothstep(.51,.58,height)*(1-grass);
                half3 asphalt = lerp(base,stone,saturate(mask.b*.81+.09));
                half3 albedo = lerp(asphalt*half3(.86,.92,1)*(1-.56*wet),dirt*half3(.9,1.36,.93),grass);
                albedo *= .78+mask.b*.46;
                float3 N = normalize(float3(relief.x,1.85+pool*19,relief.y));
                Light sun = GetMainLight(TransformWorldToShadowCoord(v.world));
                half visibility = sun.shadowAttenuation;
                half occ = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    occ = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(v.clip)).indirectAmbientOcclusion;
                #endif
                half3 sky = SampleSH(float3(0,1,0));
                half3 color = albedo*(sky*occ + sun.color*visibility*saturate(dot(N,sun.direction)));

                // A cool sky wash in pooled water, broken by the surface grain.
                // Limit warm glints to sun-facing wet ridges, not the entire road.
                half skyLight = smoothstep(.23,.76,mask.b + relief.x*.13 + stone.g*.45);
                half3 reflected = sky;
                UNITY_BRANCH if (_YardHasReflection > 0 && pool > .001)
                {
                    float4 q = mul(_YardMirrorVP,float4(v.world,1));
                    float2 coord = q.xy/max(q.w,.001)*.5+.5 + relief*.019;
                    half fade = saturate((.5-max(abs(coord.x-.5),abs(coord.y-.5)))*24);
                    half3 scene = SAMPLE_TEXTURE2D_LOD(_YardReflection,sampler_YardReflection,coord,0).rgb;
                    reflected = lerp(sky,scene,fade);
                }
                half sheen = pool*(.22+.19*skyLight);
                half ridge = smoothstep(.035,.24,dot(relief,sun.direction.xz));
                half glint = wet*(1-.65*pool)*ridge;
                color *= 1-.43*pool;
                color += (reflected*sheen + sky*wet*wet*.045)*occ*(.61+.39*visibility);
                color += sun.color*visibility*(glint*.19 + pool*.018*skyLight);
                return half4(color,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
