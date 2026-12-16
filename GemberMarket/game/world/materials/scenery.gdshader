// The opaque scenery's material (W3b): walls, roofs, streets, ground and street furniture, as the materials of a
// well-made model layout. The vertex colour is the paint; its alpha carries the surface's finish
// (Rules/Finish.cs, packed by Geometry/FinishTag.cs as 1 - (2 * finish + edge) / 255), which adds the finish's
// moulded relief, grain and sheen, and whether the face is a raised edge a modeller would dry-brush lighter.
// Patterns are laid in world space, in metres; noise comes from the two tileable textures SceneryTextures.cs makes in
// code. A pattern finer than a few pixels fades to its average rather than shimmering. Nothing here depends on the
// light or the time of day: no shade or highlight is painted in, only paint, washes and grime, so the materials hold
// under any sun and at night.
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
// Raised edges, dry-brushed lighter.
uniform float edge_light = 0.0;
// A grimy wash at the foot of walls, up to grime_height metres.
uniform float grime = 0.0;
uniform float grime_height = 0.8;
uniform vec3 grime_tint : source_color = vec3(0.55, 0.5, 0.42);
// Weathering on brick, render, roofs and stone: a broad patchy wash and streaks running down.
uniform float weather = 0.0;
uniform float weather_tile = 14.0;
uniform float streaks = 0.0;
// Joints between bricks, tiles, setts and slabs, washed darker or filled with mortar.
uniform vec3 mortar : source_color = vec3(0.62, 0.6, 0.55);
uniform float joint_wash = 0.45;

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

// Plaster and render: a fine sandy grain and a broad trowelled mottle.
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

// Brick: stretcher bond in courses, each brick its own shade, the joints mortar.
uniform float brick_length = 0.23;
uniform float brick_course = 0.077;
uniform float brick_joint = 0.007;
uniform float brick_variation = 0.12;
uniform float brick_relief = 0.012;
uniform float brick_roughness = 0.85;

// Roof tiles: rows of pantiles with a wave across them, each course lapping the one below.
uniform float tile_width = 0.24;
uniform float tile_course = 0.3;
uniform float tile_variation = 0.1;
uniform float tile_relief = 0.05;
uniform float tile_roughness = 0.6;

// Slates or shingles: thin staggered courses.
uniform float slate_width = 0.25;
uniform float slate_course = 0.17;
uniform float slate_variation = 0.08;
uniform float slate_relief = 0.02;
uniform float slate_roughness = 0.55;

// Street bricks in herringbone, brick_width across and twice that long.
uniform float clinker_width = 0.1;
uniform float clinker_variation = 0.14;
uniform float clinker_relief = 0.01;

// Square setts in rows, each row shifted.
uniform float sett_size = 0.14;
uniform float sett_variation = 0.16;
uniform float sett_relief = 0.02;

// Square pavement slabs.
uniform float slab_size = 0.3;
uniform float slab_variation = 0.06;
uniform float slab_relief = 0.006;

// Dressed stone: a granite speckle.
uniform float stone_tile = 3.0;
uniform float stone_speckle = 0.16;
uniform float stone_roughness = 0.7;

// Wood and bark: streaks along the grain.
uniform float wood_streaks = 0.35;
uniform float wood_bump = 0.02;

// Painted metal: satin.
uniform float metal_roughness = 0.42;
uniform float metal_specular = 0.5;

varying vec3 world_pos;
varying vec3 world_normal;

vec3 to_linear(vec3 c) {
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}

// A random value in [0, 1] for a whole-numbered cell, the same on every machine.
float hash(vec2 cell, float salt) {
	ivec2 i = ivec2(floor(cell)) + ivec2(int(salt) * 7919, 104729);
	uint h = (uint(i.x) * 1597334677u) ^ (uint(i.y) * 3812015801u);
	h = h * 747796405u + 2891336453u;
	h = ((h >> ((h >> 28u) + 4u)) ^ h) * 277803737u;
	h = (h >> 22u) ^ h;
	return float(h) * (1.0 / 4294967295.0);
}

// The surface's own 2D coordinates in metres: the map for floors, along and up for walls, and along and up the
// slope for roofs.
vec2 plane_uv(vec3 p, vec3 n) {
	if (abs(n.y) > 0.85) {
		return p.xz;
	}
	vec2 t = normalize(vec2(-n.z, n.x) + vec2(1e-5, 0.0));
	return vec2(dot(p.xz, t), p.y / max(length(n.xz), 0.25));
}

// How much of a pattern repeating every `size` metres can show at this pixel: 1 where a repeat is several pixels
// across, falling to 0 where it would alias.
float detail(vec2 uv, float size) {
	vec2 w = fwidth(uv);
	return clamp(size / max(max(w.x, w.y), 1e-6) * 0.33 - 0.66, 0.0, 1.0);
}

// A joint's coverage at a distance d (metres) from the nearest edge of a unit, anti-aliased over the pixel.
float joint(float d, float half_width, float aa) {
	return 1.0 - smoothstep(half_width - aa, half_width + aa, d);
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
	vec2 uv = plane_uv(world_pos, n);
	float aa = max(fwidth(uv.x), fwidth(uv.y));
	bool wall = abs(n.y) < 0.3;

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
	} else if (finish == 2 || finish == 5) {
		// Plaster and render.
		float sand = texture(grain, uv / plaster_tile).r;
		float mottle = texture(grain, uv / plaster_mottle_tile).b;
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
	} else if (finish == 4) {
		// Brick, stretcher bond.
		vec2 b = vec2(uv.x / brick_length, uv.y / brick_course);
		float row = floor(b.y);
		b.x += mod(row, 2.0) * 0.5;
		vec2 f = fract(b);
		float d = min(min(f.x, 1.0 - f.x) * brick_length, min(f.y, 1.0 - f.y) * brick_course);
		float show = detail(uv, brick_course);
		float j = joint(d, brick_joint, aa) * show;
		float tone = 1.0 + (hash(floor(b), 1.0) - 0.5) * 2.0 * brick_variation * show;
		float sand = texture(grain, uv / plaster_tile).r;
		albedo *= tone * (1.0 + (sand - 0.5) * 0.12);
		albedo = mix(albedo, mortar * (0.85 + 0.3 * sand), j * (1.0 - joint_wash * 0.5));
		height = (1.0 - j) * brick_relief * show;
		roughness = brick_roughness;
	} else if (finish == 6 || finish == 7) {
		// Roof tiles and slates: courses up the slope, each lapping the one below.
		bool slates = finish == 7;
		float w = slates ? slate_width : tile_width;
		float course = slates ? slate_course : tile_course;
		vec2 t = vec2(uv.x / w, uv.y / course);
		float row = floor(t.y);
		if (slates) {
			t.x += mod(row, 2.0) * 0.5;
		}
		vec2 f = fract(t);
		float show = detail(uv, course * 0.5);
		float lap = f.y * course;
		float gap = slates ? min(f.x, 1.0 - f.x) * w : 1.0;
		float j = max(joint(lap, 0.012, aa), slates ? joint(gap, 0.006, aa) : 0.0) * show;
		float wave = slates ? 0.0 : 0.5 + 0.5 * sin(f.x * 6.2832);
		float tone = 1.0 + (hash(floor(t), 2.0) - 0.5) * 2.0 * (slates ? slate_variation : tile_variation) * show;
		float sand = texture(grain, uv / plaster_tile).r;
		albedo *= tone * (1.0 + (sand - 0.5) * 0.1) * (1.0 - j * joint_wash);
		float relief = slates ? slate_relief : tile_relief;
		height = ((1.0 - f.y) * 0.6 + wave * 0.4) * relief * show;
		roughness = slates ? slate_roughness : tile_roughness;
	} else if (finish == 8) {
		// Street bricks in herringbone, in units of the brick's width: a brick is 2 by 1, lying along x or along z.
		vec2 p = world_pos.xz / clinker_width;
		vec2 c = floor(p);
		float m = mod(c.x - c.y, 4.0);
		vec2 origin = m < 0.5 ? c : (m < 1.5 ? c - vec2(1.0, 0.0) : (m < 2.5 ? c - vec2(0.0, 1.0) : c));
		vec2 size = m < 1.5 ? vec2(2.0, 1.0) : vec2(1.0, 2.0);
		vec2 l = p - origin;
		float d = min(min(l.x, size.x - l.x), min(l.y, size.y - l.y)) * clinker_width;
		float show = detail(world_pos.xz, clinker_width * 2.0);
		float j = joint(d, 0.006, aa) * show;
		float tone = 1.0 + (hash(origin * 2.0 + size, 3.0) - 0.5) * 2.0 * clinker_variation * show;
		float sand = texture(grain, world_pos.xz / plaster_tile).r;
		albedo *= tone * (1.0 + (sand - 0.5) * 0.12) * (1.0 - j * joint_wash);
		height = (1.0 - j) * clinker_relief * show;
		roughness = 0.8;
	} else if (finish == 9 || finish == 10) {
		// Setts in shifted rows, or slabs in a grid.
		bool setts = finish == 9;
		float size = setts ? sett_size : slab_size;
		vec2 p = world_pos.xz / size;
		float row = floor(p.y);
		if (setts) {
			p.x += hash(vec2(row, 0.0), 4.0);
		}
		vec2 f = fract(p);
		float d = min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y)) * size;
		float show = detail(world_pos.xz, size);
		float j = joint(d, setts ? 0.012 : 0.004, aa) * show;
		float tone = 1.0 + (hash(floor(p), 5.0) - 0.5) * 2.0 * (setts ? sett_variation : slab_variation) * show;
		float sand = texture(grain, world_pos.xz / plaster_tile).r;
		albedo *= tone * (1.0 + (sand - 0.5) * 0.14) * (1.0 - j * joint_wash);
		float dome = setts ? smoothstep(0.0, size * 0.35, d) : 1.0;
		height = (1.0 - j) * dome * (setts ? sett_relief : slab_relief) * show;
		roughness = 0.85;
	} else if (finish == 11) {
		// Dressed stone.
		float speck = texture(grain, uv / stone_tile).r;
		float pore = texture(cells, uv / stone_tile).a;
		albedo *= 1.0 + (speck - 0.5) * stone_speckle * 2.0 - (1.0 - smoothstep(0.0, 0.25, pore)) * stone_speckle;
		height = (speck - 0.5) * 0.004;
		roughness = stone_roughness;
	} else if (finish == 12) {
		// Wood and bark: streaks running up a post, along a beam.
		vec2 grain_uv = wall ? vec2(uv.x * 4.0, uv.y * 0.25) : vec2(uv.x * 0.25, uv.y * 4.0);
		float streak = texture(grain, grain_uv / 2.0).r;
		albedo *= 1.0 + (streak - 0.5) * wood_streaks * 2.0;
		height = streak * wood_bump;
		roughness = 0.9;
	} else if (finish == 13) {
		// Painted metal.
		float tone = texture(grain, uv / paint_tile).g;
		albedo *= 1.0 + (tone - 0.5) * paint_grain * 2.0;
		roughness = metal_roughness;
		specular = metal_specular;
	} else {
		// Plain paint.
		float tone = texture(grain, uv / paint_tile).g;
		albedo *= 1.0 + (tone - 0.5) * paint_grain * 2.0;
	}

	if (finish >= 4 && finish <= 7 || finish == 11) {
		// Weathering: a broad patchy wash, and streaks running down walls and roofs.
		float patchy = texture(grain, uv / weather_tile).b;
		float streak = texture(grain, vec2(uv.x / 1.2, uv.y / 24.0)).g;
		albedo *= 1.0 + (patchy - 0.5) * 2.0 * weather - max(streak - 0.45, 0.0) * streaks * (abs(n.y) < 0.85 ? 1.0 : 0.0);
	}

	if (edge) {
		albedo = mix(albedo, albedo * 1.5 + vec3(0.04), edge_light);
	}

	if (wall && finish >= 4 && world_pos.y > -0.1) {
		// A grimy wash at the foot of walls, uneven along them.
		float uneven = texture(grain, uv / 8.0).g;
		float low = 1.0 - smoothstep(0.0, grime_height * (0.6 + 0.8 * uneven), world_pos.y);
		albedo = mix(albedo, albedo * grime_tint, low * grime);
	}

	ALBEDO = clamp(albedo, vec3(0.0), vec3(1.0));
	ROUGHNESS = roughness;
	SPECULAR = specular;
	RIM = rim;
	RIM_TINT = 0.6;
	NORMAL = bump(NORMAL, VERTEX, height);
}
