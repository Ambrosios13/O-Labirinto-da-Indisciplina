// Pedra pintada, projetada pelo mundo (sem UV), com musgo e cor por região.
shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_schlick_ggx;

uniform sampler2D stone_tex : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D ground_tex : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform vec3 region_pos[16];
uniform vec3 region_color[16];
uniform int region_count = 0;

varying vec3 world_pos;
varying vec3 world_normal;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

float triplanar(sampler2D tex, vec3 p, vec3 w) {
	return texture(tex, p.zy).r * w.x + texture(tex, p.xz).r * w.y + texture(tex, p.xy).r * w.z;
}

// Sem seno: continua estável a centenas de metros do centro.
float hash(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}
float value_noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

// Inclina a normal conforme a "altura" pintada (gradiente de superfície).
vec3 bump(vec3 normal, vec3 position, float height) {
	vec3 sx = dFdx(position), sy = dFdy(position);
	vec3 r1 = cross(sy, normal), r2 = cross(normal, sx);
	float det = dot(sx, r1);
	vec3 gradient = sign(det) * (dFdx(height) * r1 + dFdy(height) * r2);
	return normalize(abs(det) * normal - gradient);
}

void fragment() {
	vec3 weight = pow(abs(world_normal), vec3(4.0));
	weight /= weight.x + weight.y + weight.z;
	bool floor_face = world_normal.y > 0.7;
	float paint = floor_face ? triplanar(ground_tex, world_pos * 0.28, weight) : triplanar(stone_tex, world_pos * 0.24, weight);

	// Região: a arena mais próxima tinge a pedra, e a cor ficar forte avisa que ela está perto.
	const vec3 neutral = vec3(0.56, 0.56, 0.58); // pedra cinza, quase sem cor
	vec3 tint = neutral;
	float strength = 0.0;
	for (int i = 0; i < region_count; i++) {
		float s = 1.0 - smoothstep(50.0, 170.0, distance(world_pos.xz, region_pos[i].xz));
		if (s > strength) {
			strength = s;
			tint = mix(neutral, region_color[i], s * 0.6);
		}
	}

	vec3 color = COLOR.rgb * (0.3 + paint * 1.35) * mix(vec3(1.0), tint * 1.2, 0.7);
	float gray = dot(color, vec3(0.3, 0.59, 0.11));
	color = mix(vec3(gray), color, 0.65); // dessatura a pintura: as cores ficam para as chamas
	float patch = value_noise(world_pos.xz * 0.7 + world_pos.y * 0.9) + value_noise(world_pos.zx * 2.3) * 0.35;
	// Duas oitavas finas esfarrapam a borda do musgo; os tufos variam de tom.
	float fray = value_noise(world_pos.xz * 7.0 + world_pos.y * 5.0) - 0.5;
	float tuft = value_noise(world_pos.xz * 19.0 + world_pos.y * 17.0);
	patch += fray * 0.22 + (tuft - 0.5) * 0.12;
	float moss = smoothstep(floor_face ? 0.9 : 0.8, floor_face ? 1.08 : 0.94, patch) * (1.0 - smoothstep(0.1, 2.2, world_pos.y)) * (floor_face ? 0.5 : 1.0);
	// Nas juntas o musgo se agarra mais que no topo da pedra.
	moss = clamp(moss * (1.45 - paint), 0.0, 1.0);
	color = mix(color, mix(vec3(0.07, 0.1, 0.06), vec3(0.15, 0.2, 0.1), tuft * tuft) * (0.5 + paint), moss);
	// Base das paredes um pouco mais escura: assenta a parede no chão.
	if (!floor_face) color *= mix(0.72, 1.0, smoothstep(0.0, 0.9, world_pos.y));

	// Umidade: manchas estáveis no mundo; a base das paredes escorre, o chão junta poças.
	float wet = smoothstep(0.52, 0.7, value_noise(world_pos.xz * 0.18 + 3.1) * 0.75 + value_noise(world_pos.xz * 0.9) * 0.25);
	if (!floor_face) wet = max(wet * 0.6, 1.0 - smoothstep(0.0, 1.4, world_pos.y)) * 0.8;
	float puddle = floor_face ? smoothstep(0.78, 0.84, value_noise(world_pos.xz * 0.22 + 7.7)) : 0.0;
	color *= mix(1.0, 0.68, max(wet, puddle));

	ALBEDO = color;
	float near = 1.0 - smoothstep(14.0, 40.0, -VERTEX.z); // longe, o relevo só cintilaria
	NORMAL = bump(NORMAL, VERTEX, (paint + moss * tuft * 0.5) * 0.045 * near);
	float dry = floor_face ? mix(0.78, 0.95, smoothstep(0.35, 0.6, value_noise(world_pos.xz * 0.35))) : 0.88;
	ROUGHNESS = mix(mix(dry, 0.4, wet), 0.1, puddle);
	SPECULAR = mix(0.35, 0.55, max(wet, puddle));
	METALLIC = 0.0;
}
