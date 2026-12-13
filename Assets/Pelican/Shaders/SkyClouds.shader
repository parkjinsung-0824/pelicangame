// 하늘에 그려지는 구름 (셰이더). 카메라를 감싸는 큰 구 안쪽에 노이즈로 구름을 그림 → 하늘(스카이박스) 위에 살짝 얹힘
Shader "Pelican/SkyClouds"
{
    Properties
    {
        _Cover("Cover (클수록 구름 적음)", Range(0, 1)) = 0.6
        _Softness("Softness", Range(0.01, 0.5)) = 0.22
        _Scale("Scale (클수록 구름 작음)", Float) = 1.2
        _Wind("Wind (x,y) 흐르는 속도", Vector) = (0.006, 0.003, 0, 0)
        _Opacity("Opacity", Range(0, 1)) = 0.85
        _CloudColor("Cloud Color", Color) = (1, 1, 1, 1)
        _ShadeColor("Shade Color", Color) = (0.78, 0.85, 0.93, 1)
        _HorizonFade("Horizon Fade", Range(0.01, 0.6)) = 0.25
        _Radius("Dome Radius (m, 카메라 시야 거리보다 작게)", Float) = 450
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-50" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "SkyClouds"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Front
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Cover, _Softness, _Scale, _Opacity, _HorizonFade, _Radius;
                float4 _Wind;
                half4 _CloudColor, _ShadeColor;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            V vert(A i)
            {
                V o;
                float3 d = normalize(i.positionOS.xyz);
                float3 pW = GetCameraPositionWS() + d * _Radius; // 항상 카메라를 감쌈
                o.positionCS = TransformWorldToHClip(pW);
                o.dir = d;
                return o;
            }

            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), u.x), u.y);
            }
            float fbm(float2 p)
            {
                float v = 0, a = 0.5;
                for (int k = 0; k < 5; k++) { v += a * noise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return v;
            }

            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                if (d.y <= 0.0) discard;
                float2 uv = d.xz / (d.y + 0.12) * _Scale + _Time.y * _Wind.xy; // 하늘 평면에 투영
                float n = fbm(uv);
                float dens = smoothstep(_Cover, _Cover + _Softness, n);
                dens *= smoothstep(0.0, _HorizonFade, d.y); // 지평선 근처는 사라짐
                if (dens <= 0.001) discard;
                // 해 쪽은 밝게, 두꺼운 곳 아래는 살짝 그늘
                Light L = GetMainLight();
                float sun = saturate(dot(d, L.direction)) * 0.25;
                float thick = saturate((n - _Cover) / max(0.01, _Softness * 2.0));
                half3 c = lerp(_CloudColor.rgb, _ShadeColor.rgb, thick * 0.6) + sun;
                return half4(saturate(c), dens * _Opacity);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
