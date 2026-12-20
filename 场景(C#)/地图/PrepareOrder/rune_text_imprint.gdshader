shader_type canvas_item;
render_mode unshaded;

// “关卡名 + 关卡说明”专用的古金咒印显影。
// 每行文字位于独立的 CanvasGroup 中：group_buffer 已是正确解析 MSDF 字体、
// 描边与透明度的 RGBA 结果，因此这里只做文字层面的魔法显影。
//
// imprint: 该行从无到有的显影进度；sweep: 与 ready_page_holo.gdshader 同步的
// 纸面擦除。一个字的笔画只有最前方的一小圈被熔金照亮，紧接着便恢复原字色，
// 灵光和金屑只在显影前沿出现，不会留下常亮描边或糊成一团。
uniform sampler2D group_buffer : hint_screen_texture, filter_linear, repeat_disable;

// 实际字形范围（不是 Label 的整块留白），归一化到屏幕 UV。
uniform vec4 ink_rect = vec4(0.0, 0.0, 1.0, 1.0);
uniform float seed = 0.0;
uniform float imprint : hint_range(0.0, 1.0) = 0.0;
uniform float sweep : hint_range(0.0, 1.0) = 1.0;
uniform vec3 ancient_gold : source_color = vec3(1.0, 0.70, 0.27);
uniform vec3 molten_gold : source_color = vec3(1.0, 0.91, 0.66);
uniform vec3 ember : source_color = vec3(0.84, 0.38, 0.09);
uniform float glow_strength : hint_range(0.0, 2.0) = 1.0;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

vec2 hash22(vec2 p) {
	float n = hash21(p);
	return vec2(n, hash21(p + n * 17.0));
}

float value_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

float gauss(float value, float center, float width) {
	float q = (value - center) / width;
	return exp(-q * q);
}

// 两圈低采样模糊：只取字形周围一小圈作为柔光，避免出现整字发白的光块。
float blurred_glyph_alpha(vec2 uv, vec2 texel) {
	float total = texture(group_buffer, uv).a * 1.15;
	vec2 r1 = texel * 3.5;
	vec2 r2 = texel * 9.0;
	const vec2 k = vec2(0.70710678);

	total += 0.62 * (
		texture(group_buffer, uv + r1).a
		+ texture(group_buffer, uv - r1).a
		+ texture(group_buffer, uv + vec2(r1.x, 0.0)).a
		+ texture(group_buffer, uv - vec2(r1.x, 0.0)).a
		+ texture(group_buffer, uv + vec2(0.0, r1.y)).a
		+ texture(group_buffer, uv - vec2(0.0, r1.y)).a
		+ texture(group_buffer, uv + r1 * k).a
		+ texture(group_buffer, uv - r1 * k).a
	);
	total += 0.90 * (
		texture(group_buffer, uv + r2).a
		+ texture(group_buffer, uv - r2).a
		+ texture(group_buffer, uv + vec2(r2.x, 0.0)).a
		+ texture(group_buffer, uv - vec2(r2.x, 0.0)).a
		+ texture(group_buffer, uv + vec2(0.0, r2.y)).a
		+ texture(group_buffer, uv - vec2(0.0, r2.y)).a
		+ texture(group_buffer, uv + r2 * k).a
		+ texture(group_buffer, uv - r2 * k).a
	);
	return total / 14.05;
}

// 必须与 ready_page_holo.gdshader 的纸边保持同一形状，否则文字会先于
// 羊皮纸出现，或者被已揭开的纸面切掉。
float paper_wipe_mask(vec2 uv, vec2 texel, float paper_sweep) {
	float front_x = mix(1.05, 0.25, paper_sweep);
	float envelope = pow(max(sin(clamp(paper_sweep, 0.0, 1.0) * 3.14159265), 0.0), 0.62);
	float wobble = (
		sin(uv.y * 57.0 + 1.2) * 0.0042
		+ sin(uv.y * 21.0 + 0.5) * 0.0060
		+ sin(uv.y * 123.0 + 2.1) * 0.0016
	) * envelope;
	float boundary = front_x + wobble;
	float feather = texel.x * 2.2;
	return smoothstep(boundary - feather, boundary + feather, uv.x);
}

void fragment() {
	vec2 texel = 1.0 / vec2(textureSize(group_buffer, 0));
	vec4 source = texture(group_buffer, SCREEN_UV);
	vec2 p = (SCREEN_UV - ink_rect.xy) / ink_rect.zw;

	// 从左向右、略带右上到左下的斜势显影。两层低频噪声让前沿像被墨笔
	// 轻轻推开，而不是一条几何直线；这里不再按等宽字格硬切，因此数字、
	// 连字符和中文混排的“关卡1-1”也能顺着真实字形连续显形。
	float flow = value_noise(vec2(p.x * 11.0 + seed * 7.0 - TIME * 0.18, p.y * 6.0 + seed * 11.0));
	float grain = value_noise(vec2(p.x * 37.0 + seed * 13.0, p.y * 23.0 - TIME * 0.8));
	float order = clamp(p.x * 0.90 + p.y * 0.07 + (flow - 0.5) * 0.15 + (grain - 0.5) * 0.035, 0.0, 1.0);

	float feather = 0.010;
	float head = mix(-0.04, 1.10, clamp(imprint, 0.0, 1.0));
	float front = head - order;
	float visible = smoothstep(-feather, feather, front);

	// 只有前沿约 2–5px 的笔画被熔金覆盖，后面的笔画立刻保持原来的橙褐色
	// 或灰白色，文字始终清晰、不会整字发黄发白。
	float fresh = 1.0 - smoothstep(0.012, 0.075, front);
	float life = smoothstep(0.0, 0.04, imprint) * (1.0 - smoothstep(0.93, 1.0, imprint));

	float halo_alpha = blurred_glyph_alpha(SCREEN_UV, texel);
	float soft_presence = smoothstep(0.015, 0.34, halo_alpha);
	float breathing = 0.72 + 0.28 * sin(
		p.x * 26.0 + p.y * 14.0 - TIME * 4.2 + seed * 9.0
		+ sin(p.y * 7.0 + TIME * 0.9) * 1.3
	);
	float halo_band = gauss(front, 0.02, 0.05) + 0.25 * gauss(front, 0.11, 0.11);
	float halo = clamp(soft_presence * halo_band * life * breathing * glow_strength, 0.0, 1.0);

	vec3 aura_color = mix(ember, ancient_gold, smoothstep(0.03, 0.30, halo_alpha));
	vec3 glyph_color = mix(source.rgb, molten_gold, fresh * 0.82);
	glyph_color += ancient_gold * fresh * 0.12 * life;

	float core_alpha = source.a * visible;
	float glow_alpha = halo * 0.46;
	float out_alpha = core_alpha + (1.0 - core_alpha) * glow_alpha;
	vec3 out_rgb = (glyph_color * core_alpha + aura_color * glow_alpha * (1.0 - core_alpha))
		/ max(out_alpha, 0.0001);

	// 稀疏上升金屑：只在正在显影的横向位置附近和两行文字的上下边缘出现。
	// 每颗金屑按自己的相位向上飘并淡入淡出，不再铺满整行文字。
	vec2 ink_pixels = (SCREEN_UV - ink_rect.xy) / texel;
	vec2 ink_size_px = ink_rect.zw / texel;
	vec2 cell_size = vec2(18.0, 18.0);
	vec2 spark_uv = (ink_pixels + vec2(0.0, ink_size_px.y * 0.45)) / cell_size
		+ vec2(seed * 9.1, seed * 3.7);
	vec2 cell = floor(spark_uv);
	vec2 local = fract(spark_uv);
	vec2 rnd = hash22(cell + seed * 19.3);
	float rise = fract(rnd.y * 1.73 - TIME * (0.26 + 0.32 * rnd.x));
	vec2 delta = vec2(
		(local.x - (0.22 + 0.56 * rnd.x)) * cell_size.x,
		(local.y - rise) * cell_size.y
	);
	float arm_x = pow(max(0.0, 1.0 - abs(delta.x) / 2.2), 2.0) * max(0.0, 1.0 - abs(delta.y) / 0.8);
	float arm_y = pow(max(0.0, 1.0 - abs(delta.y) / 2.2), 2.0) * max(0.0, 1.0 - abs(delta.x) / 0.8);
	float star_core = pow(max(0.0, 1.0 - length(delta) / 2.1), 2.0);
	float star = max(arm_x, arm_y) + star_core * 0.62;

	float spark_life = smoothstep(0.0, 0.12, rise) * (1.0 - smoothstep(0.78, 1.0, rise));
	float twinkle = 0.45 + 0.55 * (0.5 + 0.5 * sin(TIME * (3.0 + 4.0 * rnd.x) + rnd.y * 36.0));
	float front_cell_x = head * (ink_size_px.x / cell_size.x);
	float near_front_x = smoothstep(2.2, 0.25, abs(cell.x + 0.5 - front_cell_x));
	float vertical_band = smoothstep(-0.55, -0.25, p.y) * (1.0 - smoothstep(1.05, 1.30, p.y));
	float wave_life = smoothstep(0.0, 0.06, imprint) * (1.0 - smoothstep(0.95, 1.0, imprint));
	float spark = star * spark_life * twinkle * near_front_x * vertical_band
		* wave_life * 0.88 * glow_strength;
	spark = clamp(spark, 0.0, 1.0);

	// 一个始终贴着显影前沿的笔尖星芒：四道细长光芒随落印位置从左向右移动，
	// 在行首上方轻轻浮动、呼吸。相比随机金屑，它给了“是谁在书写”一个
	// 明确的视觉焦点；结束后同样淡出为零，不留下常亮高光。
	float nib_y = 0.035 + 0.055 * sin(head * 11.0 + seed * 7.0 + TIME * 2.6);
	vec2 nib_d = vec2((p.x - head) * ink_size_px.x, (p.y - nib_y) * ink_size_px.y);
	float nib_arm_x = pow(max(0.0, 1.0 - abs(nib_d.x) / 5.2), 2.0)
		* max(0.0, 1.0 - abs(nib_d.y) / 1.05);
	float nib_arm_y = pow(max(0.0, 1.0 - abs(nib_d.y) / 5.2), 2.0)
		* max(0.0, 1.0 - abs(nib_d.x) / 1.05);
	float nib_core = pow(max(0.0, 1.0 - length(nib_d) / 3.0), 2.0);
	float nib = clamp(max(nib_arm_x, nib_arm_y) + nib_core * 0.72, 0.0, 1.0);
	nib *= wave_life * smoothstep(0.015, 0.06, head) * (1.0 - smoothstep(0.92, 1.0, head));
	nib *= glow_strength;

	float glint_alpha = max(spark, nib);
	float final_alpha = max(out_alpha, glint_alpha);
	vec3 glint_color = mix(ancient_gold, molten_gold, clamp(max(nib * 0.9, spark * 0.75), 0.0, 1.0));
	vec3 final_rgb = mix(out_rgb, glint_color, glint_alpha / max(final_alpha, 0.0001));
	float paper_mask = paper_wipe_mask(SCREEN_UV, texel, sweep);
	COLOR = vec4(final_rgb, final_alpha * paper_mask);
}
