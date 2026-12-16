// Tree crowns as a model's clump foliage (W3b): sponge-like foam, its pores dark, each clump its own tone, a lighter
// foam sprinkled over the tops as a modeller would. The colour is the vertex colour (a clump's tone) times the tree's
// green (the MultiMesh instance colour). Noise is laid over the crown from three sides in world space, from the
// textures SceneryTextures.cs makes; nothing depends on the light.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform sampler2D grain : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D cells : filter_linear_mipmap_anisotropic, repeat_enable;

uniform float pore_tile = 7.0;
uniform float pore_depth = 0.5;
uniform float pore_bump = 0.09;
uniform float tone_tile = 9.0;
uniform float tone = 0.3;
uniform vec3 tip_colour : source_color = vec3(0.62, 0.74, 0.33);
uniform float tips = 0.28;
uniform float roughness = 1.0;
uniform float specular = 0.15;

varying vec3 world_pos;
varying vec3 world_normal;

vec3 to_linear(vec3 c) {
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}

vec4 triplanar(sampler2D tex, vec3 p, vec3 w, float tile) {
	return texture(tex, p.zy / tile) * w.x + texture(tex, p.xz / tile) * w.y + texture(tex, p.xy / tile) * w.z;
}

vec3 bump(vec3 n, vec3 p, float h) {
	vec3 dpdx = dFdx(p);
	vec3 dpdy = dFdy(p);
	vec3 r1 = cross(dpdy, n);
	vec3 r2 = cross(n, dpdx);
	float det = dot(dpdx, r1);
	vec3 g = sign(det) * (dFdx(h) * r1 + dFdy(h) * r2);
	return normalize(abs(det) * n - g);
}

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = (MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz;
}

void fragment() {
	vec3 n = normalize(world_normal);
	vec3 w = pow(abs(n), vec3(4.0));
	w /= w.x + w.y + w.z;
	vec4 c = triplanar(cells, world_pos, w, pore_tile);
	vec4 g = triplanar(grain, world_pos, w, tone_tile);
	float solid = smoothstep(0.08, 0.42, c.a);
	vec3 albedo = to_linear(COLOR.rgb);
	albedo *= 1.0 + (g.g - 0.5) * 2.0 * tone;
	float top = smoothstep(0.25, 0.85, n.y) * smoothstep(0.35, 0.65, g.r * 0.5 + c.b * 0.5);
	albedo = mix(albedo, tip_colour * (0.8 + 0.4 * g.r), top * tips);
	albedo *= mix(1.0 - pore_depth, 1.0, solid);
	ALBEDO = albedo;
	ROUGHNESS = roughness;
	SPECULAR = specular;
	NORMAL = bump(NORMAL, VERTEX, solid * pore_bump + (c.r - 0.5) * pore_bump);
}
