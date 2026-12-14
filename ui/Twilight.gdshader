shader_type canvas_item;
render_mode unshaded;

// The arena stays in its original palette in the other scenes.
void fragment() {
    vec3 art = texture(TEXTURE, UV).rgb;
    float luma = dot(art, vec3(0.2126, 0.7152, 0.0722));
    art = (mix(art, vec3(luma), 0.82) * 0.84 - 0.5) * 1.18 + 0.5;
    vec3 sky = mix(vec3(10.,19.,29.) / 255., max(art, vec3(0.)), 0.45);

    vec2 cell = mod(UV * vec2(1600.,900.), 44.);
    float grid = 1.0 - smoothstep(0., 1.2, min(cell.x, cell.y));
    sky = mix(sky, vec3(131.,220.,255.) / 255., grid * 0.042);
    float radius = length((UV - vec2(0.5,0.42)) / vec2(0.707,0.82));
    sky = mix(sky, vec3(20.,65.,90.) / 255., 0.098 * (1. - smoothstep(0.,0.63,radius)));
    sky = mix(sky, vec3(6.,15.,29.) / 255., 0.5 * smoothstep(0.63,1.,radius));

    vec4 shade = mix(vec4(7.,19.,31.,245.), vec4(10.,25.,42.,59.), min(UV.y / 0.22, 1.));
    shade = mix(shade, vec4(14.,31.,45.,64.), clamp((UV.y - 0.22) / 0.26, 0., 1.));
    shade = mix(shade, vec4(7.,17.,30.,201.), clamp((UV.y - 0.48) / 0.28, 0., 1.));
    shade = mix(shade, vec4(7.,17.,28.,247.), max((UV.y - 0.76) / 0.24, 0.));
    COLOR = vec4(mix(sky, shade.rgb / 255., shade.a / 255.), 1.);
}
