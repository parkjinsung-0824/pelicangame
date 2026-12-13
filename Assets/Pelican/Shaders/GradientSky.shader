// 하늘(스카이박스): 위·지평선·아래 색 그라데이션 + 해. 지평선 색을 직접 정할 수 있음
Shader "Pelican/GradientSky"
{
    Properties
    {
        _ZenithColor("Zenith (하늘 꼭대기)", Color) = (0.20, 0.42, 0.88, 1)
        _HorizonColor("Horizon (지평선)", Color) = (0.62, 0.80, 0.98, 1)
        _GroundColor("Below Horizon (지평선 아래)", Color) = (0.55, 0.72, 0.92, 1)
        _Exponent("Gradient Sharpness", Range(0.1, 4)) = 0.55
        _HorizonWidth("Horizon Band", Range(0.001, 0.5)) = 0.08
        _SunColor("Sun Color", Color) = (1, 0.97, 0.9, 1)
        _SunSize("Sun Size", Range(0.0005, 0.05)) = 0.006
        _SunGlow("Sun Glow", Range(0, 2)) = 0.35
        _Exposure("Exposure", Range(0, 3)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half4 _ZenithColor, _HorizonColor, _GroundColor, _SunColor;
            float _Exponent, _HorizonWidth, _SunSize, _SunGlow, _Exposure;
            float4 _MainLightPosition;
            struct A { float4 vertex : POSITION; };
            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(A i) { V o; o.pos = UnityObjectToClipPos(i.vertex); o.dir = i.vertex.xyz; return o; }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = saturate(d.y);
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(up, _Exponent));
                half3 below = lerp(_HorizonColor.rgb, _GroundColor.rgb, saturate(-d.y / _HorizonWidth));
                half3 c = d.y >= 0 ? sky : below;
                float3 L = normalize(_MainLightPosition.xyz);
                float sd = dot(d, L);
                float disk = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.6, sd);
                float glow = pow(saturate(sd), 64.0) * _SunGlow;
                c += _SunColor.rgb * (disk * 4.0 + glow);
                return half4(c * _Exposure, 1);
            }
            ENDCG
        }
    }
    FallBack Off
}
