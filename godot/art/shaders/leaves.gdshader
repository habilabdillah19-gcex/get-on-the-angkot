// Leaves: no shine of their own, and the low sun glows through them.
shader_type spatial;
render_mode cull_disabled, specular_disabled;

uniform vec4 tint = vec4(1.0);
uniform sampler2D albedo : source_color, filter_linear_mipmap, repeat_enable;

void fragment() {
	vec4 leaf = texture(albedo, UV);
	if (leaf.a < 0.45) discard;
	ALBEDO = leaf.rgb * tint.rgb;
	BACKLIGHT = ALBEDO * vec3(0.32, 0.30, 0.10);
	ROUGHNESS = 1.0;
	METALLIC = 0.0;
	SPECULAR = 0.0;
}
