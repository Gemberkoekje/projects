// Canals and the moat as poured resin (W3b): still and glossy over a painted bed that shows deeper towards the
// middle. The depth's colour is the vertex colour (the water's shallow and deep colours from kit/streets.json, by the
// distance to the bank, Streets/StreetBuilder.cs); a broad mottle is the bed's brushwork. Reflections come from the
// sky and screen-space reflections; nothing depends on the light.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform sampler2D grain : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float bed_tile = 60.0;
uniform float bed_mottle = 0.14;
uniform float roughness = 0.035;
uniform float specular = 0.5;

varying vec3 world_pos;

vec3 to_linear(vec3 c) {
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float m = texture(grain, world_pos.xz / bed_tile).b;
	ALBEDO = to_linear(COLOR.rgb) * (1.0 + (m - 0.5) * 2.0 * bed_mottle);
	ROUGHNESS = roughness;
	SPECULAR = specular;
}
