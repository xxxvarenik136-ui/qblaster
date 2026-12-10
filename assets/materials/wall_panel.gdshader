shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform vec3 base_color : source_color = vec3(0.12, 0.145, 0.185);
uniform vec3 line_color : source_color = vec3(0.28, 0.58, 0.7);
uniform float panel_width = 2.0;
uniform float panel_height = 1.5;
uniform float line_width = 0.025;

varying vec3 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 coord = vec2(world_pos.x + world_pos.z, world_pos.y);
	vec2 cell = abs(fract(coord / vec2(panel_width, panel_height) - 0.5) - 0.5);
	float edge = smoothstep(0.5 - line_width, 0.5, max(cell.x, cell.y));
	ALBEDO = mix(base_color, line_color, edge * 0.28);
	EMISSION = line_color * edge * 0.06;
	ROUGHNESS = 0.88;
	METALLIC = 0.08;
}
