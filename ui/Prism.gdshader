shader_type canvas_item;
render_mode unshaded;

#include "res://ui/Prism.gdshaderinc"

uniform vec2 pointer;
uniform sampler2D sky_texture : source_color, filter_linear, repeat_disable;

void fragment() {
    COLOR = citadel(sky_texture, UV, pointer, TIME);
}
