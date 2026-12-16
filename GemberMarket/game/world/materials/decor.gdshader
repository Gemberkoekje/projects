// The living street's decorative road users (W3): cars, cyclists and pedestrians, drawn as MultiMeshes.
// Each vertex carries a role in UV.x (Traffic/DecorRole.cs) and a limb in UV.y (Traffic/DecorLimb.cs);
// each instance its colours and its walking phase or brake light in INSTANCE_CUSTOM:
//   x: paint or frame index; y: shirt + 16 * trousers; z: skin + 16 * hair; w: stride phase (radians) or brake (0/1).
// Colours are linear; the arrays are set from kit/traffic.json by Traffic/DecorPalette.cs.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform vec3 paints[16];
uniform vec3 frames[16];
uniform vec3 shirts[16];
uniform vec3 trousers[16];
uniform vec3 skins[16];
uniform vec3 hairs[16];
uniform vec3 tail_off = vec3(0.30, 0.025, 0.02);
uniform vec3 brake_on = vec3(1.0, 0.07, 0.03);
uniform float brake_energy = 2.4;
uniform vec3 head_light = vec3(0.92, 0.9, 0.82);
uniform float walk_swing = 0.5;
uniform float pedal_swing = 0.55;
uniform float hip = 0.88;
uniform float shoulder = 1.42;
uniform float saddle = 0.98;
uniform float saddle_back = -0.2;
uniform float paint_roughness = 0.3;
uniform float clear_coat = 0.8;
uniform float clear_coat_roughness = 0.06;
uniform float glass_shade = 0.55;
uniform float trim_roughness = 0.6;
uniform float figure_roughness = 0.62;
uniform float skin_roughness = 0.45;

varying vec3 tint;
varying float role;
varying float brake;

// Turns a point about the X axis through (0, pivot.x, pivot.y).
vec3 swing(vec3 p, vec2 pivot, float angle) {
	float c = cos(angle);
	float s = sin(angle);
	vec3 q = p - vec3(0.0, pivot.x, pivot.y);
	return vec3(q.x, q.y * c - q.z * s, q.y * s + q.z * c) + vec3(0.0, pivot.x, pivot.y);
}

void vertex() {
	role = UV.x;
	float limb = UV.y;
	vec4 custom = INSTANCE_CUSTOM;
	if (limb > 0.5) {
		float side = mod(limb, 2.0) > 0.5 ? 1.0 : -1.0;
		float angle;
		vec2 pivot;
		if (limb < 2.5) {
			angle = walk_swing * sin(custom.w) * side;
			pivot = vec2(hip, 0.0);
		} else if (limb < 4.5) {
			angle = -0.8 * walk_swing * sin(custom.w) * side;
			pivot = vec2(shoulder, 0.0);
		} else {
			angle = pedal_swing * sin(custom.w) * side;
			pivot = vec2(saddle, saddle_back);
		}
		VERTEX = swing(VERTEX, pivot, angle);
		NORMAL = swing(NORMAL, vec2(0.0), angle);
	}

	int shirt = int(mod(custom.y, 16.0));
	int legs = int(floor(custom.y / 16.0));
	int skin = int(mod(custom.z, 16.0));
	int hair = int(floor(custom.z / 16.0));
	tint = COLOR.rgb;
	if (role > 0.5 && role < 1.5) {
		tint = paints[int(custom.x)];
	} else if (role > 1.5 && role < 2.5) {
		tint = shirts[shirt];
	} else if (role > 2.5 && role < 3.5) {
		tint = trousers[legs];
	} else if (role > 3.5 && role < 4.5) {
		tint = skins[skin];
	} else if (role > 4.5 && role < 5.5) {
		tint = hairs[hair];
	} else if (role > 8.5 && role < 9.5) {
		tint = frames[int(custom.x)];
	}
	brake = custom.w;
}

void fragment() {
	// W3b: die-cast models and painted figures. Car paint is glossy enamel under a clear coat, bike frames
	// enamel, glass dark and glossy, tyres and trim satin; figures are satin-painted, skin a touch glossier.
	ALBEDO = tint;
	ROUGHNESS = figure_roughness;
	SPECULAR = 0.35;
	if (role < 0.5) {
		ROUGHNESS = trim_roughness;
	} else if (role > 0.5 && role < 1.5) {
		ROUGHNESS = paint_roughness;
		SPECULAR = 0.5;
		CLEARCOAT = clear_coat;
		CLEARCOAT_ROUGHNESS = clear_coat_roughness;
	} else if (role > 3.5 && role < 4.5) {
		ROUGHNESS = skin_roughness;
	} else if (role > 4.5 && role < 5.5) {
		ROUGHNESS = skin_roughness;
	} else if (role > 5.5 && role < 6.5) {
		float lit = clamp(brake, 0.0, 1.0);
		ALBEDO = mix(tail_off, brake_on, lit);
		EMISSION = brake_on * lit * brake_energy;
		ROUGHNESS = 0.2;
	} else if (role > 6.5 && role < 7.5) {
		ALBEDO = tint * glass_shade;
		ROUGHNESS = 0.05;
		METALLIC = 0.3;
		SPECULAR = 0.9;
	} else if (role > 7.5 && role < 8.5) {
		ALBEDO = head_light;
		EMISSION = head_light * 0.25;
		ROUGHNESS = 0.15;
	} else if (role > 8.5 && role < 9.5) {
		ROUGHNESS = paint_roughness;
		SPECULAR = 0.5;
		CLEARCOAT = 0.5 * clear_coat;
		CLEARCOAT_ROUGHNESS = clear_coat_roughness;
	}
}
