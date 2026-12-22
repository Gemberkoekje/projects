shader_type spatial;
render_mode cull_disabled, diffuse_burley;
// Tree crowns and bushes made of many small tufts, each cut into a handful of leaves while it is near enough to see. The normals are the crown's, not the leaf's, so a crown is lit
// as one soft shape; the vertex colour holds the shade baked into the crown and the instance's green tints it.

#include "noise.gdshaderinc"

uniform float motion = 1.0;

varying vec3 crown_normal;
varying flat float tuft;

void vertex() {
	vec3 at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float time = TIME * motion;
	float gust = sin(time * 0.9 + at.x * 0.11 + at.z * 0.07) * 0.6 + sin(time * 2.7 + at.x * 0.9 + at.y * 1.3) * 0.4;
	VERTEX.xz += vec2(0.012, 0.008) * gust * motion * max(VERTEX.y + 1.0, 0.0);
	tuft = fract(at.x * 3.17 + at.y * 5.31 + at.z * 7.73);
	crown_normal = normalize((MODELVIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	// Leaves: a jittered grid of small ellipses; whatever lies between them is cut away.
	vec2 cells = UV * 3.0;
	float near = 1.0 - smoothstep(0.22, 0.5, max(fwidth(cells.x), fwidth(cells.y)));
	float shade = 1.0;
	// A crown's solid cores carry a surface kind in the alpha; tufts have none.
	if (near > 0.0 && COLOR.a < 0.002) {
		float best = 9.0;
		vec2 home = floor(cells);
		for (int y = -1; y <= 1; y++) {
			for (int x = -1; x <= 1; x++) {
				vec2 id = home + vec2(float(x), float(y));
				if (id.x < 0.0 || id.y < 0.0 || id.x > 2.0 || id.y > 2.0) {
					continue;
				}
				vec2 seed = id + tuft * 37.0;
				vec2 offset = cells - id - 0.5 - 0.35 * (vec2(hash21(seed), hash21(seed + 5.0)) - 0.5);
				float turn = hash21(seed + 9.0) * TAU;
				offset = mat2(vec2(cos(turn), sin(turn)), vec2(-sin(turn), cos(turn))) * offset;
				float d = length(offset * vec2(1.0, 1.55));
				if (d < best) {
					best = d;
					shade = 0.84 + 0.32 * hash21(seed + 2.0);
				}
			}
		}
		if (best > mix(2.0, 0.60, near)) {
			discard;
		}
		shade = mix(1.0, shade, near);
	}
	ALBEDO = to_linear(COLOR.rgb) * shade;
	// The leaf's own side doesn't matter: always light it as the crown's surface.
	NORMAL = normalize(crown_normal);
	BACKLIGHT = ALBEDO * vec3(0.55, 0.62, 0.25);
	ROUGHNESS = 0.95;
	SPECULAR = 0.12;
}
