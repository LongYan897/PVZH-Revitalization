shader_type canvas_item;
render_mode unshaded, blend_mix;

// Vertex colours arrive from the CPU as (warm shadow RGB, height-based alpha).
// UV is the paper's (spine→edge, top→bottom) coordinate, used only to feather
// the free outer edges of the projected shadow.
varying vec4 page_shadow_color;
varying vec2 page_parameter;

void vertex() {
	page_shadow_color = COLOR;
	page_parameter = UV;
}

void fragment() {
	float top_bottom = smoothstep(0.0, 0.09, page_parameter.y)
		* (1.0 - smoothstep(0.91, 1.0, page_parameter.y));
	float trailing_edge = 1.0 - smoothstep(0.84, 1.0, page_parameter.x);
	float feather = top_bottom * trailing_edge;
	COLOR = vec4(page_shadow_color.rgb, page_shadow_color.a * feather);
}
