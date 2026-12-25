// Two panoramas, blended by the game clock.
shader_type sky;

uniform sampler2D dusk : source_color, filter_linear, repeat_enable;
uniform sampler2D night : source_color, filter_linear, repeat_enable;
uniform float night_share : hint_range(0.0, 1.0) = 0.0;
uniform float exposure = 1.25;
// 1 = closed rain clouds
uniform float overcast : hint_range(0.0, 1.0) = 0.0;

void sky() {
	vec2 uv = vec2(0.5 - atan(-EYEDIR.z, EYEDIR.x) / TAU, acos(clamp(EYEDIR.y, -1.0, 1.0)) / PI);
	// no mip selection across the seam where atan jumps
	vec3 c = mix(textureLod(dusk, uv, 0.0).rgb, textureLod(night, uv, 0.0).rgb, night_share) * exposure;
	float grey = dot(c, vec3(0.3, 0.5, 0.2));
	// asphalt scatters the whole sky, not only the coloured band above the horizon
	float dull = AT_CUBEMAP_PASS ? 0.7 : 0.0;
	c = mix(c, vec3(grey), max(dull, overcast * 0.85));
	// the clouds take the bright spot of the sun away
	c = mix(c, vec3(0.92, 0.97, 1.06) * min(grey, 0.42), overcast * 0.8);
	COLOR = c;
}
