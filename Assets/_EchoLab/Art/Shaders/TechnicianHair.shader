Shader "EchoLab/TechnicianHair"
{
    Properties
    {
        _BaseMap ("Hair colour", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (.13,.1,.08,1)
        _OpacityMap ("Strand opacity", 2D) = "white" {}
        _Cutoff ("Strand cutoff", Range(0,1)) = .42
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Culling", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_OpacityMap); SAMPLER(sampler_OpacityMap);
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Cutoff;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
            struct V { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float3 normalWS:TEXCOORD1; float2 uv:TEXCOORD2; };
            V vert(A input)
            {
                V o; VertexPositionInputs p=GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS=p.positionCS; o.positionWS=p.positionWS;
                o.normalWS=TransformObjectToWorldNormal(input.normalOS); o.uv=input.uv; return o;
            }
            half4 frag(V input):SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_OpacityMap,sampler_OpacityMap,input.uv).r-_Cutoff);
                half3 n=normalize(input.normalWS);
                Light main=GetMainLight();
                half3 lighting=half3(.28,.3,.32)+main.color*abs(dot(n,main.direction));
                #if defined(_ADDITIONAL_LIGHTS)
                for(uint i=0;i<GetAdditionalLightsCount();i++)
                {
                    Light l=GetAdditionalLight(i,input.positionWS,half4(1,1,1,1));
                    lighting+=l.color*abs(dot(n,l.direction))*l.distanceAttenuation*l.shadowAttenuation;
                }
                #endif
                return half4(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb*_BaseColor.rgb*lighting,1);
            }
            ENDHLSL
        }
    }
}
