shader_type canvas_item;
render_mode unshaded;

// Refined iridescent-foil hologram finish for the Battle Preparation menu.
// It keeps the original painting and every pixel's alpha intact (no fade, no
// blur, no ghosting). The effect is made of narrow, layered light instead of
// washing the whole UI in cyan:
//   * reveal sweep: a cool cyan -> periwinkle -> pink prism edge carrying
//     fine vertical light threads and a tiny R/B fringe. It is also a crisp
//     clipping blade: only the part already swept (to the right of the blade)
//     is shown. Intro sweeps right-to-left to reveal the full unchanged panel;
//     outro sweeps left-to-right to wipe it away. No geometric scaling.
//   * idle foil: a much fainter diagonal pearl glint that periodically crosses
//     the resting panel, mostly visible on brighter paint;
//   * a very light neutral Ben-Day dot texture on darker paint.
//
// CanvasGroup exposes its isolated child buffer via the screen texture in
// Godot 4.8 (the regular TEXTURE slot is white for CanvasGroup materials).
uniform sampler2D page_buffer : hint_screen_texture, filter_linear, repeat_disable;
uniform float holo_amount : hint_range(0.0, 1.0) = 0.0;
uniform float sweep : hint_range(0.0, 1.0) = 1.0;
uniform float idle_strength : hint_range(0.0, 0.2) = 0.09;
uniform float halftone_strength : hint_range(0.0, 0.5) = 0.16;
uniform float halftone_density = 115.0;
uniform vec3 ink_color : source_color = vec3(0.045, 0.060, 0.105);

float luma(vec3 c) {
	return dot(c, vec3(0.2126, 0.7152, 0.0722));
}

float random01(float n) {
	return fract(sin(n * 91.73 + 19.19) * 43758.5453);
}

// Cool spectrum only: never yellow. Cyan -> periwinkle -> orchid -> cyan.
vec3 spectral_palette(float t) {
	vec3 c0 = vec3(0.35, 0.95, 1.00);
	vec3 c1 = vec3(0.62, 0.56, 1.00);
	vec3 c2 = vec3(1.00, 0.58, 0.92);
	float x = fract(t) * 3.0;
	if (x < 1.0)
		return mix(c0, c1, smoothstep(0.0, 1.0, x));
	if (x < 2.0)
		return mix(c1, c2, smoothstep(0.0, 1.0, x - 1.0));
	return mix(c2, c0, smoothstep(0.0, 1.0, x - 2.0));
}

void fragment() {
	vec2 uv = SCREEN_UV;
	vec2 tex_size = vec2(textureSize(page_buffer, 0));
	vec2 px = 1.0 / tex_size;
	float aspect = tex_size.x / tex_size.y;
	float t = TIME;
	vec4 base = texture(page_buffer, uv);
	vec3 col = base.rgb;
	float alpha = base.a;
	float lum = luma(col);

	// Static neutral halftone: kept extremely light so lines/text stay crisp.
	vec2 dots_uv = vec2(uv.x * aspect, uv.y) * halftone_density;
	vec2 dot_cell = fract(dots_uv) - 0.5;
	float darkness = 1.0 - smoothstep(0.10, 0.64, lum);
	float dot_radius = mix(0.07, 0.33, darkness);
	float dots = 1.0 - smoothstep(dot_radius - 0.035, dot_radius + 0.035, length(dot_cell));
	vec3 dotted = col * vec3(0.76, 0.84, 0.94) + ink_color * 0.050;
	col = mix(col, dotted, dots * halftone_strength * (0.35 + 0.65 * darkness) * base.a);

	// Shared coordinate for both kinds of foil bands (slight diagonal).
	float wave = uv.x + (uv.y - 0.5) * 0.10;

	// 1) Transition prism wipe. At sweep=0 the blade sits just off the right
	// edge (nothing revealed). At sweep=1 it has crossed the whole panel.
	// The cloth to the right of the blade is shown at full opacity and full
	// sharpness; only this ~4px anti-aliased blade edge is soft. All color and
	// alpha above are otherwise exactly the original UI.
	float front_x = mix(1.05, 0.25, sweep);
	float reveal_mask = smoothstep(front_x - px.x * 2.2, front_x + px.x * 2.2, uv.x);
	float sweep_x = front_x + 0.018;
	float sweep_delta = (wave - sweep_x) / 0.086;
	float sweep_band = exp(-sweep_delta * sweep_delta);
	float sweep_envelope = pow(max(sin(clamp(sweep, 0.0, 1.0) * 3.14159265), 0.0), 0.62);
	float sweep_energy = clamp(holo_amount, 0.0, 1.0) * sweep_envelope;

	// A hint of prismatic channel separation only at the moving band. The
	// green channel and the rest of the panel remain completely untouched.
	vec2 channel_shift = vec2(0.0017 * sweep_band * sweep_energy, 0.0);
	vec4 red_sample = texture(page_buffer, uv + channel_shift);
	vec4 blue_sample = texture(page_buffer, uv - channel_shift);
	vec3 fringed = vec3(red_sample.r, base.g, blue_sample.b);
	col = mix(col, fringed, 0.72 * sweep_band * sweep_energy);

	vec3 prism = spectral_palette(uv.y * 0.55 + wave * 1.10 + t * 0.035);
	// Fine luminous threads only inside the band — a jewel-like foil texture
	// rather than full-screen scan lines.
	float threads = pow(0.5 + 0.5 * sin((uv.x * 260.0 - t * 19.0) * 6.2831853), 6.0);
	col += prism * sweep_band * sweep_energy * 0.32;
	col += vec3(0.90, 0.97, 1.0) * pow(sweep_band, 3.0) * sweep_energy * 0.27;
	col += prism * threads * sweep_band * sweep_energy * 0.20;
	// Two crisp spectral ribbons trail/lead the soft band: cyan leading edge,
	// orchid trailing edge — the layered read that makes it look like foil
	// rather than a single white gloss.
	float lead_line = exp(-pow((wave - sweep_x - 0.058) / 0.017, 2.0));
	float trail_line = exp(-pow((wave - sweep_x + 0.070) / 0.022, 2.0));
	col += spectral_palette(0.05 + uv.y * 0.20 + t * 0.035) * lead_line * sweep_energy * 0.27;
	col += spectral_palette(0.52 + uv.y * 0.16 + t * 0.035) * trail_line * sweep_energy * 0.18;

	// Sparse four-point sparkles live only inside the moving band, like light
	// catching the facets of holographic foil.
	vec2 spark_grid = vec2((wave - sweep_x) * 10.0, uv.y * 11.0);
	vec2 spark_id = floor(spark_grid);
	float spark_hash = random01(spark_id.x * 17.3 + spark_id.y * 41.7);
	vec2 spark_pos = fract(spark_grid) - 0.5
		- (vec2(fract(spark_hash * 7.3), fract(spark_hash * 11.9)) - 0.5) * 0.42;
	float spark_cross = max(0.0, 1.0 - abs(spark_pos.x) * 24.0 - abs(spark_pos.y) * 3.0)
		+ max(0.0, 1.0 - abs(spark_pos.y) * 24.0 - abs(spark_pos.x) * 3.0);
	float sparkles = max(0.0, spark_cross) * step(0.80, spark_hash);
	col += vec3(0.92, 0.98, 1.0) * sparkles * sweep_band * sweep_energy * 0.55;

	// 2) Idle holographic-foil glint. Much weaker and wider than the transition
	// band; it only catches brighter paint and leaves the muted blue UI quiet.
	float idle_x = mix(0.26, 1.06, fract(t * 0.14));
	float idle_delta = (wave + (uv.y - 0.5) * 0.16 - idle_x) / 0.062;
	float idle_band = exp(-idle_delta * idle_delta);
	vec3 idle_tint = spectral_palette(uv.y * 0.80 + wave * 1.25 + t * 0.030);
	float idle_weight = idle_strength * idle_band * (0.30 + 0.70 * smoothstep(0.08, 0.66, lum));
	col += idle_tint * idle_weight;
	col += vec3(0.92, 0.98, 1.0) * pow(idle_band, 4.0) * idle_strength * 0.30;

	// Only clip the not-yet-swept part. The revealed part stays fully opaque
	// and crisp; this is a hard wipe, not a translucent fade or blur.
	COLOR = vec4(col, alpha * reveal_mask);
}
