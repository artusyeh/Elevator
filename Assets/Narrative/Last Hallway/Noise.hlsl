#ifndef SHADER_FINAL_VALUE_NOISE
#define SHADER_FINAL_VALUE_NOISE

float value_rand (float2 uv, float2 seed) {
    return frac(sin(dot(uv.xy, seed)) * 43758.5453123);
}

float value_noise (float2 uv, float2 seed) {
    float2 ipos = floor(uv);
    float2 fpos = frac(uv);

    float o  = value_rand(ipos, seed);
    float x  = value_rand(ipos + float2(1, 0), seed);
    float y  = value_rand(ipos + float2(0, 1), seed);
    float xy = value_rand(ipos + float2(1, 1), seed);

    float2 smooth = smoothstep(0, 1, fpos);
    return lerp( lerp(o,  x, smooth.x),
                 lerp(y, xy, smooth.x), smooth.y);
}

float value_noise (float2 uv) {
    return value_noise(uv, float2(12.9898, 78.233));
}

float material_noise (float2 uv) {
    return value_noise(uv, float2(127.1, 311.7));
}

#endif
