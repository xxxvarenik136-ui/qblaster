shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform vec3 base_color : source_color = vec3(0.07, 0.085, 0.115);
uniform vec3 line_color : source_color = vec3(0.1, 0.5, 0.62);
uniform float cell_size = 2.0;
uniform float line_width = 0.035;
uniform float line_glow = 0.5;
uniform float surface_roughness = 0.82;

varying vec3 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 cell = abs(fract(world_pos.xz / cell_size - 0.5) - 0.5);
	float edge = smoothstep(0.5 - line_width, 0.5, max(cell.x, cell.y));
	ALBEDO = mix(base_color, line_color, edge * 0.7);
	EMISSION = line_color * edge * line_glow;
	ROUGHNESS = mix(surface_roughness, 0.35, edge);
	METALLIC = 0.18;
}
