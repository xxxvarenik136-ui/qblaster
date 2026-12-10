extends Node3D
## Wall-mounted sentry gun. Tracks the player and fires one bullet every
## 3 seconds; a hit deals 21 damage. Walls and props block the shot.

const FIRE_INTERVAL := 3.0
const DAMAGE := 21
const MAX_RANGE := 34.0
const TRACER_SPEED := 55.0
const TRACER_COLOR := Color(1.0, 0.28, 0.16)
const PLAYER_AIM_HEIGHT := 1.0
const FLASH_TIME := 0.09
const TracerScene := preload("res://scenes/effects/bullet_tracer.tscn")

@onready var _aim: Node3D = $Aim
@onready var _muzzle: Marker3D = $Aim/Muzzle
@onready var _muzzle_light: OmniLight3D = $Aim/MuzzleLight

var _player: Node3D
var _cooldown := FIRE_INTERVAL
var _flash := 0.0


func setup(player: Node3D) -> void:
	_player = player


func _ready() -> void:
	if _player == null and get_tree().current_scene != null:
		_player = get_tree().current_scene.get_node_or_null("Player") as Node3D


func _process(delta: float) -> void:
	_update_flash(delta)

	if _player == null or not is_instance_valid(_player):
		return

	# Wait for team selection and skip the death countdown.
	var active := _player.is_physics_processing()
	var alive := true
	if _player.has_method("is_alive"):
		alive = bool(_player.call("is_alive"))
	if not active or not alive:
		_cooldown = FIRE_INTERVAL
		return

	var target := _player.global_position + Vector3.UP * PLAYER_AIM_HEIGHT
	if _aim.global_position.distance_to(target) > MAX_RANGE:
		return
	_aim.look_at(target, Vector3.UP)

	_cooldown -= delta
	if _cooldown > 0.0:
		return
	_cooldown = FIRE_INTERVAL
	if not _has_clear_shot(target):
		return
	_fire(target)


func _has_clear_shot(target: Vector3) -> bool:
	var query := PhysicsRayQueryParameters3D.create(_muzzle.global_position, target, 2)
	return get_world_3d().direct_space_state.intersect_ray(query).is_empty()


func _fire(target: Vector3) -> void:
	var scene := get_tree().current_scene
	if scene == null:
		return
	var from := _muzzle.global_position
	var tracer := TracerScene.instantiate()
	scene.add_child(tracer)
	tracer.setup(from, target, TRACER_SPEED, TRACER_COLOR)

	var delay := clampf(from.distance_to(target) / TRACER_SPEED, 0.05, 0.8)
	get_tree().create_timer(delay).timeout.connect(_apply_damage)

	_flash = FLASH_TIME
	if _muzzle_light != null:
		_muzzle_light.light_energy = 3.2


func _apply_damage() -> void:
	if _player == null or not is_instance_valid(_player):
		return
	if _player.has_method("take_damage"):
		_player.call("take_damage", DAMAGE)


func _update_flash(delta: float) -> void:
	if _flash <= 0.0:
		return
	_flash = maxf(_flash - delta, 0.0)
	if _muzzle_light != null:
		_muzzle_light.light_energy = 3.2 * (_flash / FLASH_TIME)
