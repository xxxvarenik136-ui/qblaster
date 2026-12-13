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
	var label := EffectPool.acquire("damage_number") as Label3D
	label.setup(amount, hit_position)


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

	var effect := EffectPool.acquire("robot_blow")
	effect.global_position = global_position + Vector3(0.0, ROBOT_BLOW_CENTER_HEIGHT, 0.0)
	died.emit()
