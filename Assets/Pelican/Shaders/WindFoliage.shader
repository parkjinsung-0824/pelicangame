// 풀·야자잎이 바람에 살랑이는 셰이더 (URP). 위쪽(높은 정점)일수록 많이 흔들림. 그림자도 흔들림에 맞춰 드리움
Shader "Pelican/WindFoliage"
{
    Properties
    {
        _BaseMap("Base Map", 2D) = "white" {}
        _BaseColor("Color", Color) = (1,1,1,1)
        _WindStrength("Wind Strength (m)", Float) = 0.15
        _WindSpeed("Wind Speed", Float) = 1.6
        _WindScale("Wind Wave Scale", Float) = 0.12
        _SwayHeight("Sway Height (m)", Float) = 0.9
        _AmbientBoost("Ambient", Range(0,2)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _WindStrength, _WindSpeed, _WindScale, _SwayHeight, _AmbientBoost;
        CBUFFER_END

        // 바람 흔들림 (월드 좌표)
        float3 WindSway(float3 positionOS)
        {
            float3 pW = TransformObjectToWorld(positionOS);
            float3 originW = TransformObjectToWorld(float3(0, 0, 0));
            float h = saturate((pW.y - originW.y) / max(0.001, _SwayHeight));
            h *= h;
            float t = _Time.y * _WindSpeed + dot(originW.xz, float2(_WindScale, _WindScale * 0.7));
            float2 sway = float2(sin(t) + sin(t * 2.3 + pW.x * 0.5) * 0.3, sin(t * 0.73 + 1.3) * 0.5);
            pW.xz += sway * _WindStrength * h;
            return pW;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; float fog : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                float3 pW = WindSway(i.positionOS.xyz);
                o.positionWS = pW;
                o.positionCS = TransformWorldToHClip(pW);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                if (dot(n, v) < 0) n = -n; // 양면
                Light L = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half ndl = saturate(dot(n, L.direction)) * 0.7 + 0.3;
                half3 col = c.rgb * (L.color * ndl * lerp(0.45, 1.0, L.shadowAttenuation) + SampleSH(n) * _AmbientBoost);
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }

        // 그림자 드리우기
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vertS
            #pragma fragment fragS
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;

            struct AttributesS { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };

            float4 vertS(AttributesS i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 pW = WindSway(i.positionOS.xyz);
                float3 nW = TransformObjectToWorldNormal(i.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - pW);
            #else
                float3 lightDir = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(pW, nW, lightDir));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return cs;
            }
            half4 fragS() : SV_Target { return 0; }
            ENDHLSL
        }

        // 깊이 (물 굴절·깊이 효과에 풀도 들어가게)
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vertD
            #pragma fragment fragD
            #pragma multi_compile_instancing
            struct AttributesD { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 vertD(AttributesD i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                return TransformWorldToHClip(WindSway(i.positionOS.xyz));
            }
            half4 fragD(float4 pos : SV_POSITION) : SV_Target { return pos.z; }
            ENDHLSL
        }
    }
    FallBack Off
}
