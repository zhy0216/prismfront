shader_type canvas_item;
render_mode unshaded;

uniform float axis_y;

// Register the compass pivot in the painting with the middle lane.
// Leave the masonry at the outside edges in its original proportions.
void fragment() {
    float side = abs(UV.x - 0.5);
    vec2 uv = UV;
    float inlay = (1.0 - smoothstep(0.24, 0.44, side)) * smoothstep(0.0, 0.34, uv.y)
            * (1.0 - smoothstep(0.62, 1.0, uv.y));
    uv.y -= (axis_y - 264.0 / 941.0) * inlay;
    vec3 stone = texture(TEXTURE, uv).rgb;

    // A slow change of light confined to the quartz and the seams of hot metal.
    float light = sin(TIME * 1.35 + 7.0 * uv.y + 3.0 * uv.x);
    float quartz = smoothstep(0.04, 0.45, stone.g - stone.r);
    float ember = smoothstep(0.12, 0.46, stone.r - stone.b);
    stone *= 1.0 + (0.16 + 0.19 * light) * (quartz + ember);

    float top = 1.0 - smoothstep(0.09, 0.16, UV.y);
    float bottom = smoothstep(0.69, 0.91, UV.y);
    float rail = smoothstep(0.37, 0.49, side);
    float exposure = 0.79 + 0.17 * rail - 0.46 * top - 0.39 * bottom;
    // Keep the corner hints readable even where a bright seam crosses a label.
    float corners = smoothstep(0.27, 0.38, side);
    float footer = smoothstep(0.78, 0.85, UV.y) * (1.0 - smoothstep(0.94, 1.0, UV.y));
    exposure *= 1.0 - corners * (0.46 * top + 0.63 * footer);
    COLOR = vec4(mix(vec3(0.018, 0.045, 0.082), stone, exposure), 1.0);
}
