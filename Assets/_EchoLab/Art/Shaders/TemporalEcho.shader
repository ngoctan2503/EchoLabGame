Shader "EchoLab/TemporalEcho"
{
    Properties
    {
        _BaseColor ("Echo colour", Color) = (0.1, 0.85, 1, 0.35)
        _SurfaceColor ("Original surface", Color) = (1,1,1,1)
        _BaseMap ("Surface detail", 2D) = "white" {}
        [Normal] _BumpMap ("Normal detail", 2D) = "bump" {}
        _OpacityMap ("Strand opacity", 2D) = "white" {}
        _Cutoff ("Strand cutoff", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Culling", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_OpacityMap); SAMPLER(sampler_OpacityMap);
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 tangentOS:TANGENT; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; half4 tangentWS:TEXCOORD2; float2 uv:TEXCOORD3; };
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _SurfaceColor;
            float4 _BaseMap_ST;
            float _Cutoff;
            CBUFFER_END
            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                VertexNormalInputs n = GetVertexNormalInputs(input.normalOS,input.tangentOS);
                o.normalWS=n.normalWS; o.tangentWS=half4(n.tangentWS,input.tangentOS.w*GetOddNegativeScale());
                o.uv=TRANSFORM_TEX(input.uv,_BaseMap);
                return o;
            }
            half4 frag(Varyings input):SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_OpacityMap,sampler_OpacityMap,input.uv).r-_Cutoff);
                half3 tangentNormal=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,input.uv));
                half3 n=normalize(input.normalWS);
                half3 t=normalize(input.tangentWS.xyz);
                half3 b=cross(n,t)*input.tangentWS.w;
                n=normalize(t*tangentNormal.x+b*tangentNormal.y+n*tangentNormal.z);
                half rim=pow(1-saturate(dot(n,GetWorldSpaceNormalizeViewDir(input.positionWS))),3);
                half3 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb*_SurfaceColor.rgb;
                Light main=GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 illumination=half3(.32,.35,.36)+main.color*saturate(dot(n,main.direction))*main.shadowAttenuation;
                #if defined(_ADDITIONAL_LIGHTS)
                uint count=GetAdditionalLightsCount();
                for(uint i=0;i<count;i++)
                {
                    Light light=GetAdditionalLight(i,input.positionWS,half4(1,1,1,1));
                    illumination+=light.color*saturate(dot(n,light.direction))*light.distanceAttenuation*light.shadowAttenuation*.65;
                }
                #endif
                half scan=.97+.03*sin(input.positionWS.y*150-_Time.y*3);
                half3 surface=albedo*illumination*lerp(half3(1,1,1),_BaseColor.rgb,.22);
                return half4(surface*scan+_BaseColor.rgb*(rim*.65+.035),.72+rim*.14);
            }
            ENDHLSL
        }
    }
}
