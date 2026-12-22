shader_type spatial;
render_mode unshaded, fog_disabled, depth_test_disabled, depth_draw_never, cull_disabled, shadows_disabled;

// The blur of a tilt-shift lens over the finished picture. The plane that is sharp leans towards the camera at its top,
// so it cuts the ground in a narrow strip, and whatever is above or below that strip in the picture blurs too, however far away it is.
// It gathers colours on a spiral round every pixel; a sharp thing never smears over what is behind it.

uniform sampler2D picture : hint_screen_texture, filter_linear, repeat_disable;
uniform sampler2D depths : hint_depth_texture, filter_nearest, repeat_disable;

// The depth in metres of what is in focus, and its height in the picture as the slope of its ray.
uniform float focus = 40.0;
uniform float focus_slope = 0.0;

// The tangent of the plane's lean; 0 is an ordinary lens.
uniform float lean = 1.2;

// Off the plane by less than this share of the depth is sharp; over the ramp the blur grows to full.
uniform float sharp = 0.06;
uniform float ramp = 0.4;

// The widest blur, as a share of the picture's height.
uniform float widest = 0.013;

// The outermost pixels of the picture have too dark an ambient shade, so the lens doesn't look at them.
const float EDGE = 4.0;

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

// The depth in x, and in y the blur from 0 to 1.
vec2 look_up(vec2 uv, mat4 unproject) {
	vec4 there = unproject * vec4(uv * 2.0 - 1.0, texture(depths, uv).r, 1.0);
	vec3 at = there.xyz / there.w;
	float depth = max(-at.z, 0.01);
	float off = (depth * (1.0 + lean * at.y / depth)) / (focus * (1.0 + lean * focus_slope)) - 1.0;
	return vec2(depth, smoothstep(0.0, 1.0, (abs(off) - sharp) / ramp));
}

void fragment() {
	vec2 pixel = 1.0 / VIEWPORT_SIZE;
	float most = widest * VIEWPORT_SIZE.y;
	vec2 here = clamp(SCREEN_UV, EDGE * pixel, 1.0 - (EDGE * pixel));
	vec2 centre = look_up(here, INV_PROJECTION_MATRIX);
	vec3 sum = texture(picture, here).rgb;
	float total = 1.0;
	float radius = 1.0;
	for (float turn = 0.0; radius < most; turn += 2.39996323) {
		vec2 uv = clamp(here + vec2(cos(turn), sin(turn)) * radius * pixel, EDGE * pixel, 1.0 - (EDGE * pixel));
		vec2 there = look_up(uv, INV_PROJECTION_MATRIX);
		float size = there.y * most;
		if (there.x > centre.x) {
			size = min(size, centre.y * most * 2.0);
		}

		float reaches = smoothstep(radius - 0.5, radius + 0.5, size);
		sum += mix(sum / total, texture(picture, uv).rgb, reaches);
		total += 1.0;
		radius += 1.0 / radius;
	}

	ALBEDO = sum / total;
}
