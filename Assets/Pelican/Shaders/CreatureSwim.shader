// 생물 코드 리깅 셰이더 (URP). 정점 이동을 GPU에서 계산해서 CPU 부담이 없음.
// 메시 기준: 머리 = +Z, 위 = +Y, 옆 = X. 동작 종류/세기는 CreatureRig 가 MaterialPropertyBlock 으로 넘겨줌.
Shader "Pelican/CreatureSwim"
{
    Properties
    {
        _BaseMap("Base Map", 2D) = "white" {}
        _BaseColor("Color", Color) = (1,1,1,1)
        _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Strength", Float) = 1
        _AmbientBoost("Ambient", Range(0,2)) = 1
        _Rig("Rig (자동)", Float) = 0
        _BMin("Bounds Min (자동)", Vector) = (-0.5,-0.5,-0.5,0)
        _BMax("Bounds Max (자동)", Vector) = (0.5,0.5,0.5,0)
        _AnimT("Anim Time (자동)", Float) = 0
        _AnimAmp("Anim Amp (자동)", Float) = 0
        _WalkT("Walk Time (자동)", Float) = 0
        _WalkAmp("Walk Amp (자동)", Float) = 0
        _HopAir("Hop Air (자동)", Float) = 0
        _Look("Look yaw/pitch/on (자동)", Vector) = (0,0,0,0)
        _Carry("Carry (자동)", Float) = 0
        _Dead("Wing Fold (자동)", Float) = 0
        _FlyPitch("Fly Pitch rad (자동)", Float) = 0
        _DeadSeed("Dead Seed (자동)", Float) = 0
        _HasLeg("Has Leg Data (자동)", Float) = 0
        _HasPivot("Has Pivot Data (자동)", Float) = 0
        _Peck("Peck (자동)", Float) = 0
        _DTail("Limp Tail (자동)", Vector) = (0,0,0,0)
        _DHead("Limp Head (자동)", Vector) = (0,0,0,0)
        _DLeft("Limp Left (자동)", Vector) = (0,0,0,0)
        _DRight("Limp Right (자동)", Vector) = (0,0,0,0)
        _NeckPivot("Neck Pivot (자동)", Vector) = (0,0,0,0)
        _Spine0("Spine0 (자동)", Vector) = (0,0,0,0)
        _Spine1("Spine1 (자동)", Vector) = (0,0,0,0)
        _Spine2("Spine2 (자동)", Vector) = (0,0,0,0)
        _Spine3("Spine3 (자동)", Vector) = (0,0,0,0)
        _Spine4("Spine4 (자동)", Vector) = (0,0,0,0)
        _Pin("Grip Pin (자동: xyz 물린 곳, w 켜짐)", Vector) = (0,0,0,0)
    }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        float _BumpScale, _AmbientBoost;
        float _Rig, _AnimT, _AnimAmp, _WalkT, _WalkAmp, _HopAir;
        float4 _BMin, _BMax;
        float4 _Spine0, _Spine1, _Spine2, _Spine3, _Spine4;
        float4 _Look, _NeckPivot;
        float _Carry, _Dead, _DeadSeed, _HasLeg, _Peck, _HasPivot, _FlyPitch;
        float4 _DTail, _DHead, _DLeft, _DRight;
        float4 _Pin;
    CBUFFER_END

    // 목 돌려서 바라보기: 목 관절(_NeckPivot) 위쪽·가운데 정점을 yaw/pitch 로 회전
    float3 HeadLook(float3 p)
    {
        if (_Look.z < 0.5) return 0;
        float3 mn = _BMin.xyz, mx = _BMax.xyz;
        float hgt = max(0.001, mx.y - mn.y), wid = max(0.001, mx.x - mn.x);
        float w = saturate((p.y - (_NeckPivot.y - 0.03 * hgt)) / (0.1 * hgt)) * saturate(1 - abs(p.x) / (wid * _NeckPivot.w));
        if (w <= 0) return 0;
        float3 q = p - _NeckPivot.xyz;
        float cy = cos(_Look.x), sy = sin(_Look.x);
        q = float3(q.x * cy + q.z * sy, q.y, -q.x * sy + q.z * cy);
        float cp = cos(_Look.y), spp = sin(_Look.y);
        q = float3(q.x, q.y * cp + q.z * spp, -q.y * spp + q.z * cp);
        return ((_NeckPivot.xyz + q) - p) * w;
    }

    // 래그돌 척추: 꼬리(0)~머리(4) 5마디의 물리 변위를 몸 길이 방향으로 보간
    float3 SpineOffset(float3 p)
    {
        float len = max(0.001, _BMax.z - _BMin.z);
        float f = saturate((p.z - _BMin.z) / len) * 4.0;
        float3 sp[5] = { _Spine0.xyz, _Spine1.xyz, _Spine2.xyz, _Spine3.xyz, _Spine4.xyz };
        int i = min((int)floor(f), 3);
        return lerp(sp[i], sp[i + 1], f - i);
    }

    // ===================== 뼈대식 변형 =====================
    // 모든 움직임을 관절 회전과 길이가 보존되는 호(arc) 휘기로만 만듦 → 많이 움직여도 늘어나거나 접히지 않음
    float3 RotX(float3 q, float a) { float c = cos(a), s = sin(a); return float3(q.x, q.y * c - q.z * s, q.y * s + q.z * c); }
    float3 RotY(float3 q, float a) { float c = cos(a), s = sin(a); return float3(q.x * c + q.z * s, q.y, -q.x * s + q.z * c); }
    float3 RotZ(float3 q, float a) { float c = cos(a), s = sin(a); return float3(q.x * c - q.y * s, q.x * s + q.y * c, q.z); }
    float3 RotAround(float3 p, float3 piv, float3 ang) { float3 q = p - piv; q = RotX(q, ang.x); q = RotY(q, ang.y); q = RotZ(q, ang.z); return piv + q; }

    float BendAng(float sm, float L, float A, float e, float ph, float waves)
    {
        return A * pow(saturate(sm / L), e) * sin(ph - saturate(sm / L) * waves * 6.2831853);
    }

    // 몸통 휘기 (척추): zh 에서 시작해 dirZ 방향(-1 꼬리쪽, +1 앞쪽)으로 갈수록 각도가 커지는 호. 시작점 쪽은 고정.
    // vertical 0 = 좌우, 1 = 위아래. 척추를 따라 길이를 그대로 유지하며 감김
    float3 BendBody(float3 p, float zh, float dirZ, float L, float A, float e, float ph, float waves, float vertical, float cy)
    {
        float s = max(0, (p.z - zh) * dirZ);
        if (s <= 0 || abs(A) < 1e-4) return p;
        float ds = s / 8.0, ca = 0, cb = 0;
        [unroll] for (int i = 0; i < 8; i++)
        {
            float th = BendAng((i + 0.5) * ds, L, A, e, ph, waves);
            ca += sin(th) * ds; cb += cos(th) * ds;
        }
        float thE = BendAng(s, L, A, e, ph, waves);
        float zc = zh + dirZ * cb;
        if (vertical < 0.5)
        {
            float u = p.x;
            return float3(ca + u * cos(thE), p.y, zc - dirZ * u * sin(thE));
        }
        float v = p.y - cy;
        return float3(p.x, cy + ca + v * cos(thE), zc - dirZ * v * sin(thE));
    }

    // 날개·가오리 지느러미: 몸 가장자리(x0)부터 바깥으로 위아래 호
    float3 BendWing(float3 p, float x0, float L, float A, float e, float ph, float waves, float cy)
    {
        float sx = p.x >= 0 ? 1.0 : -1.0;
        float s = max(0, abs(p.x) - x0);
        if (s <= 0 || abs(A) < 1e-4) return p;
        float ds = s / 8.0, ca = 0, cb = 0;
        [unroll] for (int i = 0; i < 8; i++)
        {
            float th = BendAng((i + 0.5) * ds, L, A, e, ph, waves);
            ca += sin(th) * ds; cb += cos(th) * ds;
        }
        float thE = BendAng(s, L, A, e, ph, waves);
        float v = p.y - cy;
        return float3(sx * (x0 + cb - v * sin(thE)), cy + ca + v * cos(thE), p.z);
    }

    float3 Deform(float3 p, float2 leg, float3 piv)
    {
        float t = _AnimT; float amp = min(_AnimAmp, 1.8);
        float walk = min(_WalkAmp, 1.5);
        float3 mn = _BMin.xyz, mx = _BMax.xyz;
        float len = max(0.001, mx.z - mn.z), hgt = max(0.001, mx.y - mn.y), wid = max(0.001, mx.x - mn.x);
        float cy = (mn.y + mx.y) * 0.5, cz = (mn.z + mx.z) * 0.5;
        int rig = (int)round(_Rig);
        leg *= _HasLeg; // 관절 데이터 없는 모델은 무시
        float3 q = p;

        // ---- 1) 관절 다리/팔: 엉덩이·어깨 관절(piv)을 중심으로 회전만 (먼저, 원래 자세 기준) ----
        if (_HasPivot > 0.5 && abs(leg.x) > 0.001)
        {
            float bl = saturate(abs(leg.x) * 3.0);
            float ph = _WalkT + leg.y;
            float sx = p.x >= 0 ? 1.0 : -1.0;
            float3 a3 = 0;
            if (leg.x < 0) { // 팔: 걸을 때 앞뒤로, 물건 들 땐 앞으로 모음
                a3.x = -sin(ph) * 0.45 * walk * (1 - _Carry) - 1.0 * _Carry;
                a3.z = -sx * 0.35 * _Carry;
            } else if (rig == 8) { // 개구리 점프: 뒷다리 뒤로 쭉, 앞다리 앞으로
                float zn = (p.z - mn.z) / len;
                a3.x = (zn < 0.5 ? 0.9 : -0.6) * _HopAir;
            } else if (rig == 5) { // 게·가재 다리: 앞뒤 + 들기
                a3.y = sx * sin(ph) * 0.3 * walk;
                a3.z = sx * max(0, cos(ph)) * 0.35 * walk;
            } else { // 일반 다리: 엉덩이에서 앞뒤로 휘두르기
                a3.x = -sin(ph) * 0.5 * walk;
            }
            q = lerp(q, RotAround(q, piv, a3), bl);
        }

        // ---- 2) 몸 종류별 ----
        if (rig == 0) { // 물고기: 머리 고정, 꼬리로 갈수록 크게 휘며 헤엄
            q = BendBody(q, mx.z, -1, len, clamp(0.22 * amp, -0.45, 0.45), 1.3, t * 7, 0.8, 0, cy);
        } else if (rig == 2) { // 장어: S자
            q = BendBody(q, mx.z, -1, len, clamp(0.35 * amp, -0.6, 0.6), 0.5, t * 5, 1.4, 0, cy);
        } else if (rig == 3) { // 고래: 꼬리 위아래
            q = BendBody(q, mx.z - 0.3 * len, -1, 0.7 * len, clamp(0.3 * amp, -0.5, 0.5), 1.6, t * 3.5, 0.5, 1, cy);
        } else if (rig == 1) { // 가오리: 양 날개 물결 + 꼬리
            q = BendWing(q, wid * 0.12, wid * 0.38, clamp(0.5 * amp, -0.7, 0.7), 1.2, t * 4 - (mx.z - p.z) / len * 3, 0, cy);
            q = BendBody(q, mn.z + 0.4 * len, -1, 0.4 * len, clamp(0.3 * amp, -0.5, 0.5), 1.5, t * 4, 0.4, 0, cy);
        } else if (rig == 9) { // 새
            float fa = amp * 1.35;
            float st = sin(t * 11); st = st > 0 ? st : st * 0.65;
            // 머리·목 (회전)
            float headW = saturate((p.y - (mn.y + 0.6 * hgt)) / (0.12 * hgt)) * saturate(1 - abs(p.x) / (wid * 0.18)) * saturate((p.z - (mn.z + 0.45 * len)) / (0.15 * len));
            float3 neck = float3(0, mn.y + 0.62 * hgt, mn.z + 0.55 * len);
            float flyF = saturate(_FlyPitch / 0.85);
            float pitch = (sin(t * 6 + 0.6) * 0.06 + sin(t * 1.3) * 0.04) * amp + _Peck * 0.6;
            float yaw = (sin(t * 0.7) * 0.25 + sin(t * 1.9 + 0.5) * 0.1) * min(amp, 1);
            // 날 때: 고개를 들어 앞을 보고, 천천히 두리번 (CreatureRig 의 눈 위치 계산과 같은 식)
            pitch += (-0.6 + sin(t * 0.9) * 0.06) * flyF;
            yaw += (sin(t * 0.5) * 0.22 + sin(t * 1.3 + 1.1) * 0.06) * flyF;
            q = lerp(q, RotAround(q, neck, float3(pitch, yaw, 0)), headW);
            // 다리: 엉덩이에서 뒤로 접고 대롱대롱
            float legW = saturate((mn.y + 0.32 * hgt - p.y) / (0.22 * hgt)) * saturate(1 - abs(p.x) / (wid * 0.22));
            // 다리: 날 때는 바람에 살짝 흔들리고 날갯짓에 맞춰 까딱
            float legSway = (sin(t * 1.7) * 0.12 + sin(t * 11 + 0.8) * 0.1 * min(fa, 1.0)) * flyF;
            q = lerp(q, RotAround(q, float3(0, mn.y + 0.34 * hgt, cz), float3(-0.3 * min(fa, 1.5) * (1 - flyF) - sin(t * 3) * 0.15 * amp * (1 - flyF) + legSway, 0, 0)), legW);
            // 날 때는 다리를 몸 뒤쪽으로 접어 붙임 (꼬리 깃털은 넓게 서서히 덜 꺾임 → 찢어짐 없음)
            if (_FlyPitch > 1e-4)
            {
                float legOnly = legW * smoothstep(mn.z + 0.12 * len, mn.z + 0.5 * len, p.z);
                float tuck = 1.0 * saturate(_FlyPitch / 0.85) * legOnly;
                q = RotAround(q, float3(0, mn.y + 0.34 * hgt, cz), float3(tuck, 0, 0));
            }
            // 꼬리
            float tailW = saturate((mn.z + 0.3 * len - p.z) / (0.15 * len)) * saturate(1 - abs(p.x) / (wid * 0.2));
            q = lerp(q, RotAround(q, float3(0, cy, mn.z + 0.3 * len), float3(sin(t * 11 + 1) * 0.1 * min(amp, 1.2), 0, 0)), tailW);
            // 날개 접기 (죽음·물림·땅에 있을 때): 어깨에서 몸통 뒤쪽으로 접음 (T자로 쫙 펴진 인형 모양 방지). 좌우 접힌 정도가 살짝 다름
            if (_Dead > 0.001)
            {
                float sxd = p.x >= 0 ? 1.0 : -1.0;
                float wingF = smoothstep(wid * 0.06, wid * 0.22, abs(p.x));
                float rnd = frac(sin(_DeadSeed * 12.9898 + sxd * 78.233) * 43758.5453);
                float fold = _Dead * (1.05 + 0.35 * rnd) * wingF;
                float3 sh = float3(sxd * wid * 0.07, cy, cz + 0.08 * len);
                q = RotAround(q, sh, float3(0, sxd * fold, -sxd * 0.25 * fold));
            }
            // 하늘을 날 때: 서 있는 모델을 앞으로 눕혀 몸을 수평으로 (머리는 앞, 엉덩이·다리는 뒤로)
            if (abs(_FlyPitch) > 1e-4) q = RotAround(q, float3(0, cy, cz), float3(_FlyPitch, 0, 0));
            // 날갯짓 (어깨에서 호로 휨, 끝이 살짝 늦게) — 눕힌 몸 기준 위아래
            float d = p.x < 0 ? _DLeft.y : _DRight.y;
            float aw = clamp(0.85 * fa * st, -1.2, 1.2) + clamp(d * 2.0 / (wid * 0.42), -1.0, 1.0);
            q = BendWing(q, wid * 0.08, wid * 0.42, aw, 1.0, 1.5708, 0.08, cy);
        } else if (rig == 4) { // 두족류
            if (len > 1.5 * max(hgt, wid)) {
                // 오징어: 앞쪽 다리들이 호로 흐느적
                float z0 = mx.z - 0.35 * len;
                q = BendBody(q, z0, 1, 0.35 * len, clamp(0.45 * amp, -0.8, 0.8), 1.2, t * 5, 0.6, 0, cy);
                q = BendBody(q, z0, 1, 0.35 * len, clamp(0.35 * amp, -0.6, 0.6), 1.2, t * 4 + 1.3, 0.6, 1, cy);
            } else if (leg.x > 0.001) {
                // 문어 다리 (뼈대식 호)
                float tw = leg.x, ang = leg.y;
                float2 c2 = (mn.xz + mx.xz) * 0.5;
                float2 rd = float2(cos(ang), sin(ang)), tg = float2(-rd.y, rd.x);
                float r0 = 0.18;
                float2 qq = p.xz - c2;
                float sAl = max(0, dot(qq, rd) - r0), uSd = dot(qq, tg);
                float Lt = max(0.05, max(wid, len) * 0.5 - r0);
                float ampC = min(amp, 1.4);
                float A1 = clamp(ampC * 0.9 * (sin(t * 2.4 + ang * 2.0) + 0.3 * sin(t * 3.7 + ang * 5.0)), -1.2, 1.2);
                float A2 = clamp(ampC * 0.3 * sin(t * 1.5 + ang * 3.0), -0.45, 0.45);
                float kh = A1 / Lt, th = kh * sAl;
                float along = abs(kh) > 1e-4 ? sin(th) / kh : sAl;
                float sideO = abs(kh) > 1e-4 ? (1 - cos(th)) / kh : 0;
                float2 tg2 = -rd * sin(th) + tg * cos(th);
                float2 base = c2 + rd * r0;
                float2 xz = base + rd * along + tg * sideO + tg2 * uSd;
                float rootY = mn.y + 0.35 * hgt;
                float hh = dot(xz - base, rd), ww = dot(xz - base, tg), vv = p.y - rootY;
                float cA = cos(A2), sA = sin(A2);
                float3 np = float3(0, rootY + hh * sA + vv * cA, 0);
                np.xz = base + rd * (hh * cA - vv * sA) + tg * ww;
                q = lerp(q, np, saturate(tw * 6.0));
            }
        } else if (rig == 5) { // 갑각류: 집게 관절 회전 (들었다 내리기, 벌렸다 오므리기)
            float front = saturate((p.z - (mx.z - 0.3 * len)) / (0.3 * len));
            float clawSide = saturate((abs(p.x) - wid * 0.22) / (wid * 0.15)) * saturate((mn.y + hgt * 0.75 - p.y) / (hgt * 0.2));
            float cw = front * clawSide;
            if (cw > 0) {
                float sx = p.x >= 0 ? 1.0 : -1.0;
                float lift = pow(saturate(sin(t * 2.2)), 3);
                float snip = pow(abs(sin(t * 6)), 6);
                float a = min(amp, 1.3);
                float3 cp = float3(sx * wid * 0.22, mn.y + 0.5 * hgt, mx.z - 0.3 * len);
                q = lerp(q, RotAround(q, cp, float3(-(0.4 * lift + 0.08 * snip) * a, sx * (0.2 * sin(t * 2.2 + 1.0) - 0.12 * snip) * a, 0)), cw);
            }
        } else if (rig == 6) {
            if (hgt > len * 0.9) {
                // 서서 걷는 수달: 꼬리만 호로 살랑 (몸 뒤뚱은 CreatureRig 가 몸 전체를 기울임)
                float tailMask = saturate((mn.y + 0.45 * hgt - p.y) / (0.1 * hgt));
                float3 tb = BendBody(q, mn.z + 0.4 * len, -1, 0.6 * len, clamp(0.6 * max(amp, walk), -0.8, 0.8), 1.4, t * 3, 0.5, 0, cy);
                q = lerp(q, tb, tailMask);
            } else {
                // 악어: 걸을 때 몸통 S자
                q = BendBody(q, mx.z - 0.2 * len, -1, 0.8 * len, clamp(0.25 * walk, -0.4, 0.4), 0.8, _WalkT, 0.9, 0, cy);
            }
        } else if (rig == 7) { // 거북이: 목 관절 회전
            float head = saturate((p.z - (mx.z - 0.25 * len)) / (0.1 * len));
            q = lerp(q, RotAround(q, float3(0, cy, mx.z - 0.25 * len), float3(-(sin(t * 2.5) * 0.15 * min(amp, 1.3) + sin(_WalkT) * 0.1 * walk), 0, 0)), head);
        }

        // ---- 3) 시체 축 처짐: 몸 가운데 기준 꼬리 쪽이 중력·관성 방향으로 호로 휘어짐 (머리 고정) ----
        if (_Pin.w > 0.5 && rig != 4) {
            // 부리에 물려 있음: 문 곳(_Pin.z)은 고정, 거기서 꼬리 쪽·머리 쪽이 각각 호로 축 늘어짐 (허리·목이 휨)
            float Lt = _Pin.z - mn.z, Lh = mx.z - _Pin.z;
            float Dt = max(Lt, 0.5 * len), Dh = max(Lh, 0.5 * len); // 짧은 쪽(문 곳 너머 끝부분)은 조금만 휨 → 꼬리·머리 끝이 말리지 않게
            if (Lt > 0.05 * len) {
                q = BendBody(q, _Pin.z, -1, Lt, clamp(_DTail.y * 2.0 / Dt, -1.4, 1.4), 1.0, 1.5708, 0, 1, cy);
                q = BendBody(q, _Pin.z, -1, Lt, clamp(_DTail.x * 2.0 / Dt, -1.4, 1.4), 1.0, 1.5708, 0, 0, cy);
            }
            if (Lh > 0.05 * len) {
                q = BendBody(q, _Pin.z, 1, Lh, clamp(_DHead.y * 2.0 / Dh, -1.4, 1.4), 1.0, 1.5708, 0, 1, cy);
                q = BendBody(q, _Pin.z, 1, Lh, clamp(_DHead.x * 2.0 / Dh, -1.4, 1.4), 1.0, 1.5708, 0, 0, cy);
            }
        } else if (abs(_DTail.x) + abs(_DTail.y) > 1e-5 && rig != 4) {
            float aV = clamp(_DTail.y * 4.0 / len, -1.1, 1.1);
            float aH = clamp(_DTail.x * 4.0 / len, -1.1, 1.1);
            q = BendBody(q, cz, -1, len * 0.5, aV, 1.0, 1.5708, 0, 1, cy);
            q = BendBody(q, cz, -1, len * 0.5, aH, 1.0, 1.5708, 0, 0, cy);
        }
        // 걸을 때 몸 전체 들썩 (통째로)
        q.y += abs(sin(_WalkT)) * 0.045 * hgt * _WalkAmp;
        return q;
    }

    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; float2 leg : TEXCOORD1; float3 piv : TEXCOORD2; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float4 tangentWS : TEXCOORD2; float3 positionWS : TEXCOORD3; float fog : TEXCOORD4; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 p = Deform(i.positionOS.xyz, i.leg, i.piv);
                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.tangentWS = float4(TransformObjectToWorldDir(i.tangentOS.xyz), i.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                float3 nT = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                float3 n0 = normalize(i.normalWS);
                float3 tg = normalize(i.tangentWS.xyz);
                float3 bt = cross(n0, tg) * i.tangentWS.w;
                float3 n = normalize(mul(nT, float3x3(tg, bt, n0)));
                Light L = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half ndl = saturate(dot(n, L.direction));
                half3 col = c.rgb * (L.color * ndl * L.shadowAttenuation + SampleSH(n) * _AmbientBoost);
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 leg : TEXCOORD1; float3 piv : TEXCOORD2; };
            float4 vert(Attributes i) : SV_POSITION
            {
                float3 p = Deform(i.positionOS.xyz, i.leg, i.piv);
                float3 pW = TransformObjectToWorld(p);
                float3 nW = TransformObjectToWorldNormal(i.normalOS);
                float4 cs = TransformWorldToHClip(ApplyShadowBias(pW, nW, _LightDirection));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return cs;
            }
            half4 frag() : SV_Target { return 0; }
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
            struct Attributes { float4 positionOS : POSITION; float2 leg : TEXCOORD1; float3 piv : TEXCOORD2; };
            float4 vert(Attributes i) : SV_POSITION { return TransformObjectToHClip(Deform(i.positionOS.xyz, i.leg, i.piv)); }
            half frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
