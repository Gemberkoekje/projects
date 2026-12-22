shader_type spatial;
// Window glass with a hint of what is behind it. UV runs 0-1 over the pane (v up); the vertex colour's red and
// green are random per pane and blue says what it is: 0 a home, 0.5 a shop window, 1 plain dark glass.

#include "noise.gdshaderinc"

void fragment() {
	float pick = COLOR.r;
	float tint = COLOR.g;
	vec2 p = UV;
	vec3 room = mix(vec3(0.020, 0.026, 0.032), vec3(0.055, 0.050, 0.042), tint);
	vec3 colour = room * (0.7 + 0.6 * p.y);
	vec3 glow = vec3(0.0);
	float rough = 0.07;
	if (COLOR.b < 0.25) {
		vec3 cloth = mix(vec3(0.62, 0.58, 0.50), vec3(0.50, 0.52, 0.54), tint);
		float folds = 0.80 + 0.20 * sin(p.x * 60.0);
		if (pick < 0.40) {
			// Curtains drawn aside.
			float open = 0.16 + 0.12 * tint;
			float side = min(p.x, 1.0 - p.x);
			colour = mix(cloth * folds * 0.55, colour, smoothstep(open - 0.02, open + 0.02, side + 0.05 * p.y));
		} else if (pick < 0.58) {
			// A blind part of the way down.
			float edge = 0.40 + 0.45 * tint;
			colour = mix(colour, cloth * 0.60, smoothstep(edge - 0.01, edge + 0.01, p.y));
		} else if (pick < 0.72) {
			// Net curtain over the lower half.
			colour = mix(cloth * folds * 0.42, colour, smoothstep(0.48, 0.52, p.y));
		} else if (pick > 0.93) {
			// Somebody left a lamp on.
			float lamp = 1.0 - smoothstep(0.0, 0.75, distance(p, vec2(0.5, 0.62)));
			glow = vec3(1.0, 0.62, 0.26) * (0.16 + 0.42 * lamp);
		}
	} else if (COLOR.b < 0.75) {
		// A shop window: goods on two shelves under warm light.
		float shelf = p.y * 2.4;
		vec2 id = vec2(floor(p.x * 11.0 + pick * 40.0), floor(shelf));
		float tall = 0.35 + 0.45 * hash21(id + 3.0);
		float goods = step(fract(shelf), tall) * step(0.10, fract(p.x * 11.0 + pick * 40.0)) * step(shelf, 2.0);
		vec3 hue = 0.5 + 0.5 * cos(TAU * (hash21(id) + vec3(0.0, 0.33, 0.67)));
		vec3 back = vec3(0.20, 0.16, 0.11) * (0.6 + 0.6 * p.y);
		colour = mix(back, mix(vec3(0.30, 0.27, 0.23), hue, 0.38) * 0.45, goods);
		glow = colour * 0.22;
	}

	ALBEDO = colour;
	EMISSION = glow;
	METALLIC = 0.0;
	SPECULAR = 0.75;
	ROUGHNESS = rough;
}
