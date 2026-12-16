// The opaque scenery's material (W3b): walls, roofs, streets, ground and street furniture, as the materials of a
// well-made model layout. The vertex colour is the paint; its alpha carries the surface's finish
// (Rules/Finish.cs, packed by Geometry/FinishTag.cs as 1 - (2 * finish + edge) / 255), which adds the finish's
// moulded relief, grain and sheen. Patterns are laid in world space; noise comes from the two tileable textures
// SceneryTextures.cs makes in code. Nothing here depends on the light or the time of day: no shade or highlight is
// painted in, so the materials hold under any sun and at night.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// grain: R fine (4 px lattice), G medium (16/8), B large (64/32), A broad (128/64).
uniform sampler2D grain : filter_linear_mipmap_anisotropic, repeat_enable;
// cells: R distance to the cell's point, G distance to the cell's edge, B a value per cell, A finer cells.
uniform sampler2D cells : filter_linear_mipmap_anisotropic, repeat_enable;

// Plain paint (finish none, and every finish's base): painted plastic or resin.
uniform float paint_tile = 6.0;
uniform float paint_grain = 0.0;
uniform float paint_roughness = 1.0;
uniform float paint_specular = 0.2;
uniform float edge_light = 0.0;

// Flock: fibres, dry fibres, patches of lusher and thinner flock, bare earth.
uniform float flock_tile = 15.0;
uniform float flock_patch_tile = 140.0;
uniform float flock_speckle = 0.5;
uniform float flock_patch = 0.16;
uniform vec3 flock_dry : source_color = vec3(0.66, 0.62, 0.36);
uniform float flock_dry_amount = 0.4;
uniform vec3 flock_earth : source_color = vec3(0.37, 0.30, 0.22);
uniform float flock_earth_amount = 0.55;
uniform float flock_bump = 0.05;
uniform float flock_rim = 0.3;

// Plaster: a fine sandy grain and a broad trowelled mottle.
uniform float plaster_tile = 4.0;
uniform float plaster_mottle_tile = 50.0;
uniform float plaster_grain = 0.12;
uniform float plaster_mottle = 0.07;
uniform float plaster_roughness = 0.92;
uniform float plaster_bump = 0.006;

// Gravel: loose stones in a few shades with dark gaps.
uniform float gravel_tile = 3.0;
uniform float gravel_contrast = 0.45;
uniform float gravel_gap = 0.45;
uniform float gravel_bump = 0.035;

varying vec3 world_pos;
varying vec3 world_normal;

vec3 to_linear(vec3 c) {
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}

// The surface's own 2D coordinates: the map for floors and roofs seen from above, along and up for walls.
vec2 plane_uv(vec3 p, vec3 n) {
	if (abs(n.y) > 0.7) {
		return p.xz;
	}
	vec2 t = normalize(vec2(-n.z, n.x) + vec2(1e-5, 0.0));
	return vec2(dot(p.xz, t), p.y);
}

// Tilts the view-space normal by a height field over the surface (in metres), from its screen-space derivatives.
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
	int code = int(round((1.0 - COLOR.a) * 255.0));
	int finish = code / 2;
	bool edge = code - finish * 2 == 1;
	vec3 n = normalize(world_normal);
	vec3 albedo = to_linear(COLOR.rgb);
	float roughness = paint_roughness;
	float specular = paint_specular;
	float height = 0.0;
	float rim = 0.0;

	if (finish == 1) {
		// Flock.
		vec2 p = world_pos.xz;
		vec4 near = texture(grain, p / flock_tile);
		vec4 far = texture(grain, p / flock_patch_tile);
		float fibre = near.r;
		albedo *= 1.0 + (fibre - 0.5) * flock_speckle;
		float dry = smoothstep(0.52, 0.8, near.g * 0.6 + far.b * 0.4) * flock_dry_amount;
		albedo = mix(albedo, flock_dry * (0.75 + 0.5 * fibre), dry);
		albedo *= 1.0 + (far.a - 0.5) * 2.0 * flock_patch + (near.a - 0.5) * flock_patch;
		float bare = smoothstep(0.7, 0.8, near.b * 0.55 + far.g * 0.45) * flock_earth_amount;
		albedo = mix(albedo, flock_earth * (0.8 + 0.4 * fibre), bare);
		height = (fibre - 0.5) * flock_bump * (1.0 - bare);
		roughness = 1.0;
		specular = 0.12;
		rim = flock_rim * (1.0 - bare);
	} else if (finish == 2) {
		// Plaster.
		vec2 p = plane_uv(world_pos, n);
		float sand = texture(grain, p / plaster_tile).r;
		float mottle = texture(grain, p / plaster_mottle_tile).b;
		albedo *= 1.0 + (sand - 0.5) * plaster_grain * 2.0 + (mottle - 0.5) * plaster_mottle * 2.0;
		height = (sand - 0.5) * plaster_bump;
		roughness = plaster_roughness;
	} else if (finish == 3) {
		// Gravel.
		vec4 c = texture(cells, world_pos.xz / gravel_tile);
		float gap = smoothstep(0.0, 0.18, c.g);
		albedo *= (1.0 + (c.b - 0.5) * gravel_contrast * 2.0) * mix(1.0 - gravel_gap, 1.0, gap);
		height = gap * (1.0 - c.r) * gravel_bump;
		roughness = 0.95;
	} else {
		// Plain paint.
		float tone = texture(grain, plane_uv(world_pos, n) / paint_tile).g;
		albedo *= 1.0 + (tone - 0.5) * paint_grain * 2.0;
	}

	if (edge) {
		albedo = mix(albedo, albedo * 1.5 + vec3(0.04), edge_light);
	}

	ALBEDO = clamp(albedo, vec3(0.0), vec3(1.0));
	ROUGHNESS = roughness;
	SPECULAR = specular;
	RIM = rim;
	RIM_TINT = 0.6;
	NORMAL = bump(NORMAL, VERTEX, height);
}
