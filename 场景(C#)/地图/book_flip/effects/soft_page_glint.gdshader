shader_type canvas_item;
render_mode unshaded, blend_add;

// Optional example effect. Add soft_page_glint.tscn under a SpreadPage's
// EffectLayer in the editor and it will live inside that page's SubViewport. Because the
// paper samples the finished ViewportTexture, this warm diagonal sheen bends,
// shades and flips together with the page rather than floating above the book.
uniform float strength : hint_range(0.0, 0.6) = 0.16;
uniform float speed : hint_range(0.0, 0.5) = 0.065;
uniform float band_center : hint_range(0.2, 0.8) = 0.54;
uniform float band_width : hint_range(0.02, 0.3) = 0.105;

void fragment() {
	float travel = fract(UV.x * 0.80 + UV.y * 0.55 - TIME * speed + 0.15);
	float wide = exp(-pow((travel - band_center) / band_width, 2.0));
	float fine = exp(-pow((travel - band_center) / (band_width * 0.34), 2.0));
	// Fade a little near the paper edges so the glint never fights the frame.
	float edge_soft = smoothstep(0.0, 0.12, UV.x) * smoothstep(0.0, 0.12, 1.0 - UV.x)
		* smoothstep(0.0, 0.10, UV.y) * smoothstep(0.0, 0.10, 1.0 - UV.y);
	float glow = (wide + 0.32 * fine) * edge_soft * strength;
	COLOR = vec4(1.0, 0.86, 0.62, glow);
}
