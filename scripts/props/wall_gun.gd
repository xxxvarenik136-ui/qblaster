extends Node3D
## Wall-mounted sentry gun. It does not track the player: every 3 seconds it
## fires straight ahead along its barrel. A hit deals 21 damage.

const FIRE_INTERVAL := 3.0
const DAMAGE := 21
const MAX_DISTANCE := 60.0
const TRACER_SPEED := 55.0
const TRACER_COLOR := Color(1.0, 0.28, 0.16)
const FLASH_TIME := 0.09
const TracerScene := preload("res://scenes/effects/bullet_tracer.tscn")
const MuzzleFlashScene := preload("res://scenes/effects/muzzle_flash.tscn")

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

	_cooldown -= delta
	if _cooldown > 0.0:
		return
	_cooldown = FIRE_INTERVAL
	_fire_forward()


func _fire_forward() -> void:
	var scene := get_tree().current_scene
	if scene == null:
		return

	var from := _muzzle.global_position
	var direction := -_aim.global_transform.basis.z
	var to := from + direction * MAX_DISTANCE
	var query := PhysicsRayQueryParameters3D.create(from, to, 1 | 2)
	var hit := get_world_3d().direct_space_state.intersect_ray(query)

	var end_position := to
	var hits_player := false
	if not hit.is_empty():
		end_position = hit["position"]
		hits_player = hit.get("collider") == _player

	var tracer := TracerScene.instantiate()
	scene.add_child(tracer)
	tracer.setup(from, end_position, TRACER_SPEED, TRACER_COLOR)

	var flash := MuzzleFlashScene.instantiate() as Sprite3D
	scene.add_child(flash)
	flash.global_position = from + direction * 0.05

	if hits_player:
		var delay := clampf(from.distance_to(end_position) / TRACER_SPEED, 0.05, 0.8)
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
