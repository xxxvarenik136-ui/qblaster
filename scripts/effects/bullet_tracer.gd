extends Node3D
## Fast emissive bullet tracer.
##
## The node is oriented so local -Z points along the shot. Meshes stretch
## backwards along +Z from the bright tip, so the streak sweeps from the
## weapon grip to the hit point and is returned to the effect pool on arrival.

signal finished

## The trail grows up to this length as the bullet travels. At spawn it is
## collapsed at the gun's grip, so it can never stretch backwards through the
## player's head/body.
const TRAIL_GROW_LENGTH := 2.55

@export var speed := 150.0

static var _tint_cache: Dictionary = {}

var _direction := Vector3.FORWARD
var _remaining := 0.0
var _started := false
var _traveled := 0.0
var _trail: Node3D


func setup(
	start: Vector3,
	end: Vector3,
	speed_override := -1.0,
	tint := Color(0.0, 0.0, 0.0, 0.0)
) -> void:
	stop()
	global_position = start
	var offset := end - start
	var distance := offset.length()
	if distance < 0.05:
		finished.emit()
		return
	if speed_override > 0.0:
		speed = speed_override
	_direction = offset / distance
	_remaining = distance
	_traveled = 0.0
	_trail = get_node_or_null("Trail") as Node3D
	if _trail != null:
		_trail.scale = Vector3(1.0, 1.0, 0.001)
	if tint.a > 0.0:
		_apply_tint(tint)

	var back := -_direction
	var up_hint := Vector3.UP
	if absf(_direction.dot(up_hint)) > 0.98:
		up_hint = Vector3.RIGHT
	var right := up_hint.cross(back).normalized()
	var up := back.cross(right).normalized()
	global_transform.basis = Basis(right, up, back)
	_started = true
	set_process(true)


func _apply_tint(color: Color) -> void:
	# The head stays almost white; the streak and light take the weapon color.
	var core := color.lerp(Color(0.95, 0.99, 1.0), 0.72)
	_tint_mesh("CoreTrail", core, color)
	_tint_mesh("Tip", core, color)

	var glow_color := color
	glow_color.a = 0.32
	_tint_mesh("GlowTrail", glow_color, color)
	_tint_mesh("GlowTip", glow_color, color)

	var light := get_node_or_null("Light") as OmniLight3D
	if light != null:
		light.light_color = color


func _tint_mesh(node_name: String, albedo: Color, emission: Color) -> void:
	var mesh := get_node_or_null(node_name) as MeshInstance3D
	if mesh == null:
		return

	# Traces are spawned very often by the SMG. Reuse one tinted material per
	# node and weapon color instead of duplicating four materials per shot.
	var key := "%s|%s|%s" % [node_name, albedo.to_html(), emission.to_html()]
	var tinted := _tint_cache.get(key) as StandardMaterial3D
	if tinted == null:
		var material := mesh.material_override as StandardMaterial3D
		if material == null:
			return
		tinted = material.duplicate() as StandardMaterial3D
		tinted.albedo_color = albedo
		tinted.emission = emission
		_tint_cache[key] = tinted
	mesh.material_override = tinted


func _process(delta: float) -> void:
	if not _started:
		return
	var step := speed * delta
	if step >= _remaining:
		# Land exactly on the hit point; the node is freed at the end of the
		# frame, so the head is drawn at the impact position.
		global_position += _direction * _remaining
		_traveled += _remaining
		_update_trail()
		_started = false
		finished.emit()
		return
	global_position += _direction * step
	_remaining -= step
	_traveled += step
	_update_trail()


func _update_trail() -> void:
	if _trail != null:
		_trail.scale.z = clampf(_traveled / TRAIL_GROW_LENGTH, 0.001, 1.0)


func stop() -> void:
	_started = false
	set_process(false)
