shader_type canvas_item;

uniform sampler2D native_frame_atlas : filter_linear, repeat_disable;
uniform vec4 native_frame_region;
uniform vec2 paper_size;

varying vec4 frame_tint;

void vertex() {
    frame_tint = COLOR;
}

void fragment() {
    vec4 paper = texture(TEXTURE, UV);
    // The same material can also be rendered on the smaller run-history cards.
    if (round(1.0 / TEXTURE_PIXEL_SIZE) == paper_size) {
        vec2 native_uv = native_frame_region.xy + UV * native_frame_region.zw;
        paper.a *= texture(native_frame_atlas, native_uv).a;
    }
    COLOR = paper * frame_tint;
}
