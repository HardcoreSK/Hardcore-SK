#version 450

layout(location = 1) in vec2 vUv;

layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color;          // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    vec4 _SwirlColor;     // @color @default = vec4(0.12, 0.38, 1.0, 1.0)
    vec4 _RimColor;       // @color @default = vec4(0.55, 0.9, 1.0, 1.0)
    vec4 _CoreColor;      // @color @default = vec4(0.02, 0.0, 0.1, 1.0)
    vec4 _SparkColor;     // @color @default = vec4(0.8, 0.95, 1.0, 1.0)
    float _PortalSeconds; // @default = 0.0
    float _SpinSeconds;   // @default = 0.0
    float _SparkSeconds;  // @default = 0.0
    float _PortalRadius;  // @default = 0.55
    float _SwirlSpeed;    // @default = 1.0
    float _Twist;         // @default = 4.0
    float _Arms;          // @default = 3.0
    float _Distortion;    // @default = 0.08
    float _SparkDensity;  // @default = 0.3
    float _Seed;          // @default = 0.0
    float _Openness;      // @default = 0.0
    float _Charge;        // @default = 0.0
    float _Flash;         // @default = 0.0
    float _Surge;         // @default = 1.0
    float _Collapse;      // @default = 0.0
} u;

layout(set = 2, binding = 1) uniform sampler2D _GrabDistortion;

const float TAU = 6.2831853;
const float SPARK_CELLS_AROUND = 28.0;
const float ARC_SWAY = 0.16;
const float ARC_WIDTH = 0.007;
// Past half the sway plus five widths an arc is below 1e-10.
const float ARC_REACH = ARC_SWAY * 0.5 + 5.0 * ARC_WIDTH;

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

// Sparks in log-polar cells, so they spiral inwards and shrink towards the eye.
float sparks(float logRadius, float angle, float time, float seed)
{
    vec2 cellSpace = vec2(angle / TAU * SPARK_CELLS_AROUND + logRadius * 2.5, logRadius * 5.0 + time * 1.8);
    vec2 cellFloor = floor(cellSpace);
    ivec2 cell = ivec2(int(mod(cellFloor.x, SPARK_CELLS_AROUND)), int(cellFloor.y) + int(seed));
    float roll = hash(cell);
    if (roll > u._SparkDensity)
    {
        return 0.0;
    }
    vec2 inCell = fract(cellSpace) - 0.5;
    vec2 offset = (vec2(hash(cell + 41), hash(cell + 97)) - 0.5) * 0.5;
    vec2 streak = (inCell - offset) * vec2(1.0, 0.4);
    float twinkle = 0.6 + 0.4 * sin(time * 9.0 + roll * 60.0);
    return (1.0 - smoothstep(0.03, 0.14, length(streak))) * twinkle;
}

void main()
{
    vec2 q = vUv * 2.0 - 1.0;
    // Columns map one screen pixel to quad space; its inverse keeps the bend in world units at any zoom.
    mat2 quadPerPixel = mat2(dFdx(q), dFdy(q));
    float radius = length(q);
    float aa = fwidth(radius) * 1.5;
    if (radius > 1.0)
    {
        discard;
    }

    float time = u._PortalSeconds * u._SwirlSpeed + u._Seed;
    float spinTime = u._SpinSeconds * u._SwirlSpeed + u._Seed;
    float flash = u._Flash;
    float portalRadius = u._PortalRadius * max(u._Openness, 0.0);
    float active = max(u._Openness, u._Charge);
    vec2 dir = q / max(radius, 1e-4);
    float angle = atan(q.y, q.x);

    float wobble = fbm(dir * 2.5 + vec2(time * 0.7, -time * 0.5)) - 0.5;
    float edgeRadius = portalRadius * (1.0 + wobble * 0.2);
    float inside = portalRadius > 0.001 ? 1.0 - smoothstep(edgeRadius - aa, edgeRadius + aa, radius) : 0.0;

    float charging = u._Charge * (1.0 - min(u._Openness, 1.0));
    float surging = 1.0 - u._Surge;
    float shockRadius = portalRadius + (0.95 - portalRadius) * u._Surge;
    float shock = surging * exp(-sqr((radius - shockRadius) / 0.06));
    float cover = active > 0.001 ? 1.0 - smoothstep(0.8, 1.0, radius) : 0.0;

    // Background bend: swirl and pull near the rim, ripples while charging, a shock ring on the surge.
    vec3 background = vec3(0.0);
    if (inside < 1.0 && cover > 0.0)
    {
        float lensWidth = 0.08 + 0.35 * portalRadius;
        float lens = exp(-sqr((radius - edgeRadius) / lensWidth)) * u._Openness;
        float swirlBend = lens * (0.7 + 0.6 * wobble) * (1.0 + u._Collapse);
        float pullBend = lens * 0.6;
        float ripple = charging * 0.35 * sin(radius * 34.0 - time * 9.0) * exp(-radius * 2.5);
        vec2 tangent = vec2(-dir.y, dir.x);
        vec2 bend = (tangent * swirlBend + dir * (pullBend + ripple + shock * 0.8)) * u._Distortion;
        bend *= 1.0 - smoothstep(0.75, 1.0, radius);

        vec2 grabSize = vec2(textureSize(_GrabDistortion, 0));
        vec2 pixelShift = inverse(quadPerPixel) * bend;
        background = textureLod(_GrabDistortion, (gl_FragCoord.xy + pixelShift) / grabSize, 0.0).rgb;
    }

    vec3 vortex = vec3(0.0);
    if (inside > 0.0)
    {
        float normRadius = radius / max(portalRadius, 1e-4);
        vec2 swirlSpace = rotate(q / max(portalRadius, 1e-4), spinTime * 1.3 + u._Twist * (1.0 - normRadius));
        float clouds = fbm(swirlSpace * 2.4 + vec2(time * 0.25, 0.0));
        float logNorm = log(normRadius + 0.04);
        float arms = 0.5 + 0.5 * sin(round(u._Arms) * angle + u._Twist * 1.6 * logNorm - spinTime * 2.2 + (clouds - 0.5) * 3.5);
        float tunnel = 0.5 + 0.5 * sin(9.0 * logNorm - spinTime * 3.0);
        float depth = smoothstep(0.0, 0.9, normRadius);

        vortex = mix(u._CoreColor.rgb, u._SwirlColor.rgb, depth * (0.3 + 0.7 * arms));
        vortex += u._SwirlColor.rgb * tunnel * 0.22 * depth;
        vortex += u._RimColor.rgb * pow(clouds * arms, 3.0) * 2.2 * depth;
        vortex += u._RimColor.rgb * exp(-sqr(normRadius) * 40.0) * (0.25 + 0.15 * sin(time * 5.0));
        vortex *= 1.0 + 1.5 * flash;
    }

    vec3 glow = vec3(0.0);
    float rimBoost = (1.0 + 1.5 * u._Collapse + 2.0 * flash) * min(u._Openness * 4.0, 1.0);
    glow += u._RimColor.rgb * exp(-sqr((radius - edgeRadius) / (0.018 + 0.02 * flash))) * 1.2 * rimBoost;
    glow += u._SwirlColor.rgb * exp(-max(radius - edgeRadius, 0.0) / 0.12) * (1.0 - inside) * 0.45 * rimBoost;

    // Arcs crawl along the rim.
    float edgeDistance = radius - edgeRadius;
    if (rimBoost > 0.0 && abs(edgeDistance) < ARC_REACH)
    {
        float arcFlicker = step(0.35, noise(vec2(time * 6.0, angle * 3.0 + 11.0)));
        if (arcFlicker > 0.0)
        {
            float arcOffset = (fbm(dir * 4.0 + vec2(time * 2.3, time * 1.7)) - 0.5) * ARC_SWAY;
            glow += u._RimColor.rgb * exp(-sqr((edgeDistance - arcOffset) / ARC_WIDTH)) * rimBoost;
        }
    }

    float sparkLevel = max(charging * 1.5, u._Openness) * (1.0 - smoothstep(0.8, 1.0, radius));
    if (sparkLevel > 0.001)
    {
        float sparkTime = u._SparkSeconds * u._SwirlSpeed + u._Seed;
        float spark = sparks(log(max(radius, 1e-3)), angle, sparkTime, u._Seed);
        glow += u._SparkColor.rgb * spark * sparkLevel * 1.4;
    }

    // The seed of light that grows while the portal charges.
    float seedSize = 0.002 + 0.02 * u._Charge;
    float crackle = 0.75 + 0.25 * sin(time * 23.0) * sin(time * 17.0);
    glow += u._RimColor.rgb * exp(-sqr(radius) / seedSize) * charging * 2.0 * crackle;
    glow += u._SparkColor.rgb * exp(-sqr(radius) / (0.004 + 0.05 * flash)) * flash * 2.0;
    glow += mix(u._SwirlColor.rgb, u._RimColor.rgb, 0.6) * shock * 1.2;

    // Premultiplied alpha: alpha 0 only adds light.
    vec3 color = background * cover * (1.0 - inside) + vortex * inside + glow;
    outColor = vec4(clamp(color, 0.0, 1.0), max(cover, inside));
}
