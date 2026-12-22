shader_type spatial;
// Canal water: dark and slightly green, with small ripples that carry the sky. "motion" 0 holds it still, which
// keeps screenshots identical from run to run. White vertices are a canal, black ones the sea.

#include "noise.gdshaderinc"

uniform vec3 deep : source_color = vec3(0.13, 0.19, 0.17);
uniform vec3 shallow : source_color = vec3(0.27, 0.34, 0.27);
uniform vec3 sea_deep : source_color = vec3(0.12, 0.24, 0.29);
uniform vec3 sea_shallow : source_color = vec3(0.30, 0.43, 0.44);
uniform float motion = 1.0;

varying vec3 world_position;

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float swell(vec2 p, float time) {
	float a = value_noise(p * vec2(0.55, 0.9) + vec2(time * 0.32, time * 0.11));
	float b = value_noise(p * vec2(1.7, 1.3) - vec2(time * 0.27, time * 0.41) + 11.0);
	float c = value_noise(p * vec2(3.9, 4.6) + vec2(time * 0.5, -time * 0.36) + 29.0);
	return 0.55 * a + 0.30 * b + 0.15 * c;
}

void fragment() {
	vec2 p = world_position.xz;
	float time = TIME * motion;
	const float e = 0.12;
	float here = swell(p, time);
	vec2 slope = vec2(swell(p + vec2(e, 0.0), time) - here, swell(p + vec2(0.0, e), time) - here) / e;
	float near = 1.0 - smoothstep(0.10, 0.60, fwidth(p.x) + fwidth(p.y));
	vec3 bent = normalize(vec3(-slope.x * 0.13 * mix(0.25, 1.0, near), 1.0, -slope.y * 0.13 * mix(0.25, 1.0, near)));
	float clouds = fbm(p * 0.045);
	float depth = 0.25 + 0.45 * clouds + 0.18 * (here - 0.5);
	ALBEDO = mix(mix(sea_deep, sea_shallow, depth), mix(deep, shallow, depth), COLOR.r);
	NORMAL = normalize((VIEW_MATRIX * vec4(bent, 0.0)).xyz);
	ROUGHNESS = mix(0.22, 0.10, near);
	SPECULAR = 0.55;
}
