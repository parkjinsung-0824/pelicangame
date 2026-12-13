#ifndef PELICAN_ISLAND_DETAIL_INCLUDED
#define PELICAN_ISLAND_DETAIL_INCLUDED

// Main island surface.
// The painted base texture decides WHERE sand / grass / rock are (by colour).
// Grass: stylized variation on the painted green.
// Sand / Rock: island 1 (NPC island) textures, tiled in world space at island 1's texel density
//              (hex-tiled so the repeat is not visible), triplanar so cliffs don't stretch.
// Grass <-> sand border is softened a little with a ragged edge.

// ---------------------------------------------------------------- noise helpers
float IslHash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float2 IslHash22(float2 p)
{
    float n = IslHash21(p);
    return float2(n, IslHash21(p + n + 17.17));
}

float IslNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = IslHash21(i);
    float b = IslHash21(i + float2(1, 0));
    float c = IslHash21(i + float2(0, 1));
    float d = IslHash21(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y) * 2.0 - 1.0; // -1..1
}

float IslFbm(float2 p)
{
    float v = IslNoise(p) * 0.6;
    v += IslNoise(p * 2.03 + 11.7) * 0.28;
    v += IslNoise(p * 4.11 - 5.3) * 0.12;
    return v; // ~ -1..1
}

// Voronoi: returns (F1, F2-F1 edge distance, cell random)
float3 IslVoronoi(float2 x)
{
    float2 i = floor(x);
    float2 f = frac(x);
    float f1 = 8.0, f2 = 8.0;
    float id = 0;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int xx = -1; xx <= 1; xx++)
    {
        float2 g = float2(xx, y);
        float2 o = IslHash22(i + g);
        float2 r = g + o - f;
        float d = dot(r, r);
        if (d < f1) { f2 = f1; f1 = d; id = IslHash21(i + g + 3.7); }
        else if (d < f2) { f2 = d; }
    }
    f1 = sqrt(f1); f2 = sqrt(f2);
    return float3(f1, f2 - f1, id);
}

// Short tapered brush strokes (grass tufts seen from above). x = mask, y = tone (-1 dark / +1 light)
float2 IslGrassStrokes(float2 p, float cell, float seed)
{
    float2 g = p / cell;
    float2 i = floor(g);
    float2 f = frac(g);
    float aa = max(fwidth(g.x), fwidth(g.y)) * 1.2 + 1e-4;
    float mask = 0, tone = 0;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int xx = -1; xx <= 1; xx++)
    {
        float2 n = float2(xx, y);
        float2 h = IslHash22(i + n + seed);
        float2 c = n + 0.2 + 0.6 * h;
        float2 d = f - c;
        float ang = 0.55 + (h.x - 0.5) * 1.1;          // mostly one brush direction, with jitter
        float s, co; sincos(ang, s, co);
        float2 r = float2(co * d.x - s * d.y, s * d.x + co * d.y);
        float len = 0.55 + 0.3 * h.y;
        float t = saturate(r.y / len + 0.5);            // 0 root .. 1 tip
        float w = 0.06 * (1.0 - t) + 0.006;
        float inLen = smoothstep(-aa, aa, len * 0.5 - abs(r.y));
        float m = smoothstep(w + aa, w - aa, abs(r.x)) * inLen;
        if (m > mask) { mask = m; tone = (IslHash21(i + n + seed + 9.1) > 0.45) ? -1.0 : 1.0; }
    }
    return float2(mask, tone);
}

// Region weights from the painted colour (x grass, y sand, z rock)
float3 IslRegions(half3 albedoLinear)
{
    float3 s = LinearToSRGB(saturate(albedoLinear));
    float grass = saturate((s.g - max(s.r, s.b)) * 9.0);
    float warm = s.r - s.b;
    float sand = saturate((warm - 0.15) * 9.0) * saturate((s.r - 0.45) * 6.0) * (1.0 - grass);
    float rock = saturate(1.0 - grass - sand);
    return float3(grass, sand, rock);
}


TEXTURE2D(_SandMap);        SAMPLER(sampler_SandMap);
TEXTURE2D(_SandNormal);     SAMPLER(sampler_SandNormal);
TEXTURE2D(_RockMap);        SAMPLER(sampler_RockMap);
TEXTURE2D(_RockNormal);     SAMPLER(sampler_RockNormal);

// ---------------------------------------------------------------- hex tiling (no visible repeat)
void IslTriGrid(float2 uv, out float3 w, out float2 v1, out float2 v2, out float2 v3)
{
    uv *= 3.4641016;
    float2 sk = float2(uv.x, -0.57735027 * uv.x + 1.15470054 * uv.y);
    float2 b = floor(sk);
    float3 t = float3(frac(sk), 0);
    t.z = 1.0 - t.x - t.y;
    float s = step(0.0, -t.z);
    float s2 = 2.0 * s - 1.0;
    w = float3(-t.z * s2, s - t.y * s2, s - t.x * s2);
    v1 = b + float2(s, s);
    v2 = b + float2(s, 1.0 - s);
    v3 = b + float2(1.0 - s, s);
}

float2 IslHexOfs(float2 v)
{
    return frac(sin(float2(dot(v, float2(127.1, 311.7)), dot(v, float2(269.5, 183.3)))) * 43758.5453);
}

// colour (rgb) + tangent-space normal xy, variance preserving blend
void IslHexSample(TEXTURE2D_PARAM(ct, cs), TEXTURE2D_PARAM(nt, ns), float2 uv, half3 meanCol,
                  out half3 col, out half2 nxy)
{
    float2 dx = ddx(uv), dy = ddy(uv);
    float3 w; float2 v1, v2, v3;
    IslTriGrid(uv, w, v1, v2, v3);
    w = w * w; w /= (w.x + w.y + w.z);
    float2 o1 = IslHexOfs(v1), o2 = IslHexOfs(v2), o3 = IslHexOfs(v3);
    half3 c1 = SAMPLE_TEXTURE2D_GRAD(ct, cs, uv + o1, dx, dy).rgb;
    half3 c2 = SAMPLE_TEXTURE2D_GRAD(ct, cs, uv + o2, dx, dy).rgb;
    half3 c3 = SAMPLE_TEXTURE2D_GRAD(ct, cs, uv + o3, dx, dy).rgb;
    float k = rsqrt(max(dot(w, w), 1e-4));
    col = meanCol + ((c1 - meanCol) * w.x + (c2 - meanCol) * w.y + (c3 - meanCol) * w.z) * k;
    half3 n1 = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(nt, ns, uv + o1, dx, dy));
    half3 n2 = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(nt, ns, uv + o2, dx, dy));
    half3 n3 = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(nt, ns, uv + o3, dx, dy));
    nxy = (n1.xy * w.x + n2.xy * w.y + n3.xy * w.z) * k;
}

// triplanar hex sample. returns colour and a world-space normal offset (tangent to surface)
void IslTriplanar(TEXTURE2D_PARAM(ct, cs), TEXTURE2D_PARAM(nt, ns), float3 p, float3 n, float tile, float nStr,
                  out half3 col, out float3 nOff)
{
    half3 meanCol = SAMPLE_TEXTURE2D_LOD(ct, cs, float2(0.5, 0.5), 12).rgb;
    float3 w = pow(abs(n), 6.0);
    w /= (w.x + w.y + w.z);
    float3 q = p / max(tile, 0.01);
    half3 cx, cy, cz; half2 nx, ny, nz;
    IslHexSample(TEXTURE2D_ARGS(ct, cs), TEXTURE2D_ARGS(nt, ns), q.zy + 0.37, meanCol, cx, nx);
    IslHexSample(TEXTURE2D_ARGS(ct, cs), TEXTURE2D_ARGS(nt, ns), q.xz, meanCol, cy, ny);
    IslHexSample(TEXTURE2D_ARGS(ct, cs), TEXTURE2D_ARGS(nt, ns), q.xy + 0.71, meanCol, cz, nz);
    col = cx * w.x + cy * w.y + cz * w.z;
    float3 sg = sign(n);
    nOff = (float3(0, nx.y, nx.x * sg.x) * w.x + float3(ny.x, 0, ny.y) * w.y + float3(nz.x * sg.z, nz.y, 0) * w.z) * nStr;
}
// ---------------------------------------------------------------- main entry
void IslandApplyDetail(float2 uv, float3 posWS, inout half3 albedo, inout half smoothness, inout float3 normalWS)
{
    float str = _DetailStrength;
    if (str <= 0.001) return;

    float3 reg = IslRegions(albedo);
    float dist = distance(posWS, _WorldSpaceCameraPos.xyz);
    float fine = saturate(1.0 - (dist - _DetailFadeStart) / max(_DetailFadeRange, 0.01));
    float3 n = normalize(normalWS);
    float up = saturate(n.y);
    float2 pxz = posWS.xz;

    // ------------------------------------------------ soft grass <-> sand border
    // look around (in the painted map) and count grass vs sand; rock / empty texels are ignored
    float gs = reg.x + reg.y;
    float grassSoft = (gs > 1e-3) ? reg.x / gs : 0.0;
    {
        float jit = IslFbm(pxz * 0.9);
        float r = _BlendRadius * _UVPerMeter * (1.0 + 0.45 * jit);
        float sg = reg.x * 2.0, ss = reg.y * 2.0;
        [unroll] for (int i = 0; i < 8; i++)
        {
            float a = i * 0.78539816 + jit * 0.6;
            float2 d = float2(cos(a), sin(a));
            float3 r1 = IslRegions(SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv + d * r, 0).rgb);
            float3 r2 = IslRegions(SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv + d * r * 0.5, 0).rgb);
            sg += r1.x + r2.x; ss += r1.y + r2.y;
        }
        if (sg + ss > 1e-3 && gs > 1e-3)
        {
            float frac_ = sg / (sg + ss);
            float edgeN = IslFbm(pxz * 1.7 + 19.0) * 0.22;
            grassSoft = saturate((frac_ - 0.5 + edgeN) * 2.4 + 0.5);
        }
    }
    float wGrass = gs * grassSoft;
    float wSand = gs * (1.0 - grassSoft);
    float wRock = reg.z;

    // ------------------------------------------------ GRASS (painted green + stylized variation)
    half3 g;
    {
        half3 baseG = (gs > 1e-3) ? lerp(_GrassColor.rgb, albedo, reg.x / gs) : _GrassColor.rgb;
        float2 gp = pxz / max(_GrassScale, 0.01);
        float patch = IslFbm(gp * 0.11);
        float clump = IslFbm(gp * 0.32 + 31.0);
        g = baseG;
        half3 warmTint = half3(1.10, 1.06, 0.78);
        half3 coolTint = half3(0.80, 0.92, 0.95);
        g *= lerp(half3(1, 1, 1), patch > 0 ? warmTint : coolTint, abs(patch) * _GrassPatch * 3.0);
        g *= 1.0 + clump * _GrassPatch * 1.3;
        float2 st1 = IslGrassStrokes(gp, 0.24, 0.0);
        float2 st2 = IslGrassStrokes(gp + 7.3, 0.15, 5.0);
        float strokes = st1.x * st1.y + st2.x * st2.y * 0.7;
        g *= 1.0 + strokes * _GrassStroke * fine * up;
        g *= _GrassTint.rgb; // 잔디 전체 색 (흰색 = 칠한 색 그대로)
    }

    // ------------------------------------------------ SAND / ROCK (island 1 textures)
    half3 sCol, rCol; float3 sN, rN;
    IslTriplanar(TEXTURE2D_ARGS(_SandMap, sampler_SandMap), TEXTURE2D_ARGS(_SandNormal, sampler_SandNormal), posWS, n, _SandTile, _SandNormalStrength, sCol, sN);
    IslTriplanar(TEXTURE2D_ARGS(_RockMap, sampler_RockMap), TEXTURE2D_ARGS(_RockNormal, sampler_RockNormal), posWS, n, _RockTile, _RockNormalStrength, rCol, rN);
    sCol *= _SandTint.rgb;
    rCol *= _RockTint.rgb;

    half3 col = g * wGrass + sCol * wSand + rCol * wRock;
    float3 nOff = sN * wSand + rN * wRock;

    albedo = lerp(albedo, col, str);
    smoothness = lerp(smoothness, _IslandSmoothness, (wSand + wRock) * str);
    float3 nn = n + (nOff - n * dot(nOff, n)) * str;
    normalWS = normalize(nn);
}

#endif
