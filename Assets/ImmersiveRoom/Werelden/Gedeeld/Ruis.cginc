// Ruisfuncties voor de werelden (gedeeld door de shaders). Ruis = vloeiende "willekeur", de basis van wolken, verf en nevels.
#ifndef WERELDEN_RUIS
#define WERELDEN_RUIS

float hash12(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float hash13(float3 p3)
{
    p3 = frac(p3 * 0.1031);
    p3 += dot(p3, p3.zyx + 31.32);
    return frac((p3.x + p3.y) * p3.z);
}

float2 hash22(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.xx + p3.yz) * p3.zy);
}

// Waardruis in 2D (0..1)
float ruis2(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = hash12(i), b = hash12(i + float2(1, 0)), c = hash12(i + float2(0, 1)), d = hash12(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

// Waardruis in 3D (0..1)
float ruis3(float3 p)
{
    float3 i = floor(p), f = frac(p);
    float3 u = f * f * (3.0 - 2.0 * f);
    float n000 = hash13(i), n100 = hash13(i + float3(1, 0, 0)), n010 = hash13(i + float3(0, 1, 0)), n110 = hash13(i + float3(1, 1, 0));
    float n001 = hash13(i + float3(0, 0, 1)), n101 = hash13(i + float3(1, 0, 1)), n011 = hash13(i + float3(0, 1, 1)), n111 = hash13(i + float3(1, 1, 1));
    return lerp(lerp(lerp(n000, n100, u.x), lerp(n010, n110, u.x), u.y),
                lerp(lerp(n001, n101, u.x), lerp(n011, n111, u.x), u.y), u.z);
}

// Gelaagde ruis (fbm): grove vormen + steeds fijnere details
float fbm2(float2 p)
{
    float s = 0.0, a = 0.5;
    for (int k = 0; k < 5; k++) { s += a * ruis2(p); p = p * 2.03 + 17.1; a *= 0.5; }
    return s;
}

float fbm3(float3 p)
{
    float s = 0.0, a = 0.5;
    for (int k = 0; k < 5; k++) { s += a * ruis3(p); p = p * 2.02 + 11.7; a *= 0.5; }
    return s;
}

// Gelaagde ruis met een zelf gekozen aantal lagen (minder lagen = zachter en sneller)
float fbm3n(float3 p, int lagen)
{
    float s = 0.0, a = 0.5, totaal = 0.0;
    for (int k = 0; k < lagen; k++) { s += a * ruis3(p); totaal += a; p = p * 2.02 + 11.7; a *= 0.5; }
    return s / totaal;
}

// Voronoi: afstand tot de dichtstbijzijnde rand tussen cellen (voor craquelé). Klein = op een barst.
float voronoiRand(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float d1 = 8.0, d2 = 8.0;
    for (int y = -1; y <= 1; y++)
    for (int x = -1; x <= 1; x++)
    {
        float2 g = float2(x, y);
        float2 o = hash22(i + g);
        float d = length(g + o - f);
        if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
    }
    return d2 - d1;
}

// Kleurpalet met cosinussen (Inigo Quilez): vloeiende, rijke kleurovergangen
float3 palet(float t, float3 a, float3 b, float3 c, float3 d)
{
    return a + b * cos(6.28318 * (c * t + d));
}

#endif
