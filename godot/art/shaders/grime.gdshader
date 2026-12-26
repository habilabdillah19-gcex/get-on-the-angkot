// Walls, shutters, roofs, pavement and kerbs that stand in rain and exhaust: streaks below the edges, dirt splashed
// up from the ground, moss, stains and sun-bleached spots. Follows the place in the world, so no two shops match.
shader_type spatial;

uniform vec4 tint = vec4(1.0);
uniform sampler2D albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
uniform sampler2D bumps : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D rough : filter_linear_mipmap, repeat_enable, hint_default_white;
uniform sampler2D wear : filter_linear_mipmap, repeat_enable;
uniform float smoothness = 0.0;
// how much of it shows, 0 is as built
uniform float dirt : hint_range(0.0, 1.0) = 0.6;
uniform float moss : hint_range(0.0, 1.0) = 0.3;
uniform float wet : hint_range(0.0, 1.0) = 0.0;

varying vec3 world;
varying vec3 face;

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	// the garage lies 400 m below the street
	if (world.y < -200.0) world.y += 400.0;
	face = normalize(mat3(MODEL_MATRIX) * NORMAL);
}

void fragment() {
	vec3 a = abs(face);
	float flat_on = smoothstep(0.6, 0.9, a.y);
	vec2 along = a.x > a.z ? world.zy : world.xy;
	vec2 at = mix(along, world.xz, step(0.75, a.y));
	vec3 c = texture(albedo, UV).rgb * tint.rgb;
	vec3 large = texture(wear, at * 0.043 + 0.17).rgb;
	vec3 mid = texture(wear, at * 0.21 + 0.53).rgb;
	// every few metres another owner, another year of paint
	c *= 0.80 + 0.36 * large.r;
	// rain runs down in long thin lines, stronger in some places
	float lines = texture(wear, vec2(along.x * 0.36, along.y * 0.05)).g;
	float streak = smoothstep(0.50, 0.78, lines) * smoothstep(0.30, 0.65, large.g) * (1.0 - flat_on);
	c *= 1.0 - dirt * 0.42 * streak;
	// splashes from the street
	float low = (1.0 - smoothstep(0.15, 0.55 + 0.9 * mid.r, world.y)) * (1.0 - flat_on);
	c = mix(c, vec3(0.135, 0.105, 0.075), low * dirt * 0.80);
	// moss where it stays damp
	float green = smoothstep(0.56, 0.74, large.b * 0.6 + mid.g * 0.4) * (0.35 + 0.65 * max(low, streak));
	c = mix(c, vec3(0.070, 0.095, 0.040), green * moss * mix(1.0, 0.55, flat_on));
	// stains and sand on what people walk on
	float stain = smoothstep(0.50, 0.70, mid.r * 0.6 + large.g * 0.4) * flat_on;
	c *= 1.0 - dirt * 0.50 * stain;
	float sand = smoothstep(0.55, 0.80, mid.b * 0.5 + large.r * 0.5) * flat_on;
	c = mix(c, vec3(0.215, 0.165, 0.110), sand * dirt * 0.50);
	ALBEDO = c;
	float r = texture(rough, UV).r * (1.0 - smoothness);
	ROUGHNESS = clamp(mix(r, r * 0.45, wet * flat_on) + 0.25 * low * dirt, 0.05, 1.0);
	SPECULAR = 0.38;
	NORMAL_MAP = texture(bumps, UV).rgb;
}
