shader_type canvas_item;
render_mode unshaded;

// Gentle print finish for the Battle Preparation menu.
// The filename/class name are legacy and kept so existing references stay valid.
// Original UI colours, the soft left fade and the painted panels are untouched.
// Only a very faint neutral Ben-Day dot texture is added; there is no glow,
// no yellow light, no scanline, no chromatic split and no impact flash.
//
// CanvasGroup exposes its isolated child buffer through the screen texture in
// Godot 4.8 (the regular TEXTURE slot is white for CanvasGroup materials).
uniform sampler2D page_buffer : hint_screen_texture, filter_linear, repeat_disable;
uniform float fade : hint_range(0.0, 1.0) = 1.0;
uniform float halftone_strength : hint_range(0.0, 0.5) = 0.24;
uniform float halftone_density = 115.0;
uniform vec3 ink_color : source_color = vec3(0.045, 0.060, 0.105);

float luma(vec3 c) {
	return dot(c, vec3(0.2126, 0.7152, 0.0722));
}

void fragment() {
	vec2 uv = SCREEN_UV;
	vec2 tex_size = vec2(textureSize(page_buffer, 0));
	float aspect = tex_size.x / tex_size.y;
	vec4 base = texture(page_buffer, uv);
	vec3 col = base.rgb;
	float alpha = base.a;
	float lum = luma(col);

	// Subtle neutral Ben-Day dots, slightly larger in the darker blue panel.
	// They stay screen-soft and do not add any coloured light of their own.
	vec2 dots_uv = vec2(uv.x * aspect, uv.y) * halftone_density;
	vec2 dot_cell = fract(dots_uv) - 0.5;
	float darkness = 1.0 - smoothstep(0.10, 0.64, lum);
	float dot_radius = mix(0.07, 0.35, darkness);
	float dots = 1.0 - smoothstep(dot_radius - 0.035, dot_radius + 0.035, length(dot_cell));
	vec3 dotted = col * vec3(0.74, 0.82, 0.93) + ink_color * 0.055;
	col = mix(col, dotted, dots * halftone_strength * (0.35 + 0.65 * darkness) * base.a);

	col *= fade;
	alpha *= fade;
	COLOR = vec4(col, alpha);
}
