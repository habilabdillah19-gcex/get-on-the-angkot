// Old asphalt: blotches, repaired strips, cracks and sand along the kerb. Everything follows the place in the world,
// so 9 km of road never repeats. With paint it draws the worn lines on that same asphalt.
shader_type spatial;

uniform vec4 tint : source_color = vec4(1.0);
uniform float paint : hint_range(0.0, 1.0) = 0.0;
uniform float wet : hint_range(0.0, 1.0) = 0.0;
uniform sampler2D albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D bumps : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rough : filter_linear_mipmap, repeat_enable;
uniform sampler2D wear : filter_linear_mipmap, repeat_enable;

varying vec3 world;

float hash(vec2 p) { return fract(sin(dot(p, vec2(41.3, 289.1))) * 4375.85); }

void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	vec2 at = world.xz;
	vec2 uv = at / 4.0;
	vec3 large = texture(wear, at * 0.021).rgb;
	vec3 mid = texture(wear, at * 0.13 + 0.31).rgb;
	vec3 c = texture(albedo, uv).rgb * vec3(2.55, 2.22, 1.86);
	c *= 0.62 + 0.55 * large.r + 0.25 * mid.g;
	// a strip that was dug up and closed again, about one in three
	vec2 cell = vec2(floor(at.x / 2.7), floor(at.y / 13.0 + hash(vec2(floor(at.x / 2.7), 3.0))));
	vec2 in_cell = vec2(fract(at.x / 2.7) * 2.7, fract(at.y / 13.0 + hash(vec2(cell.x, 3.0))) * 13.0);
	float dice = hash(cell);
	vec2 half_size = vec2(0.55 + 0.6 * hash(cell + 7.0), 1.2 + 4.2 * hash(cell + 11.0));
	vec2 off = abs(in_cell - vec2(1.35, 6.5)) - half_size + (mid.g - 0.5) * 0.05;
	float edge = max(off.x, off.y);
	float mended = dice < 0.34 ? 1.0 - smoothstep(-0.02, 0.02, edge) : 0.0;
	float seam = dice < 0.34 ? 1.0 - smoothstep(0.015, 0.05, abs(edge)) : 0.0;
	c *= mix(1.0, 0.56 + 0.2 * dice, mended);
	c *= 1.0 - 0.6 * seam;
	// cracks follow the middle height of the noise, only where the road is worst
	float crack = (1.0 - smoothstep(0.004, 0.016, abs(mid.r - 0.5))) * smoothstep(0.52, 0.72, large.g) * (1.0 - mended);
	c *= 1.0 - 0.72 * crack;
	// drips of oil in the middle of the lanes, sand along the kerb
	float sand = smoothstep(4.1, 5.35, abs(at.x)) * (0.35 + 0.65 * mid.g);
	c = mix(c, vec3(0.19, 0.145, 0.095), sand * 0.62);
	float r = texture(rough, uv).r;
	float cover = paint * smoothstep(0.16, 0.34, mid.g * 0.7 + large.g * 0.45) * (1.0 - 0.8 * crack);
	c = mix(c, tint.rgb * (0.70 + 0.35 * mid.b), cover * 0.94);
	ALBEDO = c;
	ROUGHNESS = mix(clamp(r + 0.12 * mended, 0.0, 1.0), r * 0.42, wet);
	SPECULAR = mix(0.36, 0.5, wet);
	vec2 n = (texture(bumps, uv).rg * 2.0 - 1.0) * (1.0 - 0.6 * wet);
	NORMAL = normalize((VIEW_MATRIX * vec4(n.x * 0.9, 1.0, n.y * 0.9, 0.0)).xyz);
}
