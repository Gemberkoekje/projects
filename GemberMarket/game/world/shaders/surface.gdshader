shader_type spatial;
// Every matte surface of the town. The vertex colour is the surface's colour; its alpha holds a SurfaceKind
// (game/world/Geometry/SurfaceKind.cs), which picks the pattern: bricks, roof tiles, paving, grass. Patterns are
// drawn from the world position in the plane of the face, so meshes need no texture coordinates, and each one
// fades to its average once it is too small for the screen, so nothing shimmers from far away.

#include "noise.gdshaderinc"

// How far the fields are turned, in radians (FieldBuilder.Turn): their rows run along them.
uniform float field_turn = 0.42;

varying vec3 world_position;
varying vec3 world_normal;
varying flat int kind;

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize(mat3(MODEL_MATRIX) * NORMAL);
	kind = int(round(COLOR.a * 255.0));
}

// 1 while a pattern's cell covers enough pixels to be drawn, 0 when it would only flicker.
float detail(vec2 cells) {
	vec2 w = fwidth(cells);
	return 1.0 - smoothstep(0.28, 0.75, max(w.x, w.y));
}

// How much of a joint shows at f, the position inside a cell (0-1); half is the joint's half width.
float joint(vec2 f, vec2 half_width, vec2 w) {
	vec2 d = min(f, 1.0 - f);
	vec2 line = 1.0 - smoothstep(half_width, half_width + max(w, vec2(0.02)), d);
	return max(line.x, line.y);
}

// Rows of bricks or slabs, every other row shifted by half: x the joint, y a random tone per brick.
vec2 bond(vec2 uv, vec2 size, float half_joint) {
	vec2 cells = uv / size;
	vec2 w = fwidth(cells);
	float row = floor(cells.y);
	cells.x += 0.5 * mod(row, 2.0);
	return vec2(joint(fract(cells), vec2(half_joint) / size, w), hash21(vec2(floor(cells.x), row)));
}

// Herringbone clinkers, two cells long and one wide: x the joint, y a random tone per brick.
vec2 herringbone(vec2 uv, float size, float half_joint) {
	vec2 cells = uv / size;
	vec2 w = fwidth(cells);
	vec2 i = floor(cells);
	vec2 f = cells - i;
	int k = int(mod(i.x - i.y, 4.0));
	float left = f.x;
	float right = 1.0 - f.x;
	float low = f.y;
	float high = 1.0 - f.y;
	vec2 id = i;
	if (k == 0) {
		right = 1.0;
	} else if (k == 1) {
		left = 1.0;
		id.x -= 1.0;
	} else if (k == 2) {
		low = 1.0;
	} else {
		high = 1.0;
		id.y += 1.0;
	}
	float d = min(min(left, right), min(low, high));
	float half_width = half_joint / size;
	return vec2(1.0 - smoothstep(half_width, half_width + max(max(w.x, w.y), 0.03), d), hash21(id + 7.3));
}

void fragment() {
	vec3 colour = to_linear(COLOR.rgb);
	vec3 n = normalize(world_normal);
	bool level = abs(n.y) > 0.995;
	// The face's own axes: across runs level, along runs up the wall or up the roof's slope.
	vec3 across = level ? vec3(1.0, 0.0, 0.0) : normalize(cross(vec3(0.0, 1.0, 0.0), n));
	vec3 along = level ? vec3(0.0, 0.0, 1.0) : cross(n, across);
	vec2 uv = vec2(dot(world_position, across), dot(world_position, along));
	vec3 bent = n;
	float roughness = 0.92;
	float specular = 0.25;
	float height = world_position.y;

	if (kind == 1 && !level) {
		// Brick: a little larger than life, as a model builder would cut it.
		vec2 size = vec2(0.30, 0.095);
		float near = detail(uv / size);
		vec2 brick = bond(uv, size, 0.008);
		float tone = mix(1.0, 0.78 + 0.44 * brick.y, near);
		vec3 mortar = mix(colour, vec3(0.50, 0.45, 0.38), 0.55);
		colour *= tone;
		// From afar the joints are lost, but their paler tone stays in the wall's.
		colour = mix(colour, mortar, mix(0.34, brick.x * 0.7, near));
		// Weather: patches of older brick, streaks down the wall, damp at the foot.
		float patches = fbm(uv * vec2(0.35, 0.45));
		float streaks = value_noise(vec2(uv.x * 2.3, uv.y * 0.16));
		colour *= 0.80 + 0.30 * patches + 0.12 * streaks;
		colour *= mix(0.72, 1.0, smoothstep(-0.2, 1.1, height + 0.5 * patches));
	} else if (kind == 2 && !level) {
		// Painted render: soft stains, streaks and a grubby foot.
		float patches = fbm(uv * vec2(0.5, 0.35));
		float streaks = value_noise(vec2(uv.x * 3.1, uv.y * 0.22));
		colour *= 0.86 + 0.16 * patches + 0.07 * streaks;
		colour *= mix(vec3(0.74, 0.72, 0.68), vec3(1.0), smoothstep(-0.2, 1.0, height + 0.5 * patches));
		roughness = 0.85;
	} else if (kind == 3) {
		// Pantiles: rolls across, a lip at the foot of every row.
		vec2 size = vec2(0.32, 0.42);
		vec2 cells = uv / size;
		float near = detail(cells * vec2(1.0, 1.0));
		vec2 id = floor(cells);
		vec2 f = fract(cells);
		float tone = hash21(id);
		float lip = 1.0 - smoothstep(0.0, 0.22, f.y);
		float valley = pow(0.5 + 0.5 * cos(f.x * TAU), 3.0);
		float moss = fbm(uv * 0.45);
		colour *= mix(0.92, (0.80 + 0.36 * tone) * (1.0 - 0.42 * lip) * (1.0 - 0.38 * valley), near);
		colour *= 0.78 + 0.42 * moss;
		colour = mix(colour, vec3(0.085, 0.10, 0.035), 0.35 * smoothstep(0.62, 0.8, moss));
		bent = normalize(n + near * (across * 0.42 * sin(f.x * TAU) - along * 0.30 * lip));
		roughness = 0.72;
		specular = 0.4;
	} else if (kind == 4) {
		// Slates.
		vec2 size = vec2(0.36, 0.30);
		float near = detail(uv / size);
		vec2 slate = bond(uv, size, 0.012);
		float lip = 1.0 - smoothstep(0.0, 0.2, fract(uv.y / size.y));
		colour *= mix(1.0, (0.78 + 0.44 * slate.y) * (1.0 - 0.35 * lip) * (1.0 - 0.3 * slate.x), near);
		colour *= 0.82 + 0.32 * fbm(uv * 0.5);
		roughness = 0.55;
		specular = 0.5;
	} else if (kind == 5) {
		// Street clinkers in herringbone, worn paler and darker in patches.
		float size = 0.16;
		float near = detail(uv / size);
		vec2 brick = herringbone(uv, size, 0.008);
		colour *= mix(1.0, (0.76 + 0.48 * brick.y) * (1.0 - 0.45 * brick.x), near);
		float patches = fbm(uv * 0.22);
		colour *= 0.74 + 0.46 * patches;
		colour *= 0.92 + 0.16 * value_noise(uv * 1.7);
	} else if (kind == 6) {
		// Pavement slabs.
		vec2 size = vec2(0.6, 0.6);
		float near = detail(uv / size);
		vec2 slab = bond(uv, size, 0.012);
		colour *= mix(1.0, (0.90 + 0.18 * slab.y) * (1.0 - 0.30 * slab.x), near);
		colour *= 0.80 + 0.32 * fbm(uv * 0.35);
		colour *= 0.95 + 0.10 * value_noise(uv * 3.0);
	} else if (kind == 7) {
		// Asphalt: fine grain and broad worn patches.
		float near = detail(uv / 0.12);
		colour *= 0.80 + 0.36 * fbm(uv * 0.18);
		colour *= mix(1.0, 0.86 + 0.28 * hash21(floor(uv / 0.06)), near * 0.6);
	} else if (kind == 8 || kind == 13) {
		// Grass and crops: tufts, drifts and a broken surface that catches the low sun.
		float near = detail(uv / 0.5);
		float drift = fbm(uv * 0.06);
		float tufts = fbm(uv * 1.3);
		if (kind == 13) {
			// Rows, along the fields.
			float s = sin(field_turn);
			float c = cos(field_turn);
			float row = dot(world_position.xz, vec2(c, s)) / 1.5;
			float shown = detail(vec2(row, 0.0));
			colour *= mix(1.0, 0.72 + 0.5 * smoothstep(0.15, 0.6, abs(fract(row) - 0.5) * 2.0), shown);
		}
		vec3 dry = vec3(0.32, 0.29, 0.10);
		colour = mix(colour, dry, (kind == 8 ? 0.30 : 0.10) * smoothstep(0.45, 0.85, drift));
		colour *= 0.66 + 0.40 * drift + 0.32 * tufts;
		// Fine flock, turned off the noise's own grid so no squares show.
		vec2 turned = mat2(vec2(0.77, 0.64), vec2(-0.64, 0.77)) * uv;
		colour *= mix(1.0, 0.72 + 0.56 * fbm(turned * 6.0), near);
		float slope_x = fbm(turned * 2.7 + 3.0) - 0.5;
		float slope_y = fbm(turned * 2.7 + 41.0) - 0.5;
		bent = normalize(n + near * 0.55 * vec3(slope_x, 0.0, slope_y));
		roughness = 1.0;
		specular = 0.1;
	} else if (kind == 9) {
		// Dressed stone.
		colour *= 0.84 + 0.22 * fbm(uv * 1.1) + 0.06 * value_noise(uv * 6.0);
		roughness = 0.8;
	} else if (kind == 10) {
		// The square's setts: small, uneven, laid in broad fans of tone.
		vec2 size = vec2(0.26, 0.20);
		float near = detail(uv / size);
		vec2 wobble = vec2(value_noise(uv * 0.7), value_noise(uv * 0.7 + 9.0)) * 0.12;
		vec2 sett = bond(uv + wobble, size, 0.014);
		colour *= mix(1.0, (0.80 + 0.40 * sett.y) * (1.0 - 0.38 * sett.x), near);
		colour *= 0.78 + 0.38 * fbm(uv * 0.20);
	} else if (kind == 11) {
		// A gravelled flat roof.
		float near = detail(uv / 0.12);
		colour *= 0.76 + 0.40 * fbm(uv * 0.30);
		colour *= mix(1.0, 0.74 + 0.52 * hash21(floor(uv / 0.09)), near);
		colour *= 0.94 + 0.12 * value_noise(uv * 2.2);
		roughness = 1.0;
	} else if (kind == 12) {
		// Planks, along the face's level axis.
		float plank = uv.y / 0.16;
		float near = detail(vec2(plank));
		float tone = hash21(vec2(floor(plank), 3.0));
		float gap = 1.0 - smoothstep(0.0, 0.14, fract(plank));
		colour *= mix(1.0, (0.80 + 0.36 * tone) * (1.0 - 0.45 * gap), near);
		colour *= 0.90 + 0.20 * value_noise(vec2(uv.x * 0.8, uv.y * 9.0));
	} else if (kind == 14) {
		// Hedges, ivy and window boxes.
		float near = detail(uv / 0.16);
		colour *= mix(0.92, 0.55 + 0.80 * value_noise(uv * 7.0), near);
		colour *= 0.78 + 0.40 * fbm(uv * 1.6);
		bent = normalize(n + near * 0.8 * (across * (value_noise(uv * 6.0) - 0.5) + along * (value_noise(uv * 6.0 + 31.0) - 0.5)));
		roughness = 1.0;
		specular = 0.15;
	} else if (kind == 15 || kind == 16) {
		// Sand, blown into ripples; on the dunes with marram grass over most of it, thinnest on the tops and slopes.
		vec2 p = world_position.xz;
		float near = detail(p / 0.4);
		vec3 sand = kind == 15 ? colour : vec3(0.66, 0.53, 0.32);
		float drift = fbm(p * 0.05);
		float ripple = value_noise(vec2(dot(p, vec2(0.92, 0.39)) * 5.5 + 2.0 * value_noise(p * 0.6), dot(p, vec2(-0.39, 0.92)) * 0.9));
		sand *= 0.84 + 0.24 * drift;
		sand *= mix(1.0, 0.90 + 0.20 * ripple, near);
		sand *= 0.96 + 0.08 * value_noise(p * 1.9);
		if (kind == 16) {
			float bare = fbm(p * 0.075 + 5.0) + 0.55 * (1.0 - n.y) * 2.2 + 0.012 * height;
			float tufts = fbm(p * 1.1);
			vec3 grass = colour * (0.62 + 0.44 * drift + 0.40 * tufts);
			grass *= mix(1.0, 0.66 + 0.68 * fbm(p * 5.3), near);
			colour = mix(grass, sand, smoothstep(0.56, 0.70, bare + 0.16 * (tufts - 0.5)));
		} else {
			colour = sand;
		}
		roughness = 1.0;
		specular = 0.1;
	} else if (kind == 17) {
		// Flowering bulbs: beds of 1.3 m with a sandy path of 0.6 m between them, the green showing under the flowers.
		vec2 p = world_position.xz;
		vec2 turned = vec2(dot(p, vec2(cos(field_turn), sin(field_turn))), dot(p, vec2(-sin(field_turn), cos(field_turn))));
		float bed = turned.x / 1.9;
		float shown = detail(vec2(bed, 0.0));
		float path = smoothstep(0.62, 0.72, abs(fract(bed) - 0.5) * 2.0);
		float near = detail(turned / 0.14);
		float flower = value_noise(turned * vec2(8.0, 7.0));
		vec3 green = vec3(0.10, 0.16, 0.05);
		vec3 flowers = mix(green, colour, mix(0.80, 0.92 * smoothstep(0.30, 0.52, flower), near));
		vec3 sand = vec3(0.34, 0.27, 0.17);
		colour = mix(mix(flowers, sand, 0.14), mix(flowers, sand, path), shown);
		colour *= 0.86 + 0.26 * fbm(p * 0.11);
		roughness = 1.0;
		specular = 0.1;
	} else {
		// Paint and everything else: barely uneven, so large plain faces don't look like plastic.
		colour *= 0.95 + 0.09 * value_noise(uv * 1.4 + vec2(height));
		roughness = 0.7;
	}

	ALBEDO = colour;
	ROUGHNESS = roughness;
	SPECULAR = specular;
	NORMAL = normalize((VIEW_MATRIX * vec4(bent, 0.0)).xyz);
}
