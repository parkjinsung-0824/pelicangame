// 바다 전체 기본 모래 바닥. 섬 근처에서는 섬 밑바닥까지 자연스럽게 올라옴 (SeaFloor.cs 가 섬 목록을 넘겨줌)
Shader "Pelican/SeaFloor"
{
    Properties
    {
        _BaseMap("Sand", 2D) = "white" {}
        _Color("Tint", Color) = (1, 1, 1, 1)
        _Tiling("Tiling (m)", Float) = 6
        _MossColor("Moss Color", Color) = (0.22, 0.42, 0.24, 1)
        _MossColor2("Moss Color 2", Color) = (0.36, 0.52, 0.26, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Floor"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float _Tiling; float4 _BaseMap_ST; half4 _MossColor, _MossColor2;
            CBUFFER_END
            float4 _SeaIslands[32]; // x, z, 반지름, 섬 밑바닥 y
            float _SeaIslandCount, _SeaFloorRamp; float4 _SeaFloorParams;

            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float fog : TEXCOORD1; };

            float Hash(float2 q)
            {
                float3 p3 = frac(float3(q.x, q.y, q.x) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }
            float Noise(float2 q)
            {
                float2 i = floor(q), f = q - i;
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }
            float FloorY(float2 xz, float unused)
            {
                float4 P = _SeaFloorParams; // 해수면, 얕은 깊이, 깊은 깊이, 지역 크기
                float s = max(1, P.w);
                float n1 = Noise(xz / s + float2(17.3, -41.7)) * 0.65 + Noise(xz / (s * 0.45) + float2(-7.1, 3.9)) * 0.35;
                float t = smoothstep(0, 1, saturate((n1 - 0.3) / 0.4));
                float depth = lerp(P.y, P.z, t) + (Noise(xz / 22 + float2(5.5, 9.1)) - 0.5) * 1.2;
                float h = P.x - max(1.2, depth);
                float b = h;
                int n = (int)_SeaIslandCount;
                for (int i = 0; i < n; i++)
                {
                    float4 si = _SeaIslands[i];
                    float tt = 1 - smoothstep(0, 1, saturate((distance(xz, si.xy) - si.z) / max(0.01, _SeaFloorRamp)));
                    h = max(h, lerp(b, si.w + 0.4, tt * tt * (3 - 2 * tt)));
                }
                return h;
            }

            V vert(A i)
            {
                V o;
                float3 p = TransformObjectToWorld(i.positionOS.xyz);
                p.y = FloorY(p.xz, p.y);
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(cross(ddy(i.positionWS), ddx(i.positionWS)));
                if (n.y < 0) n = -n;
                float2 uv = i.positionWS.xz / max(0.1, _Tiling);
                half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                c *= lerp(0.92, 1.08, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * 0.13 + 0.37).r);
                c *= _Color.rgb;
                // 이끼 덮인 곳 (SeaFloor.cs MossMask 와 같은 계산)
                float m = Noise(i.positionWS.xz / 38 + float2(-3.7, 12.9)) * 0.7 + Noise(i.positionWS.xz / 9 + float2(8.2, -1.3)) * 0.3;
                float moss = smoothstep(0.56, 0.64, m);
                float edge = smoothstep(0.50, 0.58, m) - moss;
                float tuft = Noise(i.positionWS.xz * 1.7);
                half3 mc = lerp(_MossColor.rgb, _MossColor2.rgb, tuft);
                c = lerp(c, mc, saturate(moss * (0.75 + 0.25 * tuft) + edge * 0.35 * tuft));
                Light L = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float ndl = saturate(dot(n, L.direction));
                float3 rgb = c * (L.color * ndl * lerp(0.5, 1, L.shadowAttenuation) + SampleSH(n));
                rgb = MixFog(rgb, i.fog);
                return half4(rgb, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float _Tiling; float4 _BaseMap_ST; half4 _MossColor, _MossColor2;
            CBUFFER_END
            float4 _SeaIslands[32]; float _SeaIslandCount, _SeaFloorRamp; float4 _SeaFloorParams;
            float Hash(float2 q)
            {
                float3 p3 = frac(float3(q.x, q.y, q.x) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }
            float Noise(float2 q)
            {
                float2 i = floor(q), f = q - i;
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }
            float FloorY(float2 xz, float unused)
            {
                float4 P = _SeaFloorParams; // 해수면, 얕은 깊이, 깊은 깊이, 지역 크기
                float s = max(1, P.w);
                float n1 = Noise(xz / s + float2(17.3, -41.7)) * 0.65 + Noise(xz / (s * 0.45) + float2(-7.1, 3.9)) * 0.35;
                float t = smoothstep(0, 1, saturate((n1 - 0.3) / 0.4));
                float depth = lerp(P.y, P.z, t) + (Noise(xz / 22 + float2(5.5, 9.1)) - 0.5) * 1.2;
                float h = P.x - max(1.2, depth);
                float b = h;
                int n = (int)_SeaIslandCount;
                for (int i = 0; i < n; i++)
                {
                    float4 si = _SeaIslands[i];
                    float tt = 1 - smoothstep(0, 1, saturate((distance(xz, si.xy) - si.z) / max(0.01, _SeaFloorRamp)));
                    h = max(h, lerp(b, si.w + 0.4, tt * tt * (3 - 2 * tt)));
                }
                return h;
            }

            float4 vert(float4 pos : POSITION) : SV_POSITION { float3 p = TransformObjectToWorld(pos.xyz); p.y = FloorY(p.xz, p.y); return TransformWorldToHClip(p); }
            float frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float _Tiling; float4 _BaseMap_ST; half4 _MossColor, _MossColor2;
            CBUFFER_END
            float4 _SeaIslands[32]; float _SeaIslandCount, _SeaFloorRamp; float4 _SeaFloorParams;
            float Hash(float2 q)
            {
                float3 p3 = frac(float3(q.x, q.y, q.x) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }
            float Noise(float2 q)
            {
                float2 i = floor(q), f = q - i;
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }
            float FloorY(float2 xz, float unused)
            {
                float4 P = _SeaFloorParams; // 해수면, 얕은 깊이, 깊은 깊이, 지역 크기
                float s = max(1, P.w);
                float n1 = Noise(xz / s + float2(17.3, -41.7)) * 0.65 + Noise(xz / (s * 0.45) + float2(-7.1, 3.9)) * 0.35;
                float t = smoothstep(0, 1, saturate((n1 - 0.3) / 0.4));
                float depth = lerp(P.y, P.z, t) + (Noise(xz / 22 + float2(5.5, 9.1)) - 0.5) * 1.2;
                float h = P.x - max(1.2, depth);
                float b = h;
                int n = (int)_SeaIslandCount;
                for (int i = 0; i < n; i++)
                {
                    float4 si = _SeaIslands[i];
                    float tt = 1 - smoothstep(0, 1, saturate((distance(xz, si.xy) - si.z) / max(0.01, _SeaFloorRamp)));
                    h = max(h, lerp(b, si.w + 0.4, tt * tt * (3 - 2 * tt)));
                }
                return h;
            }

            struct V2 { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            V2 vert(float4 pos : POSITION) { V2 o; float3 p = TransformObjectToWorld(pos.xyz); p.y = FloorY(p.xz, p.y); o.positionWS = p; o.positionCS = TransformWorldToHClip(p); return o; }
            half4 frag(V2 i) : SV_Target
            {
                float3 n = normalize(cross(ddy(i.positionWS), ddx(i.positionWS))); if (n.y < 0) n = -n;
                return half4(NormalizeNormalPerPixel(n), 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
