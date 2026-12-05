shader_type canvas_item;

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float edge_softness : hint_range(0.0, 0.05) = 0.005;
uniform float gray_brightness : hint_range(0.0, 1.0) = 0.35;
uniform vec3 gray_tint : source_color = vec3(1.0, 1.0, 1.0);

void fragment() {
    vec4 tex = texture(TEXTURE, UV);

    float lum = dot(tex.rgb, vec3(0.299, 0.587, 0.114));
    vec3 grayColor = vec3(lum * gray_brightness) * gray_tint;

    float fromRight = 1.0 - UV.x;

    float center = progress * (1.0 + 2.0 * edge_softness) - edge_softness;
    float mask = smoothstep(center - edge_softness, center + edge_softness, fromRight);

    vec3 rgb = mix(grayColor, tex.rgb, mask);

    COLOR = vec4(rgb, tex.a);
}