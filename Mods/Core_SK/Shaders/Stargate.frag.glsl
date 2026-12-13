#version 450

layout(location = 0) in vec4 vColor;
layout(location = 1) in vec2 vUv;

layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color;        // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    vec4 _MainTex_ST;   // @default = vec4(0.0, 0.0, 1.0, 1.0)
    vec4 _PortalColor;  // @color @default = vec4(0.62, 0.22, 0.42, 1.0)
    vec4 _CoreColor;    // @color @default = vec4(1.0, 0.80, 0.92, 1.0)
    vec4 _GlyphColor;   // @color @default = vec4(1.0, 0.42, 0.12, 1.0)
    float _GameSeconds; // global, set by TickManager
    float _OverlayScale; // @default = 1.0
    float _Charge;      // @default = 0.0
    float _Openness;    // @default = 0.0
    float _Burst;       // @default = 1.0
} u;

// r = glyphs, g = portal, b = glyph halo, a = 1 - portal light on the stone
layout(set = 2, binding = 1) uniform sampler2D _MainTex;

const float PI = 3.14159265;
const vec2 PORTAL_CENTER = vec2(0.482, 0.417);
const vec2 PORTAL_RADII = vec2(0.143, 0.286);
const vec2 PLUME_OFFSET = vec2(0.11, 0.07);
// Texture compression turns black into 1/255.
const float MASK_MIN = 0.004;

float sqr(float x)
{
    return x * x;
}

// A float hash leaves seams between cells.
float hash(ivec2 cell)
{
    uint h = uint(cell.x) * 374761393u + uint(cell.y) * 668265263u;
    h = (h ^ (h >> 13)) * 1274126177u;
    return float((h ^ (h >> 16)) & 0xFFFFu) / 65535.0;
}

float noise(vec2 p)
{
    ivec2 i = ivec2(floor(p));
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + ivec2(1, 0)), f.x),
               mix(hash(i + ivec2(0, 1)), hash(i + ivec2(1, 1)), f.x), f.y);
}

float fbm(vec2 p)
{
    return noise(p) * 0.55 + noise(p * 2.1 + 7.3) * 0.3 + noise(p * 4.3 + 19.1) * 0.15;
}

vec2 rotate(vec2 p, float angle)
{
    float c = cos(angle);
    float s = sin(angle);
    return vec2(c * p.x - s * p.y, s * p.x + c * p.y);
}

float stars(vec2 p, float cells, float time)
{
    ivec2 cell = ivec2(floor(p * cells));
    float seed = hash(cell);
    if (seed < 0.62)
    {
        return 0.0;
    }
    vec2 inCell = fract(p * cells) - 0.5;
    vec2 offset = (vec2(hash(cell + 37), hash(cell + 91)) - 0.5) * 0.6;
    float twinkle = 0.55 + 0.45 * sin(time * (1.5 + 3.0 * seed) + seed * 40.0);
    return (1.0 - smoothstep(0.02, 0.2, length(inCell - offset))) * twinkle;
}

vec3 portalColor(vec2 q, float radius, float time)
{
    vec2 drift = vec2(time * 0.12, -time * 0.09);
    vec2 warped = q + (vec2(fbm(q * 2.2 + drift), fbm(q * 2.2 - drift + 5.2)) - 0.5) * 0.45;
    float warpedRadius = length(warped);
    float arms = 0.5 + 0.5 * sin(2.0 * atan(warped.y, warped.x) + 6.5 * warpedRadius - time * 0.9);
    float ripple = 0.5 + 0.5 * sin(radius * 16.0 - time * 2.6);

    vec3 color = u._PortalColor.rgb * (0.25 + 0.75 * arms);
    color += u._PortalColor.rgb * ripple * 0.16;
    color = mix(color, u._CoreColor.rgb, 0.65 * exp(-radius * radius * 9.0));

    vec2 spun = rotate(q * vec2(0.55, 1.0), time * 0.1 + radius * 1.4);
    color += u._CoreColor.rgb * (stars(spun, 8.0, time) + 0.6 * stars(spun + 4.4, 14.0, time));
    return color;
}

void main()
{
    vec2 uv = vUv * u._MainTex_ST.zw + u._MainTex_ST.xy;
    uv = (uv - 0.5) * u._OverlayScale + 0.5;
    vec2 inside = step(vec2(0.0), uv) * step(uv, vec2(1.0));
    vec4 mask = mix(vec4(0.0, 0.0, 0.0, 1.0), texture(_MainTex, uv), inside.x * inside.y);

    float time = u._GameSeconds;
    vec2 q = (uv - PORTAL_CENTER) / PORTAL_RADII;
    bool bursting = u._Burst < 0.999;
    float flash = bursting ? sqr(1.0 - u._Burst) : 0.0;

    vec3 glow = u._PortalColor.rgb * (1.0 - mask.a) * (u._Openness * (0.9 + 0.1 * sin(time * 2.1)) + flash);
    vec3 portal = vec3(0.0);
    float cover = 0.0;
    float dark = 0.0;

    if (u._Openness > 0.001 && mask.g > MASK_MIN)
    {
        float radius = length(q);
        float front = u._Openness * 1.7 - 0.25;
        float edge = radius + (fbm(q * 3.0 + time * 0.8) - 0.5) * 0.35;
        cover = mask.g * (1.0 - smoothstep(front - 0.08, front + 0.08, edge));
        if (cover > 0.0)
        {
            portal = portalColor(q, radius, time) * (1.0 + 1.2 * flash);
        }
        if (u._Openness < 0.999)
        {
            glow += u._CoreColor.rgb * mask.g * exp(-sqr((edge - front) / 0.1));
        }
    }

    if (max(mask.r, mask.b) > MASK_MIN)
    {
        float turn = (degrees(atan(uv.x - PORTAL_CENTER.x, PORTAL_CENTER.y - uv.y)) + 165.0) / 310.0;
        float chargeFront = u._Charge * 1.08 - 0.04;
        float lit = 1.0 - smoothstep(chargeFront - 0.03, chargeFront + 0.03, turn);
        float full = step(0.999, u._Charge);
        float pulse = 0.75 + 0.25 * sin(time * mix(1.2, 2.4, full) - turn * 5.0 * full);
        float charging = exp(-sqr((turn - chargeFront) / 0.045)) * step(0.001, u._Charge) * (1.0 - full);
        float glyph = lit * pulse + charging * (0.6 + 0.4 * sin(time * 7.0)) + 1.5 * flash;
        glow += u._GlyphColor.rgb * glyph * (mask.r * 0.8 + mask.b * 0.55);
        dark = 0.6 * (1.0 - clamp(lit + flash, 0.0, 1.0)) * max(mask.r, smoothstep(0.55, 1.0, mask.b));
    }

    if (bursting)
    {
        if (u._Burst < 0.55)
        {
            float thrust = sin(PI * u._Burst / 0.55);
            vec2 plumeSpace = (uv - PORTAL_CENTER - PLUME_OFFSET * thrust) / PORTAL_RADII;
            float centerDistance = length(plumeSpace);
            float reach = 0.5 + 0.65 * thrust;
            // The noise moves the edge by 0.4 at most.
            if (centerDistance < reach + 0.4)
            {
                float plumeRadius = centerDistance + (fbm(plumeSpace * 2.5 + vec2(time * 3.0, -time * 2.0)) - 0.5) * 0.8;
                float plume = thrust * (1.0 - smoothstep(0.1, reach, plumeRadius));
                glow += mix(u._PortalColor.rgb * 1.6, u._CoreColor.rgb, plume) * plume * 1.1;
            }
        }

        float ringRadius = length((uv - PORTAL_CENTER) / vec2(0.2, 0.24));
        float ring = exp(-sqr((ringRadius - 0.7 - 2.6 * u._Burst) / (0.07 + 0.16 * u._Burst)));
        glow += mix(u._PortalColor.rgb, u._CoreColor.rgb, 0.5) * ring * flash * 1.1;
    }

    // Premultiplied alpha: 0 only adds light.
    outColor = vec4(clamp(portal * cover + glow, 0.0, 1.0), max(cover, dark));
}
