extends ColorRect
## Full-screen red edge vignette. It stays hidden above 50 HP and gets
## gradually stronger as the player's health drops toward 1.

const VIGNETTE_SHADER := preload("res://assets/materials/low_health_vignette.gdshader")
const START_HEALTH := 50.0
const MIN_INTENSITY := 0.09
const MAX_INTENSITY := 0.82

var _shader_material: ShaderMaterial
var _player: Node


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	_shader_material = ShaderMaterial.new()
	_shader_material.shader = VIGNETTE_SHADER
	material = _shader_material
	visible = false


func setup(player: Node) -> void:
	if player == null:
		return
	_player = player
	if player.has_signal("health_changed"):
		player.health_changed.connect(_on_health_changed)
	if player.has_signal("died"):
		player.died.connect(_on_died)
	if player.has_signal("respawned"):
		player.respawned.connect(_on_respawned)
	_refresh(int(player.get("health")))


func _on_health_changed(current: int, _max_health: int) -> void:
	_refresh(current)


func _on_died() -> void:
	visible = false
	_set_intensity(0.0)


func _on_respawned() -> void:
	if is_instance_valid(_player):
		_refresh(int(_player.get("health")))


func _refresh(health: int) -> void:
	if health <= 0 or float(health) > START_HEALTH:
		visible = false
		_set_intensity(0.0)
		return

	visible = true
	var strength := clampf(
		(START_HEALTH - float(health)) / (START_HEALTH - 1.0), 0.0, 1.0
	)
	_set_intensity(lerpf(MIN_INTENSITY, MAX_INTENSITY, strength))


func _set_intensity(value: float) -> void:
	if _shader_material != null:
		_shader_material.set_shader_parameter("intensity", value)
