shader_type canvas_item;
render_mode unshaded, blend_mix;

// One Uniform set per physical paper surface.  A right-side page samples the
// right half of `front_tex`; after the turn, the back side samples the left
// half of `back_tex`, mirrored along U so the artwork reads correctly on the left.
// Both inputs are ViewportTextures produced by PageContainer's SubViewports.
uniform sampler2D front_tex : filter_linear, repeat_disable;
uniform sampler2D back_tex : filter_linear, repeat_disable;

uniform float page_width = 840.0;
uniform float page_height = 945.0;
uniform float corner_radius = 15.0;
uniform float corner_softness = 0.8;
uniform float fold_narrow_width = 18.5;
uniform float fold_wide_width = 101.0;
uniform float fold_narrow_amount = 0.285;
uniform float fold_wide_amount = 0.052;

// ArrayMesh vertex attributes:
//   UV     = (s, v): 0 at the spine / top, 1 at the free edge / bottom
//   COLOR  = vertex light in RGB; alpha 1 = front page, 0 = back page
varying vec2 page_param;
varying vec3 page_light;
varying float page_side;

void vertex() {
	page_param = UV;
	page_light = COLOR.rgb;
	page_side = COLOR.a;
}

void fragment() {
	float s = page_param.x;
	float v = page_param.y;

	// Automatic two-page split of one 1920×1080 SubViewport image.
	vec4 surface;
	if (page_side > 0.5) {
		// Right page, showing its front: [960,1920) of the spread.
		surface = texture(front_tex, vec2(0.5 + 0.5 * s, v));
	} else {
		// Left page, showing its back: [0,960), outer edge to spine.
		surface = texture(back_tex, vec2(0.5 * (1.0 - s), v));
	}

	// Gutter valley shading is evaluated on the paper itself, so SubViewport
	// effects and page artwork receive exactly the same fold shadows.
	float from_fold = s * page_width;
	float fold = 1.0 - fold_narrow_amount * exp(-from_fold / fold_narrow_width)
		- fold_wide_amount * exp(-from_fold / fold_wide_width);

	// Antialiased rounded outer corners (only the free edge, not the spine).
	float dx = (1.0 - s) * page_width;
	float py = v * page_height;
	float dy = min(py, page_height - py);
	vec2 corner_q = vec2(max(corner_radius - dx, 0.0), max(corner_radius - dy, 0.0));
	float inside = min(min(dx, dy), corner_radius - length(corner_q));
	float coverage = smoothstep(-corner_softness, corner_softness, inside);

	COLOR = vec4(surface.rgb * page_light * fold, surface.a * coverage);
}
