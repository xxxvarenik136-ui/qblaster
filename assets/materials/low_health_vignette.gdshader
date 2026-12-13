shader_type canvas_item;
render_mode unshaded;

uniform vec4 tint_color : source_color = vec4(0.72, 0.015, 0.01, 1.0);
uniform float intensity : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	vec2 centered = UV * 2.0 - 1.0;
	float edge_distance = length(centered * vec2(0.78, 0.9));
	float edge = smoothstep(0.45, 1.05, edge_distance);
	COLOR = vec4(tint_color.rgb, tint_color.a * edge * intensity);
}
