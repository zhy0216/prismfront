// Shared by Godot Compatibility and the site's WebGL 2 canvas.
// Orthographic camera along -Z. X right, Y down, in pixels of the original painting.
const vec2 SKY_SIZE = vec2(920.0, 480.0);
const vec3 SUN = vec3(1.0, 0.744, 0.443);

mat2 turn(float a) {
    float c = cos(a), s = sin(a);
    return mat2(vec2(c, s), vec2(-s, c));
}

// The eight pairs of parallel faces of an octagonal bipyramid. One plane in
// each pair faces the ray. The first of those planes bounds the solid.
vec4 boundary(vec3 p, vec3 ray) {
    const float DIAG = 0.70710678;
    const vec2 CUT[8] = vec2[8](
        vec2(1.0, 0.0), vec2(DIAG, DIAG), vec2(0.0, 1.0), vec2(-DIAG, DIAG),
        vec2(-1.0, 0.0), vec2(-DIAG, -DIAG), vec2(0.0, -1.0), vec2(DIAG, -DIAG)
    );
    vec4 hit = vec4(0.0, 0.0, 0.0, 10000.0);
    for (int i = 0; i < 8; i++) {
        vec3 n = vec3(CUT[i].x, 0.435, CUT[i].y);
        float speed = dot(ray, n);
        if (speed < 0.0) n = -n;
        float t = (78.3 - dot(p, n)) / max(abs(speed), 0.00001);
        if (t < hit.w) hit = vec4(n, t);
    }
    return vec4(normalize(hit.xyz), hit.w);
}

// Distance from a point on a triangular facet to its girdle or a sloping edge.
float bevel(vec3 p, vec3 normal) {
    float half_width = 0.414214 * (78.3 - abs(p.y) * 0.435);
    return min(abs(p.y), half_width - abs(dot(p.xz, normalize(vec2(-normal.z, normal.x)))));
}

vec3 environment_light(sampler2D sky, vec3 direction, vec3 p) {
    // Reflect the dome and the strips of bright cloud into the facets.
    vec2 uv = vec2(0.56, 0.63) + direction.xy * vec2(0.63, 0.47) + p.xy * vec2(0.0017, 0.0031);
    uv = 1.0 - abs(mod(uv, vec2(2.0)) - 1.0);
    vec3 paint = textureLod(sky, uv, 0.0).rgb;
    vec3 light = mix(vec3(0.01, 0.08, 0.24), vec3(0.34, 0.16, 0.03), smoothstep(-0.28, 0.36, direction.y));
    return paint + light * 0.84 - 0.15;
}

vec4 crystal(sampler2D sky, vec2 p, vec2 focus, vec3 sun_dir, vec2 aim, float t, float px) {
    if (abs(p.x) > 92.0 || abs(p.y) > 182.0) return vec4(0.0);

    // Rotate the camera into the solid. The view line intersects [back, front].
    float yaw = t * 0.15 + 0.72 * aim.x;
    float pitch = 0.12 - 0.19 * aim.y + 0.04 * sin(t * 0.62);
    mat3 pose = mat3(vec3(1.0, 0.0, 0.0), vec3(0.0, cos(pitch), sin(pitch)),
                     vec3(0.0, -sin(pitch), cos(pitch)))
              * mat3(vec3(cos(yaw), 0.0, sin(yaw)), vec3(0.0, 1.0, 0.0),
                     vec3(-sin(yaw), 0.0, cos(yaw)));
    vec3 origin = vec3(p, 0.0) * pose;
    vec3 eye = vec3(0.0, 0.0, 1.0) * pose;
    vec4 front = boundary(origin, eye);
    vec4 back = boundary(origin, -eye);
    float thickness = front.w + back.w;
    if (thickness <= 0.0) return vec4(0.0);

    // Follow the refracted ray to the far face and one internal reflection.
    vec3 surface = origin + front.w * eye;
    vec3 glass = refract(-eye, front.xyz, 1.0 / 1.52);
    vec4 far_hit = boundary(surface, glass);
    vec3 far_point = surface + glass * far_hit.w;
    vec3 bounce = reflect(glass, far_hit.xyz);
    vec4 next = boundary(far_point, bounce);
    vec3 end = far_point + next.w * bounce;
    vec3 normal = pose * front.xyz;
    vec3 rear = pose * back.xyz;
    // Convert the depth interval to distance from the silhouette. Very oblique
    // facets still get a continuous, pixel-wide highlight as the gem turns.
    vec2 slope = normal.xy / max(normal.z, 0.0001) - rear.xy / min(rear.z, -0.0001);
    float rim = thickness / max(0.001, length(slope));
    vec3 reflection = environment_light(sky, pose * reflect(-eye, front.xyz), pose * surface);
    vec3 exit_ray = refract(glass, -far_hit.xyz, 1.52);
    float escape = smoothstep(0.75, 0.84, dot(glass, far_hit.xyz));
    vec3 transmitted = environment_light(sky, pose * mix(bounce, exit_ray, escape), pose * far_point);
    vec3 internal = environment_light(sky, pose * reflect(bounce, next.xyz), pose * end);

    float fresnel = pow(1.0 - max(0.0, normal.z), 3.0);
    vec3 color = mix(mix(internal, transmitted, 0.26 + 0.54 * escape), reflection, 0.2 + fresnel * 0.7);
    // A second, finer reflection of the gilded city catches on the glass.
    vec2 detail_uv = vec2(0.63, 0.90) + (surface.xy + front.xz * 87.0) * vec2(0.003, 0.0011);
    detail_uv = 1.0 - abs(mod(detail_uv, vec2(2.0)) - 1.0);
    vec3 gilding = textureLod(sky, detail_uv, 0.0).rgb;
    color += (gilding - vec3(0.62, 0.53, 0.44)) * (0.15 + 0.12 * fresnel);
    float facing = max(0.0, dot(normal, sun_dir));
    color *= 0.647 + 0.285 * smoothstep(-65.0, 65.0, p.y);
    color += SUN * (0.025 + 0.09 * facing + 0.14 * fresnel);
    color += vec3(1.0, 0.94, 0.81) * (pow(facing, 17.0) * 0.14 + 0.095);
    float skyward = smoothstep(20.0, 111.0, -p.y) * (1.0 - 0.78 * facing);
    color = mix(color, color * vec3(0.49, 0.64, 0.88) + vec3(0.0, 0.015, 0.08), skyward);

    // Coloured flashes at the boundary of total internal reflection.
    float glint = dot(next.xyz, bounce) + (pose * end).y * 0.0015;
    vec3 fringes = vec3(0.78, 0.754, 0.73) - glint;
    color += exp(-fringes * fringes * 920.0) * 0.27;
    vec3 glints = vec3(0.78, 0.75, 0.72) - dot(far_hit.xyz, glass) - 0.001 * (pose * far_point).y;
    color += exp(-glints * glints * 1600.0) * 0.135;
    float edge = max(0.0, bevel(surface, front.xyz)) * max(normal.z, 0.25);
    float inner_edge = max(0.0, bevel(far_point, far_hit.xyz));
    color += vec3(1.0, 0.92, 0.81) * (0.38 * exp(-edge / px) + 0.15 * exp(-inner_edge / px));
    color += vec3(0.36, 0.42, 0.50) * exp(-rim * 0.54 / px);
    color += SUN * 0.13 * exp(-abs(bevel(end, next.xyz)) * 0.6);

    // The sun lights a narrow core and its virtual images inside the glass.
    vec2 from_core = p - focus;
    float flare = length(from_core * vec2(1.78, 0.78));
    color += SUN * (0.35 * exp(-flare * 0.025) + 0.45 * exp(-length((pose * far_point).xy - focus) * 0.04));
    color += SUN * 0.49 * exp(-length((pose * end).xy - focus) * 0.038);
    vec2 arms = exp(-abs(from_core) * 0.59 - abs(from_core.yx) * vec2(0.032, 0.05));
    color += vec3(1.0, 0.89, 0.73) * (1.65 * exp(-flare * 0.113) + 0.38 * (arms.x + arms.y)
           + 0.58 * exp(-(180.0 - p.y) * 0.035));
    color += vec3(0.044, 0.012, -0.024) * smoothstep(0.0, 126.0, p.y);
    color = min(color, vec3(0.88)) + 0.12 * (1.0 - exp(-max(vec3(0.0), color - 0.88) * 8.33));
    return vec4(color, smoothstep(0.0, 1.6 * px, rim));
}

// A tilted circular band. Project onto its plane, then convert radial distance
// to screen pixels using the local ellipse gradient. Z orders the two orbits.
vec4 orbit(vec2 p, float radius, float angle, float tilt, float phase, float px, out float depth) {
    mat2 axes = turn(angle);
    vec2 local = p * axes;
    vec2 plane = local / vec2(1.0, abs(tilt));
    float r = max(0.001, length(plane));
    vec2 dir = plane / r;
    float z_scale = sqrt(1.0 - tilt * tilt) * sign(tilt);
    depth = radius * dir.y * z_scale;
    float d = (r - radius) / max(1.0, length(vec2(dir.x, dir.y / tilt)));
    float width = 0.85 + 1.83 * abs(dir.y);
    vec4 metal = vec4(0.0);
    if (abs(d) < width + 2.0 * px) {
        float a = atan(dir.y, dir.x) - phase;
        float tick = abs(fract(a * 17.82535) - 0.5);
        float border = 1.0 - smoothstep(0.24, 0.24 + px, abs(abs(d) - width));
        float light = 0.5 + 0.5 * cos(2.0 * (a + phase + angle) - 1.4);
        float etch = 1.0 - smoothstep(0.05, 0.14, tick);
        float shine = pow(light, 10.0) * (0.23 + 0.14 * dir.y * sign(tilt));
        vec3 gold = mix(vec3(0.51, 0.28, 0.09), vec3(1.0, 0.7, 0.30), light);
        gold += vec3(1.0, 0.90, 0.75) * (shine + (d < 0.0 ? 0.16 : 0.03));
        float body = 1.0 - smoothstep(width, width + px, abs(d));
        float polish = 0.44 + 0.65 * border + (1.0 - border) * etch * 0.4;
        polish *= 0.98 + 0.08 * sin(29.0 * a) + 0.11 * sin(89.0 * a);
        metal = vec4(gold * polish, max(border, body * (0.57 + etch * 0.27)));
    }

    // Solid brass spheres ride on the band, including the far side.
    for (int i = 0; i < 2; i++) {
        float a = phase + (i == 0 ? 0.0 : 1.82);
        vec2 center = axes * (vec2(cos(a), abs(tilt) * sin(a)) * radius);
        vec2 delta = p - center;
        float size = i == 0 ? 6.7 : 7.4;
        if (dot(delta, delta) < (size + px) * (size + px)) {
            vec3 n = vec3(delta / size, sqrt(max(0.0, 1.0 - dot(delta, delta) / (size * size))));
            float specular = max(dot(n, vec3(-0.42, -0.56, 0.714)), 0.0);
            vec3 gold = vec3(0.30, 0.13, 0.03) + SUN * (0.7 * pow(specular, 3.0) + 1.6 * pow(specular, 22.0));
            gold += SUN * (0.64 * pow(1.0 - n.z, 2.0) + 0.25 * max(n.y, 0.0));
            gold += vec3(0.89, 0.64, 0.34) * exp(-abs(n.y + n.x * 0.5 - 0.27) * 12.0) * 0.34;
            metal = mix(metal, vec4(gold, 1.0), 1.0 - smoothstep(size - px, size + px, length(delta)));
            depth = radius * sin(a) * z_scale;
        }
    }
    return metal;
}

vec3 light_rays(sampler2D sky, vec2 q, vec2 aim, float t, vec2 incoming) {
    if (q.x < 0.0) {
        float d = dot(q, vec2(-incoming.y, incoming.x));
        float w = 25.0 + q.x * 0.021;
        vec2 ray_uv = vec2(0.89 + q.x * 0.00062, 0.27 + (d / w) * 0.23);
        float streaks = textureLod(sky, clamp(ray_uv, vec2(0.01), vec2(0.99)), 0.0).r;
        float sun = exp(-d * d / (w * w)) * (0.32 + 0.42 * streaks) + 0.25 * exp(-abs(d) * 0.011);
        sun *= smoothstep(-480.0, -302.0, q.x) * smoothstep(0.0, 80.0, -q.x);
        return vec3(1.0, 0.82, 0.67) * sun;
    }
    if (q.y > 185.0 || q.y < -125.0) return vec3(0.0);
    float slope = 0.46 + aim.y * 0.23 + aim.x * 0.087 + 0.015 * sin(t * 0.56);
    float spread = 0.184 + aim.x * 0.058;
    vec3 d = q.y - q.x * (slope + spread * vec3(-1.0, 0.0, 1.17));
    float w = 6.0 + q.x * 0.043;
    vec3 bands = exp(-d * d / (w * w)) * 0.56 + exp(-abs(d) / 28.0) * 0.26;
    vec3 strands = exp(-abs(d + 0.25 * w) * 0.7) + 0.58 * exp(-abs(d - 0.52 * w) * 0.5);
    bands += 0.37 * strands;
    bands *= 0.96 + 0.09 * sin(10.0 * d / w) + 0.1 * sin(19.0 * d / w);
    vec3 shafts = vec3(1.0, 0.23, 0.09) * bands.r + vec3(0.33, 0.78, 0.26) * bands.g
                + vec3(0.21, 0.40, 0.97) * bands.b;
    float haze = textureLod(sky, vec2(0.66 + q.x * 0.0006, 0.16 + q.y * 0.0022), 0.0).r;
    vec2 mist_uv = vec2(0.24 + q.x * 0.0014, 0.28 + q.y * 0.0022);
    float mist = textureLod(sky, mist_uv, 0.0).r;
    return shafts * (0.43 + 0.45 * haze + 0.32 * mist) * exp(-q.x * 0.003)
         * smoothstep(0.0, 40.0, q.x) * (1.0 - smoothstep(103.0, 185.0, q.y));
}

vec4 citadel(sampler2D sky, vec2 uv, vec2 aim, float t) {
    vec2 pos = uv * SKY_SIZE;
    float px = max(0.63, fwidth(pos.x));
    if (pos.y > 412.0) return vec4(0.0);
    vec2 p = pos - vec2(486.0, 202.0 + 3.5 * sin(0.78 * t));
    vec2 focus = vec2(8.0 * aim.x, 5.0 + 26.0 * aim.y);
    vec2 q = p - focus;
    vec2 incoming = normalize(vec2(363.0 - aim.x * 107.0, 156.0 - aim.y * 39.0));
    vec3 sun_dir = normalize(vec3(-incoming, 0.43));
    vec3 color = textureLod(sky, uv, 0.0).rgb;
    color += light_rays(sky, q, aim, t, incoming) * max(vec3(0.0), 0.95 - color * 0.62);
    color += SUN * (0.25 * exp(-length(q) * 0.009) + 0.11 * exp(-length(p - vec2(-355.0, -144.0)) * 0.008));
    if (abs(p.x) < 238.0) {
        mat2 bank = turn(0.056 * aim.x);
        vec4 gem = crystal(sky, bank * p, bank * focus, vec3(bank * sun_dir.xy, sun_dir.z), aim, t, px);
        color = mix(color, gem.rgb, gem.a);
        color += SUN * 0.47 * exp(-length(q + incoming * 73.0) * 0.061);
        float z1, z2;
        vec4 ring = orbit(p + vec2(4.0, 2.0), 222.0, -0.064 + 0.105 * aim.x + 0.028 * sin(0.51 * t),
                -0.225 - 0.091 * aim.y, 2.05 + 0.128 * t, px, z1);
        vec4 axis = orbit(p + vec2(-6.0, 10.0), 187.0, -0.813 + 0.164 * aim.y - 0.046 * sin(0.4 * t),
                0.24 + 0.073 * aim.x, 0.85 - 0.146 * t, px, z2);
        if (z1 < 0.0) ring.a *= 1.0 - gem.a;
        if (z2 < 0.0) axis.a *= 1.0 - gem.a;
        vec4 first = z1 < z2 ? ring : axis;
        vec4 last = z1 < z2 ? axis : ring;
        color = mix(color, first.rgb, first.a);
        color = mix(color, last.rgb, last.a);
    }
    // Feather the sky patch above the original dome and spires.
    float roof = min(388.0, 278.0 + abs(pos.x - 606.0) * 1.47);
    roof = min(roof, 345.0 + abs(pos.x - 336.0) * 2.0);
    float mask = smoothstep(0.0, 68.0, pos.x) * (1.0 - smoothstep(roof - 12.0, roof + 23.0, pos.y));
    return vec4(color, mask);
}
