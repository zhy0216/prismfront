shader_type spatial;
render_mode unshaded;

uniform bool glass = false;

void fragment() {
    vec3 n = normalize(NORMAL);
    vec3 r = reflect(-VIEW, n);
    float rim = 1.0 - max(0.0, dot(n, VIEW));
    float sun = max(0.0, dot(r, normalize(vec3(-0.65, 0.8, 0.6))));
    vec3 ivory = vec3(1.0, 0.94, 0.79);
    if (glass) {
        // Barycentric edge distances give every cut a fine polished bevel.
        vec3 bary = vec3(UV, 1.0 - UV.x - UV.y);
        vec3 edge = bary / max(fwidth(bary), vec3(0.001));
        float bevel = 1.0 - smoothstep(0.0, 1.25, min(min(edge.x, edge.y), edge.z));
        float caustic = 0.5 + 0.5 * sin(7.0 * r.x + 5.0 * r.y + 2.0 * VERTEX.y);
        vec3 tint = mix(vec3(0.01, 0.09, 0.24), vec3(0.16, 0.98, 0.93), caustic);
        float core = exp(-5.0 * length(VERTEX.xy * vec2(1.8, 0.82)));
        ALBEDO = tint * (0.72 + 0.27 * r.y) + vec3(0.50, 1.0, 0.97) *
                (0.32 * rim + 0.57 * bevel + 0.78 * core) + ivory * pow(sun, 9.0);
    } else {
        // Warm upper light, a dark horizon and the reflection of the suspended stone.
        float band = smoothstep(-0.26, 0.64, r.y) + 0.32 * smoothstep(0.5, 1.0, -r.y);
        vec3 brass = mix(vec3(0.18, 0.074, 0.025), vec3(0.88, 0.59, 0.27), band);
        float strip = exp(-13.0 * abs(r.y + 0.26 * r.x - 0.22));
        float glow = max(0.0, dot(-VERTEX.xy, n.xy));
        ALBEDO = brass + ivory * (0.52 * strip + 0.8 * pow(sun, 14.0) + 0.19 * rim)
                + vec3(0.04, 0.38, 0.44) * glow;
    }
}
