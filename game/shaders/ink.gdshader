// Contorno de tinta: escurece onde a profundidade "quebra" (silhuetas e quinas).
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, depth_test_disabled, fog_disabled;

uniform sampler2D screen_tex : hint_screen_texture, filter_linear;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest;
uniform float thickness = 1.0; // em pixels a 900 linhas
uniform float ink_strength : hint_range(0.0, 1.0) = 0.35; // só um traço: silhueta sem cara de desenho

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

float inverse_depth(vec2 uv, mat4 inv_projection) {
	vec4 view = inv_projection * vec4(uv * 2.0 - 1.0, textureLod(depth_tex, uv, 0.0).r, 1.0);
	return view.w / -view.z;
}

void fragment() {
	vec2 px = max(thickness * VIEWPORT_SIZE.y / 900.0, 1.0) / VIEWPORT_SIZE;
	float center = inverse_depth(SCREEN_UV, INV_PROJECTION_MATRIX);
	// 1/z varia linearmente numa superfície plana: a segunda derivada só reage a bordas.
	float horizontal = inverse_depth(SCREEN_UV + vec2(px.x, 0), INV_PROJECTION_MATRIX) + inverse_depth(SCREEN_UV - vec2(px.x, 0), INV_PROJECTION_MATRIX) - 2.0 * center;
	float vertical = inverse_depth(SCREEN_UV + vec2(0, px.y), INV_PROJECTION_MATRIX) + inverse_depth(SCREEN_UV - vec2(0, px.y), INV_PROJECTION_MATRIX) - 2.0 * center;
	vec2 d = px * 0.707;
	float diagonal = inverse_depth(SCREEN_UV + d, INV_PROJECTION_MATRIX) + inverse_depth(SCREEN_UV - d, INV_PROJECTION_MATRIX) - 2.0 * center;
	float other = inverse_depth(SCREEN_UV + vec2(d.x, -d.y), INV_PROJECTION_MATRIX) + inverse_depth(SCREEN_UV + vec2(-d.x, d.y), INV_PROJECTION_MATRIX) - 2.0 * center;
	float crease = max(abs(horizontal) + abs(vertical), abs(diagonal) + abs(other));
	float edge = smoothstep(0.01, 0.055, crease / max(center, 0.0001));
	edge *= smoothstep(0.012, 0.08, center); // some na distância
	vec3 color = texture(screen_tex, SCREEN_UV).rgb;
	ALBEDO = mix(color, color * 0.12 + vec3(0.006, 0.003, 0.016), edge * ink_strength);
}
