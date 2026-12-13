extends Node3D
## Reusable hit flash: a small core, an additive glow and a short light pulse.

signal finished

@onready var _core: MeshInstance3D = $Core
@onready var _glow: MeshInstance3D = $Core/Glow
@onready var _light: OmniLight3D = $Light

var _tween: Tween


func setup(hit_position: Vector3) -> void:
	stop()
	global_transform = Transform3D(Basis.IDENTITY, hit_position)
	_core.transparency = 0.0
	_glow.transparency = 0.0
	_glow.scale = Vector3.ONE * randf_range(0.85, 1.15)
	_light.light_energy = 2.4

	_tween = create_tween().set_parallel(true)
	_tween.tween_property(_core, "transparency", 1.0, 0.19)
	_tween.tween_property(_glow, "transparency", 1.0, 0.19)
	_tween.tween_property(_glow, "scale", _glow.scale * 0.45, 0.19)
	_tween.tween_property(_light, "light_energy", 0.0, 0.19)
	_tween.tween_callback(finished.emit)


func stop() -> void:
	if _tween != null and _tween.is_valid():
		_tween.kill()
