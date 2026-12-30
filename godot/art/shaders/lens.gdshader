// Darker, slightly warm corners. One flat rectangle over the street, cheaper than a filter that reads the picture again.
shader_type canvas_item;

void fragment() {
	vec2 p = (UV - 0.5) * vec2(1.0, 0.92);
	COLOR = vec4(0.05, 0.030, 0.015, smoothstep(0.30, 0.78, length(p)) * 0.62);
}
