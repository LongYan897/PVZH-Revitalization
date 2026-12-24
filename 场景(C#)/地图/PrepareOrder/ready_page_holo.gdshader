shader_type canvas_item;
render_mode unshaded;

// Warm parchment-edge reveal for the Battle Preparation menu.
// Filename/class names are legacy; the look is no longer a neon hologram.
// The original UI colours and alpha are kept. During sweep, only the not-yet-
// revealed part is clipped (hard, fibre-rough paper edge). Immediately inside
// the edge a thin ink line, a warm gold bevel and a short paper-curl shadow
// give the wipe the look of a physical sheet being uncovered. There is no
// fade, blur, cyan glow, scanline, or prism rainbow.
//
// CanvasGroup exposes its isolated child buffer through the screen texture in
// Godot 4.8 (the regular TEXTURE slot is white for CanvasGroup materials).
uniform sampler2D page_buffer : hint_screen_texture, filter_linear, repeat_disable;
uniform float holo_amount : hint_range(0.0, 1.0) = 0.0;
uniform float sweep : hint_range(0.0, 1.0) = 1.0;
uniform vec3 ink_color : source_color = vec3(0.24, 0.145, 0.075);
uniform vec3 gold_color : source_color = vec3(1.0, 0.87, 0.59);

void fragment() {
	vec2 uv = SCREEN_UV;
	vec2 tex_size = vec2(textureSize(page_buffer, 0));
	vec2 px = 1.0 / tex_size;

	vec4 base = texture(page_buffer, uv);
	vec3 col = base.rgb;
	float alpha = base.a;

	// same front_x range as ReadyPageHologram.ApplySweep (particle emitter
	// follows the same value). The envelope is zero at both ends.
	float front_x = mix(1.05, 0.25, sweep);
	float envelope = pow(max(sin(clamp(sweep, 0.0, 1.0) * 3.14159265), 0.0), 0.62);
	float energy = clamp(holo_amount, 0.0, 1.0) * envelope;

	// Fibre-rough paper edge: a few fixed-frequency waves in Y, damped to zero
	// at both ends of the sweep. It makes the boundary read as a torn/softly
	// deckled paper edge rather than a perfect digital vertical line.
	float wobble = (
		sin(uv.y * 57.0 + 1.2) * 0.0042
		+ sin(uv.y * 21.0 + 0.5) * 0.0060
		+ sin(uv.y * 123.0 + 2.1) * 0.0016
	) * envelope;
	float boundary = front_x + wobble;
	float feather = px.x * 2.2;
	float reveal_mask = smoothstep(boundary - feather, boundary + feather, uv.x);

	// Light and shadow on the revealed side of the moving edge. edge_d is in
	// screen-width units, positive toward the already-uncovered paper.
	float edge_d = uv.x - boundary;
	// A readable, tactile deckled lip: a dark ink-brown torn edge, a narrow
	// cream-parched highlight, a wide embossed gold band and a longer soft
	// paper-curl shadow. The bands are deliberately wider than before so the
	// wipe is visible against both the painted map and the light parchment.
	float ink_deckle = exp(-pow((edge_d - 0.0040) / 0.0060, 2.0));
	float cream_line = exp(-pow((edge_d - 0.0110) / 0.0030, 2.0));
	float gold_line = exp(-pow((edge_d - 0.0120) / 0.0045, 2.0));
	float gold_band = exp(-pow((edge_d - 0.0260) / 0.0170, 2.0));
	float paper_curl = exp(-pow((edge_d - 0.0580) / 0.0400, 2.0));
	float fibre_breakup = 0.68 + 0.32 * sin(uv.y * 151.0 + uv.x * 17.0);
	float fibre_fine = 0.80 + 0.20 * sin(uv.y * 331.0 + uv.x * 41.0);

	col = mix(col, ink_color, ink_deckle * energy * (0.64 + 0.18 * fibre_breakup) * base.a);
	col = mix(col, vec3(1.0, 0.955, 0.80), cream_line * energy * (0.55 + 0.25 * fibre_fine) * base.a);
	col += gold_color * gold_band * energy * 0.42 * fibre_breakup * base.a;
	col += vec3(1.0, 0.72, 0.30) * gold_line * energy * 0.30 * fibre_breakup * base.a;
	// A little warm shimmer running along the leaf-gold edge.
	float glint = pow(0.5 + 0.5 * sin(uv.y * 42.0 + TIME * 1.7), 8.0);
	col += vec3(1.0, 0.95, 0.78) * gold_band * energy * glint * 0.18 * base.a;
	// Longer, deeper curl shadow gives the moving edge physical paper thickness.
	col *= 1.0 - 0.34 * paper_curl * energy * base.a;

	// No global fade. The cut is only at the moving paper edge (~4px AA);
	// every revealed pixel is the full, crisp, opaque original UI.
	COLOR = vec4(col, alpha * reveal_mask);
}
