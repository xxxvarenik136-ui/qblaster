extends StaticBody3D

signal died

## Training dummy: takes damage, shows floating damage numbers, briefly tints
## red when hit, reports head hits, and plays the robot_blow effect on death.

const HIT_FLASH_TIME := 0.1
const HEAD_MIN_Y := 1.72
const ROBOT_BLOW_CENTER_HEIGHT := 1.1
const ROBOT_BLOW_SCENE := preload("res://scenes/effects/robot_blow.tscn")

@export var max_health := 100

var health := 100
var team := ""
var _meshes: Array[MeshInstance3D] = []
var _hit_overlay: StandardMaterial3D
var _flash_left := 0.0
var _dead := false


func _ready() -> void:
	health = max_health
	var model := get_node_or_null("Model")
	if model != null:
		for child in model.find_children("*", "MeshInstance3D", true, false):
			var mesh := child as MeshInstance3D
			if mesh != null:
				_meshes.append(mesh)

	_hit_overlay = StandardMaterial3D.new()
	_hit_overlay.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_hit_overlay.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_hit_overlay.albedo_color = Color(0.9, 0.06, 0.04, 0.15)
	set_process(false)


func _process(delta: float) -> void:
	_flash_left -= delta
	if _flash_left <= 0.0:
		_clear_flash()
		set_process(false)


func set_team(value: String) -> void:
	team = value


func get_team() -> String:
	return team


func is_enemy_of(other_team: String) -> bool:
	return team != "" and other_team != "" and team != other_team


func take_damage(amount: int, hit_position: Vector3, attacker_team := "") -> void:
	if _dead or amount <= 0:
		return
	if attacker_team != "" and attacker_team == team:
		return
	health = maxi(health - amount, 0)
	_spawn_damage_text(amount, hit_position)
	if health <= 0:
		_die()


func flash_hit() -> void:
	if _dead:
		return
	for mesh in _meshes:
		mesh.material_overlay = _hit_overlay
	_flash_left = HIT_FLASH_TIME
	set_process(true)


func is_headshot(hit_position: Vector3) -> bool:
	return to_local(hit_position).y >= HEAD_MIN_Y


func _clear_flash() -> void:
	for mesh in _meshes:
		mesh.material_overlay = null


func _spawn_damage_text(amount: int, hit_position: Vector3) -> void:
	var scene := get_tree().current_scene
	if scene == null:
		return

	var label := Label3D.new()
	label.text = str(amount)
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

	var start := hit_position + Vector3(0.0, 0.3, 0.0) + Vector3(
		randf_range(-0.2, 0.2), 0.0, randf_range(-0.2, 0.2)
	)
	label.global_position = start
	label.scale = Vector3.ONE * 0.6

	var drift := Vector3(randf_range(-0.25, 0.25), randf_range(0.7, 1.0), randf_range(-0.25, 0.25))
	var tween := label.create_tween()
	tween.set_parallel(true)
	tween.tween_property(label, "global_position", start + drift, 0.9).set_trans(
		Tween.TRANS_QUAD
	).set_ease(Tween.EASE_OUT)
	tween.tween_property(label, "scale", Vector3.ONE, 0.12)
	tween.tween_property(label, "modulate:a", 0.0, 0.9)
	tween.tween_property(label, "outline_modulate:a", 0.0, 0.9)
	get_tree().create_timer(0.95).timeout.connect(label.queue_free)


func _die() -> void:
	if _dead:
		return
	_dead = true
	collision_layer = 0
	collision_mask = 0
	remove_from_group("target")

	var old_shape := get_node_or_null("Shape") as CollisionShape3D
	if old_shape != null:
		old_shape.set_deferred("disabled", true)

	var animation_player := get_node_or_null("AnimationPlayer") as AnimationPlayer
	if animation_player != null:
		animation_player.stop()

	var model := get_node_or_null("Model") as Node3D
	if model != null:
		model.visible = false

	var scene := get_tree().current_scene
	if scene != null:
		var effect := ROBOT_BLOW_SCENE.instantiate() as Node3D
		scene.add_child(effect)
		effect.global_position = global_position + Vector3(0.0, ROBOT_BLOW_CENTER_HEIGHT, 0.0)
	died.emit()
