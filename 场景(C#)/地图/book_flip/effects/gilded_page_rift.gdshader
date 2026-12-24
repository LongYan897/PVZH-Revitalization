shader_type canvas_item;
render_mode unshaded, blend_mix;

// 鎏金书缝 · Gilded Page Rift
// -----------------------------------------------------------------------------
// A full-screen, scene-independent cover/reveal transition for BookFlip's Start
// button. It only draws the veil; the destination scene stays underneath and is
// revealed through the opening (no screen-texture feedback, so it is safe to
// place above every CanvasLayer, including 1280×720 SubViewport scenes).
//
// cover  0 → 1 : an ink tide blooms from `focal`, raggedly edged in antique gold
// cover == 1   : deep teal-black paper with a breathing gilded spine seam
// reveal 0 → 1 : the spine opens like a book, its gold-rimmed rift unveiling
//                whatever the next scene is drawing (e.g. the battle board)
// -----------------------------------------------------------------------------
// motion_time is advanced by GildedPageRiftOverlay.cs (see that script).

group_uniforms stage;
uniform float cover : hint_range(0.0, 1.0) = 0.0;
uniform float reveal : hint_range(0.0, 1.0) = 0.0;
// Driven by GildedPageRiftOverlay._Process (not TIME), so it can be frozen
// while the destination scene is being attached under the opaque ink sheet.
uniform float motion_time = 0.0;
// Click point of the Start button in normalized viewport coordinates.
uniform vec2 focal = vec2(0.712, 0.905);
uniform float aspect_ratio = 1.7777778;
uniform float cover_radius = 2.08;

group_uniforms palette;
uniform vec4 ink_deep : source_color = vec4(0.012, 0.032, 0.042, 1.0);
uniform vec4 ink_soft : source_color = vec4(0.060, 0.150, 0.156, 1.0);
uniform vec4 parchment : source_color = vec4(0.50, 0.32, 0.17, 1.0);
uniform vec4 gilt : source_color = vec4(1.0, 0.68, 0.24, 1.0);
uniform vec4 gilt_hot : source_color = vec4(1.0, 0.91, 0.62, 1.0);
uniform vec4 ember : source_color = vec4(0.92, 0.36, 0.08, 1.0);

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

vec2 hash_gradient(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973));
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.xx + p3.yz) * p3.zy) * 2.0 - 1.0;
}

float gradient_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
	float a = dot(hash_gradient(i), f);
	float b = dot(hash_gradient(i + vec2(1.0, 0.0)), f - vec2(1.0, 0.0));
	float c = dot(hash_gradient(i + vec2(0.0, 1.0)), f - vec2(0.0, 1.0));
	float d = dot(hash_gradient(i + vec2(1.0, 1.0)), f - vec2(1.0, 1.0));
	return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

float fbm(vec2 p) {
	float sum = 0.0;
	float amp = 0.5;
	mat2 turn = mat2(vec2(0.80, 0.60), vec2(-0.60, 0.80));
	for (int i = 0; i < 4; i++) {
		sum += gradient_noise(p) * amp;
		p = turn * p * 2.03 + vec2(17.1, 9.2);
		amp *= 0.5;
	}
	// Keep a 0..1 range: all downstream thresholds were authored against it.
	return clamp(0.5 + sum * 0.92, 0.0, 1.0);
}

void fragment() {
	vec2 uv = UV;
	vec2 size = vec2(aspect_ratio, 1.0);
	vec2 p = uv * size;
	float t = motion_time;

	// -------------------------------------------------------------------------
	// 1. Ink tide. A noisy radial front expands from the clicked Start button.
	// -------------------------------------------------------------------------
	vec2 rel = (uv - focal) * size;
	float dist = length(rel);
	float angle = atan(rel.y, rel.x);
	float tide_big = fbm(p * 4.2 + vec2(4.7, 9.1));
	float tide_fine = fbm(p * 13.0 - vec2(2.1, 5.3));
	float ragged = (tide_big - 0.5) * 0.20 + (tide_fine - 0.5) * 0.030;
	ragged += 0.026 * sin(angle * 7.0 + dist * 5.5 + t * 0.45);

	float radius = mix(-0.10, cover_radius, cover);
	float front = dist + ragged - radius; // negative = already flooded
	float cover_alpha = (1.0 - smoothstep(-0.012, 0.012, front))
		* smoothstep(0.0, 0.025, cover);

	// -------------------------------------------------------------------------
	// 2. Ink body: deep teal-black paper currents, grain and a warm inner bloom.
	// -------------------------------------------------------------------------
	float grain = fbm(p * 36.0 + vec2(1.0, 2.0));
	float cloud = fbm(p * 3.4 + vec2(0.0, 1.9) + vec2(t * 0.015, 0.0));
	float warp = fbm(p * 6.0 + cloud * 1.7);
	float current = fbm(p * vec2(3.2, 7.0) + vec2(warp * 2.4, -cloud * 1.8));
	float bands = smoothstep(0.30, 0.80, current);
	float ridge_seed = fbm(p * 2.6 + vec2(11.0, 3.0) + cloud);
	float ridge = 1.0 - smoothstep(0.025, 0.095, abs(ridge_seed - 0.5));

	vec3 col = mix(ink_deep.rgb, ink_soft.rgb, 0.22 + 0.62 * bands);
	col = mix(col, col * 0.58, ridge * 0.46);
	col += (grain - 0.5) * 0.020;

	// Warm parchment stain pulled in just behind the advancing gold edge.
	float inner_bloom = exp(min(front, 0.0) / 0.075);
	col = mix(col, parchment.rgb * 0.54, inner_bloom * 0.40);

	// Sparse ember dust caught in the ink currents.
	float dust_field = fbm(p * vec2(24.0, 30.0) + vec2(t * 0.04, -t * 0.07));
	float dust = smoothstep(0.66, 0.84, dust_field) * (0.35 + 0.65 * bands);
	col += ember.rgb * dust * 0.07;

	// -------------------------------------------------------------------------
	// 3. Cover edge: a broken gilded line and its amber halo.
	// -------------------------------------------------------------------------
	// The bright line sits just inside the opaque side of the front so it stays
	// crisp instead of being averaged away by the anti-aliased alpha edge.
	float edge_phase = front + 0.020;
	float edge_break = smoothstep(0.18, 0.68, tide_fine + 0.11 * sin(angle * 13.0 + dist * 22.0));
	float gilt_halo = exp(-abs(front + 0.026) / 0.088);
	float gilt_line = exp(-abs(edge_phase) / 0.0115) * mix(0.72, 1.0, edge_break);
	float gilt_core = exp(-abs(edge_phase) / 0.0048) * mix(0.55, 1.0, edge_break);
	col += gilt.rgb * gilt_halo * 0.42;
	col += ember.rgb * exp(-abs(front + 0.060) / 0.050) * 0.15;
	col = mix(col, gilt.rgb, clamp(gilt_line * 0.88, 0.0, 1.0));
	col = mix(col, gilt_hot.rgb, clamp(gilt_core * 0.90, 0.0, 1.0));

	// A scatter of tiny torn-paper embers tracking the advancing front.
	vec2 spark_grid = p * 92.0;
	vec2 spark_cell = floor(spark_grid);
	vec2 spark_local = fract(spark_grid) - 0.5;
	float spark_seed = hash21(spark_cell + 7.0);
	vec2 spark_shift = vec2(hash21(spark_cell + 1.0), hash21(spark_cell + 2.0)) - 0.5;
	float spark_dot = smoothstep(0.105, 0.0, length(spark_local + spark_shift * 0.62));
	float spark_twinkle = 0.55 + 0.45 * sin(t * (2.2 + spark_seed * 5.0) + spark_seed * 31.0);
	float sparks = step(0.86, spark_seed) * spark_dot * spark_twinkle
		* exp(-abs(front + 0.018) / 0.17) * smoothstep(0.0, 0.03, cover);
	col += ember.rgb * sparks * 1.35;

	// -------------------------------------------------------------------------
	// 4. The spine seam. At full cover it is the only bright feature left, and
	//    it becomes the seed of the reveal rift.
	// -------------------------------------------------------------------------
	float seam_alpha = smoothstep(0.55, 1.0, cover);
	float spine_x = (uv.x - 0.5) * aspect_ratio;
	float seam_fall = 1.0 - smoothstep(0.34, 0.53, abs(uv.y - 0.5));
	float seam_breath = 0.78 + 0.22 * sin(t * 1.6);
	float seam_width = 0.82 + 0.36 * fbm(vec2(uv.y * 5.0, 2.0 + t * 0.05));
	float seam_core = exp(-abs(spine_x) / (0.0033 * seam_width));
	float seam_body = exp(-abs(spine_x) / (0.0125 * seam_width));
	float seam_soft = exp(-abs(spine_x) / (0.060 * seam_width));
	float seam_grain = 0.78 + 0.22 * sin(uv.y * 41.0 + t * 0.65) * sin(uv.y * 13.0 - t * 0.33);
	col += gilt.rgb * seam_soft * 0.44 * seam_fall * seam_alpha * seam_breath;
	col += ember.rgb * exp(-abs(spine_x) / 0.030) * 0.22 * seam_fall * seam_alpha * seam_breath;
	col = mix(col, gilt.rgb, clamp(seam_body * seam_grain * seam_fall * seam_alpha, 0.0, 1.0));
	col = mix(col, gilt_hot.rgb, clamp(seam_core * seam_grain * seam_fall * seam_alpha, 0.0, 1.0));

	// -------------------------------------------------------------------------
	// 5. Reveal rift. It starts as a narrow vertical slit (the book's gutter)
	//    and opens sideways into a noisy, gilded-edged almond. Pixels inside
	//    the opening are made transparent, unveiling the live destination.
	// -------------------------------------------------------------------------
	float reveal_gate = smoothstep(0.0, 0.028, reveal);
	float open_x = mix(0.045, 0.56, smoothstep(0.0, 0.78, reveal));
	float open_y = mix(0.34, 0.58, smoothstep(0.0, 0.55, reveal));
	vec2 rift_p = vec2((uv.x - 0.5) * aspect_ratio, uv.y - 0.5);
	vec2 rift_uv = rift_p / vec2(open_x * aspect_ratio, open_y);
	float rift_noise = fbm(p * 5.0 + vec2(3.3, 7.7));
	float rift_dist = length(rift_uv)
		+ (rift_noise - 0.5) * 0.30
		+ 0.035 * sin(uv.y * 23.0 + t * 0.55) * sin(uv.y * 9.0 - t * 0.25);
	// Hold the opening back a little mid-way (25% linear + 75% quadratic) so
	// the final gilded corners clear exactly as the tween reaches 1, instead
	// of the scene being fully revealed during the last third of the motion.
	float hole_amount = 1.52 * mix(reveal * reveal, reveal, 0.25);
	float hole_sdf = rift_dist - hole_amount; // negative = open hole
	float hole_mask = (1.0 - smoothstep(-0.020, 0.020, hole_sdf)) * reveal_gate;

	float rim_break = smoothstep(0.20, 0.66, fbm(p * vec2(20.0, 12.0) + vec2(8.1, 1.7)));
	float rim_fade = reveal_gate * (1.0 - smoothstep(0.985, 1.0, reveal));
	// Like the cover edge, the gold rim lives slightly inside the ink side, so
	// its core is fully opaque and reads as a molten gilded page edge.
	float rim_phase = hole_sdf - 0.026;
	float rim_halo = exp(-abs(rim_phase) / 0.078);
	float rim_core = exp(-abs(rim_phase) / 0.0125) * mix(0.58, 1.0, rim_break);
	float rim_hot = exp(-abs(rim_phase) / 0.0048) * mix(0.55, 1.0, rim_break);
	float rim_shadow = exp(-max(hole_sdf, 0.0) / 0.085);
	col *= 1.0 - 0.20 * rim_shadow * rim_fade; // embossed, folded-paper shadow
	col += gilt.rgb * rim_halo * 0.46 * rim_fade;
	col += ember.rgb * exp(-abs(rim_phase - 0.03) / 0.04) * 0.22 * rim_fade;
	col = mix(col, gilt.rgb, clamp(rim_core * 0.88 * rim_fade, 0.0, 1.0));
	col = mix(col, gilt_hot.rgb, clamp(rim_hot * 0.90 * rim_fade, 0.0, 1.0));

	// A handful of sparks escaping the newly opened gutter.
	vec2 rift_spark_grid = p * 74.0;
	vec2 rift_spark_cell = floor(rift_spark_grid);
	vec2 rift_spark_local = fract(rift_spark_grid) - 0.5;
	float rift_seed = hash21(rift_spark_cell + 23.0);
	float rift_dot = smoothstep(0.12, 0.0, length(rift_spark_local));
	float rift_sparks = step(0.88, rift_seed) * rift_dot
		* exp(-abs(rim_phase) / 0.24) * rim_fade
		* (0.5 + 0.5 * sin(t * (2.5 + rift_seed * 4.0) + rift_seed * 17.0));
	col += gilt.rgb * rift_sparks * 1.25;

	float alpha = clamp(cover_alpha * (1.0 - hole_mask), 0.0, 1.0);
	if (alpha <= 0.002) {
		discard;
	}
	COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), alpha);
}
