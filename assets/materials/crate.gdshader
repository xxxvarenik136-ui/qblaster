shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform vec3 base_color : source_color = vec3(0.68, 0.3, 0.12);
uniform vec3 edge_color : source_color = vec3(1.0, 0.64, 0.28);
uniform float edge_glow = 0.7;

varying vec3 local_pos;

void vertex() {
	local_pos = VERTEX;
}

void fragment() {
	vec3 a = abs(local_pos);
	float largest = max(a.x, max(a.y, a.z));
	float smallest = min(a.x, min(a.y, a.z));
	float middle = a.x + a.y + a.z - largest - smallest;
	float edge = smoothstep(0.40, 0.49, middle);

	ALBEDO = mix(base_color, edge_color, edge * 0.35);
	EMISSION = edge_color * edge * edge_glow;
	ROUGHNESS = 0.62;
	METALLIC = 0.22;
}
