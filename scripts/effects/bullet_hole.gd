extends MeshInstance3D
## Bullet hole decal: a small quad aligned to the hit normal that fades out and
## returns to the effect pool 4 seconds after impact.

signal finished

var _tween: Tween

const LIFETIME := 4.0
const FADE_TIME := 0.5
const QUAD_SIZE := 0.16

static var _quad_mesh: QuadMesh
static var _material_template: StandardMaterial3D


func setup(hit_position: Vector3, hit_normal: Vector3) -> void:
	_ensure_resources()
	mesh = _quad_mesh
	cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF

	# Share the material and fade only this instance's transparency, so reused
	# holes do not allocate a new material per shot.
	material_override = _material_template
	transparency = 0.0

	var normal := hit_normal.normalized()
	var up_hint := Vector3.UP
	if absf(normal.dot(up_hint)) > 0.98:
		up_hint = Vector3.RIGHT
	var right := up_hint.cross(normal).normalized()
	var up := normal.cross(right).normalized()
	global_transform = Transform3D(
		Basis(right, up, normal),
		hit_position + normal * 0.012
	)
	rotate_object_local(Vector3(0.0, 0.0, 1.0), randf_range(0.0, TAU))
	scale = Vector3.ONE * randf_range(0.85, 1.15)

	if _tween != null and _tween.is_valid():
		_tween.kill()
	_tween = create_tween()
	_tween.tween_interval(maxf(LIFETIME - FADE_TIME, 0.0))
	_tween.tween_property(self, "transparency", 1.0, FADE_TIME)
	_tween.tween_callback(finished.emit)


static func _ensure_resources() -> void:
	if _quad_mesh == null:
		_quad_mesh = QuadMesh.new()
		_quad_mesh.size = Vector2(QUAD_SIZE, QUAD_SIZE)

	if _material_template != null:
		return
	_material_template = StandardMaterial3D.new()
	_material_template.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_material_template.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_material_template.cull_mode = BaseMaterial3D.CULL_DISABLED
	_material_template.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
	_material_template.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	_material_template.albedo_texture = _build_hole_texture()
	_material_template.render_priority = 1


static func _build_hole_texture() -> ImageTexture:
	const SIZE := 64
	var image := Image.create(SIZE, SIZE, false, Image.FORMAT_RGBA8)
	image.fill(Color(0.0, 0.0, 0.0, 0.0))

	for y in SIZE:
		for x in SIZE:
			var p := (Vector2(x + 0.5, y + 0.5) / float(SIZE)) * 2.0 - Vector2.ONE
			var radius := p.length()
			if radius >= 1.0:
				continue

			var angle := atan2(p.y, p.x)
			# Dark through-hole in the middle.
			var hole := 1.0 - smoothstep(0.14, 0.32, radius)
			# Soot/scorch around it.
			var scorch := (1.0 - smoothstep(0.32, 0.95, radius)) * 0.55
			# Thin lighter rim right at the edge of the hole.
			var rim := smoothstep(0.24, 0.31, radius) * (1.0 - smoothstep(0.36, 0.48, radius))
			# A few radial cracks.
			var crack := pow(absf(sin(angle * 7.0 + 0.7)), 30.0)
			crack *= 1.0 - smoothstep(0.12, 0.92, radius)

			var alpha := maxf(hole * 0.96, maxf(scorch, maxf(rim * 0.5, crack * 0.6)))
			if alpha <= 0.01:
				continue
			var color := Color(0.018, 0.016, 0.014).lerp(
				Color(0.12, 0.1, 0.08), clampf(radius * 1.2, 0.0, 1.0)
			)
			color = color.lerp(Color(0.55, 0.5, 0.42), rim * 0.55)
			image.set_pixel(x, y, Color(color.r, color.g, color.b, alpha))

	image.generate_mipmaps()
	return ImageTexture.create_from_image(image)


func stop() -> void:
	if _tween != null and _tween.is_valid():
		_tween.kill()
