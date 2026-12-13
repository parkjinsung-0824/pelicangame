// 바다 거품 제외용: 움직이는 것(펠리컨·생물·물건·배)을 그 물체의 눈 깊이(m)로 그림
// NoFoamMaskFeature 가 _NoFoamMask 텍스처에 그리고, 바다 셰이더(StylizedWater)가 그 자리엔 해안 거품을 안 그림
Shader "Hidden/Pelican/NoFoamMask"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "NoFoamMask"
            ZWrite On
            ZTest LEqual
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float eye : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(w);
                o.eye = -TransformWorldToView(w).z;
                return o;
            }

            float4 frag(Varyings i) : SV_Target { return float4(i.eye, 0, 0, 1); }
            ENDHLSL
        }
    }
    FallBack Off
}
