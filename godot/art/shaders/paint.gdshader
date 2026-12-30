// Car paint that has been on the road for years: faded, chipped down to rust, dusty near the ground.
// Works in the space of the car, so the models need no texture coordinates.
shader_type spatial;

uniform vec4 tint : source_color = vec4(1.0);
uniform float smoothness = 0.8;
uniform float metal = 0.05;
// share of rust, 0 for a new car
uniform float rust : hint_range(0.0, 1.0) = 0.0;
uniform float dust : hint_range(0.0, 1.0) = 0.4;
// height of the floor: the garage lies far below the street
uniform float ground = 0.0;
uniform sampler2D wear : filter_linear_mipmap, repeat_enable;

varying vec3 spot;
varying vec3 side;
varying float height;
varying float upward;

void vertex() {
	spot = VERTEX * length(MODEL_MATRIX[0].xyz);
	side = NORMAL;
	height = (MODEL_MATRIX * vec4(VERTEX, 1.0)).y - ground;
	upward = normalize(mat3(MODEL_MATRIX) * NORMAL).y;
}

void fragment() {
	vec3 a = abs(side);
	vec2 uv = a.x > a.y && a.x > a.z ? spot.yz : a.y > a.z ? spot.xz : spot.xy;
	vec3 large = texture(wear, uv * 0.42).rgb;
	vec3 small = texture(wear, uv * 1.9 + 0.37).rgb;
	float low = 1.0 - smoothstep(0.30, 0.85, height);
	float top = smoothstep(0.75, 0.97, upward);
	// rust starts where water stays: sills, bumpers and the roof
	float rough_edge = large.r * 0.62 + small.g * 0.38;
	float limit = 1.02 - rust * (0.20 + 0.27 * low + 0.17 * top);
	float eaten = smoothstep(limit, limit + 0.025, rough_edge);
	float chipped = smoothstep(limit - 0.030, limit - 0.012, rough_edge) - eaten;
	vec3 paint = tint.rgb * (0.80 + 0.34 * large.g);
	// the sun bleaches roof and bonnet
	paint = mix(paint, vec3(dot(paint, vec3(0.3, 0.6, 0.1))) * 1.1, 0.08 + 0.16 * top * large.r);
	vec3 bare = mix(vec3(0.050, 0.016, 0.007), vec3(0.26, 0.085, 0.022), small.g * 0.75 + small.b * 0.25);
	vec3 c = mix(paint, mix(paint, vec3(0.42, 0.38, 0.32), 0.55), clamp(chipped, 0.0, 1.0));
	c = mix(c, bare, eaten);
	float dirt = dust * clamp(low * (0.35 + 0.75 * large.g) + 0.22 * top * small.r + 0.10 * large.r, 0.0, 1.0);
	c = mix(c, vec3(0.20, 0.150, 0.095), dirt);
	ALBEDO = c;
	METALLIC = metal * (1.0 - eaten);
	SPECULAR = 0.5;
	ROUGHNESS = mix(1.0 - smoothness + 0.16 * large.g, 0.92, max(eaten, dirt * 1.1));
}
