// Acabamento da imagem: saturação, grão, vinheta e borda vermelha ao levar dano.
shader_type canvas_item;

uniform sampler2D screen_tex : hint_screen_texture, filter_linear;
uniform float damage = 0.0;
uniform float danger = 0.0;
uniform float saturation = 0.82;
uniform float grain_strength = 0.014;
uniform float vignette_strength = 0.42;
uniform float base_aberration = 0.0;

float hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }

void fragment() {
	vec2 offset = SCREEN_UV - 0.5;
	// Aberração cromática leve, mais forte quando apanha.
	vec2 split = offset * (base_aberration + damage * 0.012);
	vec3 color = vec3(texture(screen_tex, SCREEN_UV + split).r, texture(screen_tex, SCREEN_UV).g, texture(screen_tex, SCREEN_UV - split).b);
	float gray = dot(color, vec3(0.299, 0.587, 0.114));
	color = mix(vec3(gray), color, saturation);
	color += (hash(floor(FRAGCOORD.xy / 2.0) + fract(TIME * 13.0)) - 0.5) * grain_strength;
	color += vec3(0.0, 0.002, 0.008) * (1.0 - smoothstep(0.0, 0.35, gray)); // sombras levemente frias
	float edge = smoothstep(0.25, 0.8, length(offset));
	color *= 1.0 - edge * vignette_strength;
	float pulse = danger * (0.6 + 0.4 * sin(TIME * 5.0));
	color = mix(color, vec3(0.55, 0.0, 0.04), clamp(edge * (damage * 1.4 + pulse), 0.0, 0.85));
	COLOR = vec4(color, 1.0);
}
