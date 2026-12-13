extends StaticBody3D
## Shootable arsenal target. Keeps its own HP, flashes on hits, shows floating
## damage numbers and goes offline for a few seconds when destroyed.

signal destroyed
signal restored

const HIT_FLASH_TIME := 0.1
const RESPAWN_TIME := 5.0
const UI_FONT := preload("res://assets/fonts/RussoOne-Regular.ttf")

@export var max_health := 100
@export var slot_number := 1

var health := 100
var _dead := false
var _flash_left := 0.0
var _meshes: Array[MeshInstance3D] = []
var _hit_overlay: StandardMaterial3D
var _collision_layer := 2

@onready var _visual: Node3D = $Visual
@onready var _shape: CollisionShape3D = $Shape
@onready var _label: Label3D = $HealthLabel


func _ready() -> void:
	health = max_health
	_collision_layer = collision_layer
	for child in _visual.find_children("*", "MeshInstance3D", true, false):
		var mesh := child as MeshInstance3D
		if mesh != null:
			_meshes.append(mesh)

	_hit_overlay = StandardMaterial3D.new()
	_hit_overlay.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_hit_overlay.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_hit_overlay.albedo_color = Color(1.0, 0.16, 0.08, 0.42)
	_update_label()
	set_process(false)


func _process(delta: float) -> void:
	_flash_left -= delta
	if _flash_left <= 0.0:
		_clear_flash()
		set_process(false)


func flash_hit() -> void:
	if _dead:
		return
	for mesh in _meshes:
		mesh.material_overlay = _hit_overlay
	_flash_left = HIT_FLASH_TIME
	set_process(true)


## Matches Player's target damage signature.
func take_damage(amount: int, hit_position: Vector3, _attacker_team := "") -> void:
	if _dead or amount <= 0:
		return
	health = maxi(health - amount, 0)
	flash_hit()
	_spawn_damage_text(amount, hit_position)
	_update_label()
	if health <= 0:
		_down()


func _down() -> void:
	if _dead:
		return
	_dead = true
	_clear_flash()
	_visual.visible = false
	_shape.set_deferred("disabled", true)
	collision_layer = 0
	_label.text = "%02d  //  DOWN" % slot_number
	_label.modulate = Color(1.0, 0.3, 0.22)
	destroyed.emit()

	await get_tree().create_timer(RESPAWN_TIME).timeout
	if not is_inside_tree():
		return
	_restore()


func _restore() -> void:
	_dead = false
	health = max_health
	_visual.visible = true
	_shape.set_deferred("disabled", false)
	collision_layer = _collision_layer
	_update_label()
	restored.emit()


func _clear_flash() -> void:
	for mesh in _meshes:
		mesh.material_overlay = null


func _update_label() -> void:
	if _label == null:
		return
	_label.text = "%02d  //  %d HP" % [slot_number, health]
	var ratio := float(health) / float(maxi(max_health, 1))
	if ratio > 0.6:
		_label.modulate = Color(0.55, 1.0, 0.62)
	elif ratio > 0.3:
		_label.modulate = Color(1.0, 0.8, 0.25)
	else:
		_label.modulate = Color(1.0, 0.34, 0.24)


func _spawn_damage_text(amount: int, hit_position: Vector3) -> void:
	var scene := get_tree().current_scene
	if scene == null:
		return

	var label := Label3D.new()
	label.text = str(amount)
	label.font = UI_FONT
	label.font_size = 96
	label.pixel_size = 0.006
	label.outline_size = 20
	label.outline_modulate = Color(0.015, 0.01, 0.005, 0.95)
	label.modulate = Color(1.0, 0.92, 0.5, 1.0)
	label.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	label.no_depth_test = true
	label.shaded = false
	label.double_sided = true
	scene.add_child(label)

	var start := hit_position + Vector3(0.0, 0.25, 0.0) + Vector3(
		randf_range(-0.2, 0.2), 0.0, randf_range(-0.2, 0.2)
	)
	label.global_position = start
	label.scale = Vector3.ONE * 0.6

	var drift := Vector3(
		randf_range(-0.25, 0.25), randf_range(0.7, 1.0), randf_range(-0.25, 0.25)
	)
	var tween := label.create_tween()
	tween.set_parallel(true)
	tween.tween_property(label, "global_position", start + drift, 0.9).set_trans(
		Tween.TRANS_QUAD
	).set_ease(Tween.EASE_OUT)
	tween.tween_property(label, "scale", Vector3.ONE, 0.12)
	tween.tween_property(label, "modulate:a", 0.0, 0.9)
	tween.tween_property(label, "outline_modulate:a", 0.0, 0.9)
	get_tree().create_timer(0.95).timeout.connect(label.queue_free)
