// 스타일라이즈드 바다 (URP)
// - 굴절: 물 아래 장면(산호·바닥)이 실제로 비쳐 보이고 물결 따라 일렁임
// - 깊이 흡수: 얕은 곳은 맑은 청록, 깊을수록 진한 파랑 (_Clarity 로 투명도 조절)
// - 하늘 반사(프레넬) + 햇빛 반짝임 + 잔물결 노멀 2겹 + 해안 거품 + 물속 빛 무늬(코스틱)
// URP 에셋의 Depth Texture / Opaque Texture 가 켜져 있어야 함
Shader "Pelican/StylizedWater"
{
    Properties
    {
        [Header(Color)]
        _ShallowColor("Shallow Color", Color) = (0.30, 0.90, 0.85, 1)
        _DeepColor("Deep Color", Color) = (0.04, 0.30, 0.55, 1)
        _DepthDistance("Depth Distance (m) - 깊은 색이 되는 깊이", Float) = 7
        _Clarity("Clarity (m) - 이 깊이까지 바닥이 비침", Float) = 5
        _RefractStrength("Refraction", Range(0, 0.1)) = 0.035

        [Header(Waves)]
        _WaveHeight("Wave Height (m)", Float) = 0.12
        _WaveLength("Wave Length (m)", Float) = 9
        _WaveSpeed("Wave Speed", Float) = 1
        _NormalScale("Ripple Size (m)", Float) = 3.5
        _NormalStrength("Ripple Strength", Range(0, 2)) = 0.4

        [Header(Light)]
        _Specular("Sun Glint", Range(0, 4)) = 0.9
        _Smoothness("Glint Sharpness", Range(16, 2048)) = 600
        _ReflectStrength("Sky Reflection", Range(0, 1)) = 0.6

        [Header(Foam)]
        _FoamColor("Foam Color", Color) = (1, 1, 1, 0.9)
        _FoamDistance("Foam Distance (m)", Float) = 0.9

        [Header(Caustics)]
        _CausticStrength("Caustic Strength", Range(0, 2)) = 0.6
        _CausticScale("Caustic Size (m)", Float) = 4
        _CausticDepth("Caustic Max Depth (m)", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            // 움직이는 것(펠리컨·생물·물건·배)이 그려진 자리: 그 물체의 눈 깊이 (NoFoamMaskFeature 가 매 프레임 그림)
            TEXTURE2D(_NoFoamMask);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _DeepColor, _FoamColor;
                float _DepthDistance, _Clarity, _RefractStrength;
                float _WaveHeight, _WaveLength, _WaveSpeed, _NormalScale, _NormalStrength;
                float _Specular, _Smoothness, _ReflectStrength, _FoamDistance;
                float _CausticStrength, _CausticScale, _CausticDepth;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float fog : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
            };

            // 큰 물결 (높이 + 기울기). 예전과 같은 모양 유지
            float3 WaveD(float2 xz)
            {
                float t = _Time.y * _WaveSpeed;
                float k = 6.2831 / max(0.1, _WaveLength);
                float a1 = xz.x * k + t, a2 = xz.y * k * 0.8 + t * 1.3, a3 = (xz.x + xz.y) * k * 1.7 + t * 0.7;
                float h = (sin(a1) * 0.6 + sin(a2) * 0.4 + sin(a3) * 0.25) * _WaveHeight;
                float dx = (cos(a1) * 0.6 * k + cos(a3) * 0.25 * k * 1.7) * _WaveHeight;
                float dz = (cos(a2) * 0.4 * k * 0.8 + cos(a3) * 0.25 * k * 1.7) * _WaveHeight;
                return float3(h, dx, dz);
            }

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float VNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }
            float Ripple(float2 p)
            {
                float t = _Time.y * _WaveSpeed;
                return VNoise(p + float2(t * 0.35, t * 0.2)) * 0.6 + VNoise(p * 2.3 - float2(t * 0.5, -t * 0.4)) * 0.4;
            }
            float2 RippleGrad(float2 p)
            {
                const float e = 0.08;
                float h = Ripple(p);
                return float2(Ripple(p + float2(e, 0)) - h, Ripple(p + float2(0, e)) - h) / e;
            }

            // 물속 빛 무늬
            float Caustic(float2 p)
            {
                float t = _Time.y * 0.5 * _WaveSpeed + 23.0;
                float2 q = fmod(abs(p) * 6.2831, 6.2831) - 250.0;
                float2 i = q; float c = 1.0; const float inten = 0.005;
                [unroll] for (int n = 0; n < 4; n++)
                {
                    float tt = t * (1.0 - (3.5 / float(n + 1)));
                    i = q + float2(cos(tt - i.x) + sin(tt + i.y), sin(tt - i.y) + cos(tt + i.x));
                    c += 1.0 / length(float2(q.x / (sin(i.x + tt) / inten), q.y / (cos(i.y + tt) / inten)));
                }
                c /= 4.0;
                c = 1.17 - pow(c, 1.4);
                return pow(abs(c), 8.0);
            }

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 pW = TransformObjectToWorld(i.positionOS.xyz);
                float3 w = WaveD(pW.xz);
                pW.y += w.x;
                o.positionWS = pW;
                o.normalWS = normalize(float3(-w.y, 1, -w.z));
                o.positionCS = TransformWorldToHClip(pW);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // 노멀: 큰 물결 + 잔물결 2겹 (멀수록 약하게)
                float dist = i.screenPos.w;
                float fade = saturate(1 - dist / 220.0);
                float2 g = RippleGrad(i.positionWS.xz / max(0.1, _NormalScale)) * _NormalStrength * fade;
                float3 n = normalize(i.normalWS + float3(-g.x, 0, -g.y) * 0.35);

                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float2 suv = i.screenPos.xy / i.screenPos.w;

                // 굴절 (물 위에 있는 물체는 굴절에서 제외)
                float2 off = n.xz * _RefractStrength * fade;
                float2 ruv = suv + off;
                float rawR = SampleSceneDepth(ruv);
                float eyeR = LinearEyeDepth(rawR, _ZBufferParams);
                // 굴절해서 가져온 자리가 이 자리 바닥보다 앞에 있는 물체(물에 잠긴 펠리컨 몸 등)면 굴절 안 함
                // (안 그러면 물체 색이 둘레 물에 번져서 몸 테두리를 따라 흰 선이 생김)
                float rawS0 = SampleSceneDepth(suv);
                float eyeS0 = LinearEyeDepth(rawS0, _ZBufferParams);
                if (eyeR < dist || eyeR < eyeS0 - (0.1 + eyeS0 * 0.01)) { ruv = suv; rawR = rawS0; eyeR = eyeS0; }
                float3 scene = SampleSceneColor(ruv);

                // 물 아래 바닥 위치 → 수직 깊이
                #if UNITY_REVERSED_Z
                    float rawForPos = rawR;
                #else
                    float rawForPos = lerp(UNITY_NEAR_CLIP_VALUE, 1, rawR);
                #endif
                float3 bottomWS = ComputeWorldSpacePosition(ruv, rawForPos, UNITY_MATRIX_I_VP);
                float viewDepth = max(0, eyeR - dist);
                bool sky = eyeR > _ProjectionParams.z * 0.98;
                float vDepth = sky ? 1000.0 : max(0, i.positionWS.y - bottomWS.y);
                float depth = sky ? 1000.0 : max(vDepth, viewDepth * 0.35);

                Light L = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = lerp(0.6, 1.0, L.shadowAttenuation);

                // 물속 빛 무늬
                if (!sky)
                {
                    float cz = saturate(1 - vDepth / max(0.1, _CausticDepth)) * saturate(vDepth * 3.0);
                    float2 cp = bottomWS.xz / max(0.1, _CausticScale);
                    float ca = Caustic(cp) + Caustic(cp * 1.37 + 3.1) * 0.6;
                    scene += ca * _CausticStrength * cz * L.color * shadow * fade;
                }

                // 깊이에 따른 흡수
                float trans = exp(-depth / max(0.05, _Clarity));
                float3 bodyCol = lerp(_ShallowColor.rgb, _DeepColor.rgb, saturate(depth / max(0.1, _DepthDistance)));
                float ndl = saturate(dot(n, L.direction)) * 0.4 + 0.6;
                float3 body = bodyCol * (L.color * ndl * shadow + SampleSH(n) * 0.45);
                float3 seen = scene * lerp(float3(1, 1, 1), _ShallowColor.rgb * 1.1, 0.25);
                float3 col = lerp(body, seen, trans);

                // 하늘 반사 + 햇빛 반짝임
                float ndv = saturate(dot(n, v));
                float fres = 0.02 + 0.98 * pow(1 - ndv, 5);
                float3 rd = reflect(-v, n); rd.y = max(rd.y, 0.03); rd = normalize(rd);
                float3 refl = GlossyEnvironmentReflection(rd, 0.08, 1.0);
                col = lerp(col, refl, saturate(fres * _ReflectStrength * 1.6));
                float3 hv = normalize(L.direction + v);
                float spec = pow(saturate(dot(n, hv)), _Smoothness) * _Specular * 2.5 + pow(saturate(dot(n, hv)), 48) * _Specular * 0.08;
                col += spec * L.color * shadow;

                // 해안 거품: 굴절 안 한 바로 그 자리의 바닥으로만 계산 (굴절 때문에 물체 둘레에 흰 테두리가 생기지 않게)
                // 움직이는 것(펠리컨·생물·물건·배)이 물에 잠긴 자리는 거품 없음
                float rawS = SampleSceneDepth(suv);
                float eyeS = LinearEyeDepth(rawS, _ZBufferParams);
                #if UNITY_REVERSED_Z
                    float rawSP = rawS;
                #else
                    float rawSP = lerp(UNITY_NEAR_CLIP_VALUE, 1, rawS);
                #endif
                float3 bottomS = ComputeWorldSpacePosition(suv, rawSP, UNITY_MATRIX_I_VP);
                bool skyS = eyeS > _ProjectionParams.z * 0.98;
                float fDepth = skyS ? 1000.0 : max(max(0, i.positionWS.y - bottomS.y), max(0, eyeS - dist) * 0.35);
                float mk = LOAD_TEXTURE2D(_NoFoamMask, uint2(suv * _ScaledScreenParams.xy)).r;
                bool moving = mk > 0.001 && abs(mk - eyeS) < 0.05 + eyeS * 0.004;
                float shore = (skyS || moving) ? 0 : saturate(1 - fDepth / max(0.01, _FoamDistance));
                float fn = VNoise(i.positionWS.xz * 1.3 + _Time.y * 0.25) * 0.6 + VNoise(i.positionWS.xz * 3.1 - _Time.y * 0.4) * 0.4;
                float band = 0.5 + 0.5 * sin(_Time.y * 1.6 - fDepth * 9.0);
                float foam = smoothstep(0.42, 0.52, shore * (0.75 + 0.35 * band) - fn * 0.45 + 0.12);
                foam = max(foam, smoothstep(0.85, 0.95, shore));
                col = lerp(col, _FoamColor.rgb * (L.color * 0.8 + 0.25), foam * _FoamColor.a);

                col = MixFog(col, i.fog);
                // 물 경계가 바닥과 만나는 곳은 부드럽게
                float edge = sky ? 1 : saturate(viewDepth / 0.06);
                return half4(col, edge);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
