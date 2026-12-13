extends CharacterBody3D

signal target_hit(headshot: bool)
signal health_changed(current: int, max_health: int)
signal died
signal respawned

## Quake-like player controller.
##
## Networking design:
## - `_gather_input()` captures a small PlayerInputFrame once per physics tick.
## - `simulate()` is the only place that changes gameplay state, and it is
##   deterministic / independent from cameras and animation playback.
## - The future authoritative server will call `simulate()` with the frames it
##   receives from clients. The owning client will call the same function for
##   prediction, then reconcile against snapshots (input history is kept here).
## - Presentation (model, lens, animation) happens outside `simulate()`.

const InputFrame := preload("res://scripts/net/player_input_frame.gd")
const BlasterBShotSounds := [
	preload("res://sounds/guns/BlasterB/shotB1.wav"),
	preload("res://sounds/guns/BlasterB/shot2B.wav"),
	preload("res://sounds/guns/BlasterB/shot3B.wav"),
]
const TEAM_MODELS := {
	"blue": preload("res://KayKit_Character_Animations_1.1/bluedygreen_manny.glb"),
	"red": preload("res://KayKit_Character_Animations_1.1/redyelow_manny.glb"),
}
const MUZZLE_FLASH_SCENE := preload("res://scenes/effects/muzzle_flash.tscn")

const MAX_INPUT_HISTORY := 128
## Default interval between shots; individual weapons override it below.
const DEFAULT_FIRE_INTERVAL := 0.12
const WEAPON_FIRE_INTERVALS := {
	"b": 0.24, # Pistol: half the base rate.
	"a": 0.08, # SMG: 1.5x faster than the base rate.
	"c": 0.5, # 3ПП: 0.5s interval between triple-shot bursts.
}
const DEFAULT_BURST_COUNT := 1
const WEAPON_BURST_COUNTS := {
	"c": 3, # 3ПП: triple-shot burst.
}
const DEFAULT_BURST_SHOT_INTERVAL := 0.08
const WEAPON_BURST_SHOT_INTERVALS := {
	"c": 0.08, # 3ПП: delay between shots inside a burst.
}
const DEFAULT_WEAPON_DAMAGE := 10
const WEAPON_DAMAGE := {
	"b": 5, # Pistol.
	"a": 6, # SMG.
	"c": 10, # 3ПП.
}
## Half-angle of the random shot cone, in degrees. Weapons not listed are
## perfectly accurate.
const DEFAULT_SPREAD_DEGREES := 0.0
const WEAPON_SPREAD_DEGREES := {
	"b": 3.6, # Pistol: small spread, so tap-firing still rewards aim.
	"a": 3.6, # SMG: same small cone as the pistol.
}
const TRACER_COLOR_DEFAULT := Color(0.4, 0.86, 1.0)
const TRACER_COLOR_SMG := Color(1.0, 0.82, 0.18)
const TRACER_COLOR_BLASTER_C := Color(0.35, 1.0, 0.5)
const FIRE_RAISE_TIME := 0.08
const FIRE_LOWER_TIME := 0.14
const FIRE_INPUT_DELAY := 0.1
## Fast enough to feel like a bullet, slow enough to read the streak.
const TRACER_SPEED := 70.0

const MAX_HEALTH := 100
const RESPAWN_DELAY := 5.0

const DAMAGE_SHAKE_DURATION := 0.22
const DAMAGE_SHAKE_STRENGTH := 0.0825
const DAMAGE_SHAKE_ROLL_DEGREES := 0.75

const LOCOMOTION_BLEND := 0.30
const JUMP_START_BLEND := 0.10
const AIR_BLEND := 0.20
const LAND_BLEND := 0.12
## If the player lands while moving, don't hold the planted landing pose for
## long: it would look like sliding. Jump_Land is only fully played when idle.
const LAND_MOVING_HOLD := 0.08
const LAND_MOVING_SPEED := 0.75

@export_group("Movement")
@export var run_speed := 6.5
## Backpedaling is slower than forward movement and strafing.
@export_range(0.1, 1.0, 0.05) var backward_speed_multiplier := 0.55
@export var acceleration := 42.0
@export var deceleration := 55.0
@export var air_acceleration := 14.0
@export var jump_velocity := 7.0
@export var gravity_strength := 18.0
@export var coyote_time := 0.12
@export var jump_buffer_time := 0.15

@export_group("Look")
## Radians per pixel of finger / mouse drag.
@export var touch_look_sensitivity := 0.0042
@export var min_pitch_degrees := -62.0
@export var max_pitch_degrees := 52.0

@export_group("Camera")
@export var camera_shoulder := 1.25
@export var camera_height := 0.35
@export var camera_distance := 3.3
## Hide the character when the camera is pushed this close by a wall.
@export var camera_hide_distance := 1.5

@export_group("Network")
## Remote proxies and server-driven players keep this disabled.
@export var local_controller := true

var team := "blue"
var _team_model_applied := ""
var health := MAX_HEALTH
var _alive := true

@export_group("Weapon")
## A weapon scene with `Grip`, `Muzzle` (required) and `Up` (optional) Marker3D
## children. The player computes the hand transform from those markers, so no
## manual rotation/position of the gun in player.tscn is needed.
@export var weapon_scene: PackedScene = preload("res://scenes/weapons/blaster_b.tscn")
@export var weapon_bone := "hand.r"
@export var weapon_scale := 1.35
## Offset of the grip in hand-bone local space.
@export var weapon_grip_offset := Vector3.ZERO
## The gun's Grip -> Muzzle direction is aligned with this hand-local axis.
## These values are calibrated in Idle_A: the muzzle points along the
## character's forward and the top of the gun points up.
@export var weapon_forward_axis := Vector3(-0.9648, 0.0, -0.2628)
@export var weapon_up_axis := Vector3(0.0, -1.0, 0.0)
## Extra roll around the barrel (Grip -> Muzzle) after marker alignment.
## 0 = as calibrated (top up, muzzle forward). Change to -90/90 if needed.
@export_range(-180.0, 180.0, 1.0) var weapon_roll_degrees := 0.0

enum AnimState { LOCOMOTION, JUMP_START, AIRBORNE, LAND }

@onready var _animation_player: AnimationPlayer = $VisualRoot/AnimationPlayer
@onready var _camera_pivot: Node3D = $CameraPivot
@onready var _visual_model: Node3D = get_node_or_null("VisualRoot/PlayerModel")
@onready var _skeleton: Skeleton3D = get_node_or_null("VisualRoot/PlayerModel/Rig_Medium/Skeleton3D")

var _camera: Camera3D
var _camera_shape: ShapeCast3D
var _camera_ray_query: PhysicsRayQueryParameters3D
var _shot_ray_query: PhysicsRayQueryParameters3D
var _input_frame_pool: Array[InputFrame] = []
var _input_frame_index := 0

var _weapon: Node3D
var _weapon_slot: BoneAttachment3D
var _weapon_pivot: Node3D
var _weapon_hand_idx := -1
var _weapon_forward_slot := Vector3.FORWARD
var _weapon_up_slot := Vector3.UP
var _fire_player: AnimationPlayer
var _fire_targets: Dictionary = {}
var _fire_lower_tracks: Dictionary = {}
var _fire_weight := 0.0
var _fire_lowering_timer := 0.0
var _firing := false
var _fire_hold := 0.0
var _fire_cooldown := 0.0
var _fire_queued := false
var _fire_delay := 0.0
var _burst_remaining := 0
var _burst_timer := 0.0
var _muzzle_flash: MeshInstance3D
var _muzzle_flash_pivot: Node3D
var _muzzle_flash_sprite: Sprite3D
var _muzzle_timer := 0.0
var _blaster_b_sound_players: Array[AudioStreamPlayer3D] = []

var _aim_yaw := 0.0
var _aim_pitch := deg_to_rad(-15.0)

var _touch_move := Vector2.ZERO
var _jump_buffered := 0.0
var _coyote := 0.0
var _jump_started := false

var _input_sequence := 0
var _input_history: Array = []

var _anim_state := AnimState.LOCOMOTION
var _anim_timer := 0.0
var _land_elapsed := 0.0
var _current_locomotion := ""

var _spawn_transform: Transform3D

var _camera_shake_time := 0.0
var _camera_shake_phase := 0.0
var _camera_shake_offset := Vector3.ZERO


func _ready() -> void:
	health = MAX_HEALTH
	_spawn_transform = global_transform
	for i in MAX_INPUT_HISTORY:
		_input_frame_pool.append(InputFrame.new())
	_attach_weapon()
	_setup_fire_animation()
	_setup_weapon_sounds()
	_setup_camera()
	_camera_pivot.rotation.x = _aim_pitch
	rotation.y = _aim_yaw
	_animation_player.play("Idle_A")
	set_process(local_controller)


func _process(_delta: float) -> void:
	# Camera/body yaw follows input immediately, even between physics ticks.
	rotation.y = _aim_yaw
	_camera_pivot.rotation.x = _aim_pitch
	_update_camera_shake(_delta)
	_update_camera_position()

	var target_weight := 1.0 if (_firing or _fire_hold > 0.0) else 0.0
	_fire_weight = move_toward(_fire_weight, target_weight, _delta * 8.0)
	_update_weapon_aim()
	_fire_hold = maxf(_fire_hold - _delta, 0.0)

	if _fire_player != null:
		if _firing or _fire_hold > 0.0:
			_fire_lowering_timer = 0.0
			if not _fire_player.is_playing():
				_fire_player.play("FirePose")
		elif _fire_lowering_timer > 0.0:
			_fire_lowering_timer -= _delta
			if _fire_lowering_timer <= 0.0:
				_fire_player.stop()
			else:
				_update_fire_lower()
		elif _fire_player.is_playing():
			_start_fire_lower()

	_update_muzzle_flash(_delta)


func _physics_process(delta: float) -> void:
	if not local_controller or not _alive:
		return

	var frame: InputFrame = _gather_input()
	_input_sequence += 1
	frame.sequence = _input_sequence
	_input_history.push_back(frame)
	if _input_history.size() > MAX_INPUT_HISTORY:
		_input_history.pop_front()

	simulate(frame, delta)
	_update_animation(delta)
	_update_firing(delta)

	if global_position.y < -15.0:
		respawn()


## Network entry point in the future: server calls this for every client frame.
func simulate(frame: InputFrame, delta: float) -> void:
	_jump_buffered = maxf(_jump_buffered - delta, 0.0)
	_coyote = coyote_time if is_on_floor() else maxf(_coyote - delta, 0.0)

	rotation.y = frame.aim_yaw

	# Camera-relative movement. `move.y` is negative when pushing forward.
	# Blend the speed down on the backpedal component before it ever reaches
	# move_and_slide(), so the authoritative server will use the same rule.
	var backpedal := clampf(frame.move.y, 0.0, 1.0)
	var speed_multiplier := lerpf(1.0, backward_speed_multiplier, backpedal)
	var wish_velocity: Vector3 = (
		transform.basis * Vector3(frame.move.x, 0.0, frame.move.y) * run_speed * speed_multiplier
	)
	var has_input := frame.move.length_squared() > 0.0001
	var rate := acceleration if is_on_floor() else air_acceleration
	if not has_input:
		rate = deceleration if is_on_floor() else air_acceleration * 0.35
	velocity.x = move_toward(velocity.x, wish_velocity.x, rate * delta)
	velocity.z = move_toward(velocity.z, wish_velocity.z, rate * delta)

	_jump_started = false
	var jumped := false
	if frame.jump and _coyote > 0.0:
		velocity.y = jump_velocity
		_jump_buffered = 0.0
		_coyote = 0.0
		_jump_started = true
		jumped = true

	if not is_on_floor():
		velocity.y -= gravity_strength * delta
	elif not jumped:
		velocity.y = 0.0

	move_and_slide()


## Called by the mobile HUD (and usable by any local input source).
func set_move_input(value: Vector2) -> void:
	_touch_move = value.limit_length(1.0)


## Look drag in physical pixels (touch or emulated mouse).
func add_look_input(relative_pixels: Vector2) -> void:
	_aim_yaw = wrapf(_aim_yaw - relative_pixels.x * touch_look_sensitivity, -PI, PI)
	_aim_pitch = clampf(
		_aim_pitch - relative_pixels.y * touch_look_sensitivity,
		deg_to_rad(min_pitch_degrees),
		deg_to_rad(max_pitch_degrees)
	)


func request_jump() -> void:
	_jump_buffered = jump_buffer_time


## Used by the level/game mode (and later the server) to place a player.
func set_spawn_transform(spawn: Transform3D) -> void:
	_spawn_transform = spawn
	global_transform = spawn


## Point the view at a given pitch on spawn, e.g. at a shooting-gallery row.
func set_aim_pitch_degrees(value: float) -> void:
	_aim_pitch = clampf(
		deg_to_rad(value), deg_to_rad(min_pitch_degrees), deg_to_rad(max_pitch_degrees)
	)
	if _camera_pivot != null:
		_camera_pivot.rotation.x = _aim_pitch


func set_team(value: String) -> void:
	if not TEAM_MODELS.has(value):
		return
	team = value
	if _team_model_applied == value:
		return
	_team_model_applied = value
	_apply_team_model(value)


func get_team() -> String:
	return team


func set_selection_hidden(hidden: bool) -> void:
	var visual_root := get_node_or_null("VisualRoot") as Node3D
	if visual_root != null:
		visual_root.visible = not hidden
	var collision := get_node_or_null("Collision") as CollisionShape3D
	if collision != null:
		collision.set_deferred("disabled", hidden)


func _apply_team_model(value: String) -> void:
	if _visual_model == null or _visual_model.get_parent() == null:
		return
	var visual_root := _visual_model.get_parent()
	var old_model := _visual_model
	var model_index := old_model.get_index()

	var anim_name := _animation_player.current_animation
	var anim_position := _animation_player.current_animation_position
	_animation_player.stop()

	visual_root.remove_child(old_model)
	old_model.queue_free()

	var model_scene: PackedScene = TEAM_MODELS[value]
	var new_model := model_scene.instantiate() as Node3D
	new_model.name = "PlayerModel"
	visual_root.add_child(new_model)
	visual_root.move_child(new_model, model_index)

	_visual_model = new_model
	_skeleton = new_model.find_child("Skeleton3D", true, false) as Skeleton3D

	# AnimationPlayer caches its root node. Force it to resolve the new model.
	var animation_root := _animation_player.root_node
	_animation_player.root_node = NodePath("")
	_animation_player.root_node = animation_root
	if _fire_player != null:
		_fire_player.stop()
		_fire_player.root_node = NodePath("")
		_fire_player.root_node = animation_root

	# Reattach the weapon to the new skeleton and keep the current animation.
	_attach_weapon()
	_animation_player.play(anim_name if anim_name != &"" else &"Idle_A")
	_animation_player.seek(anim_position, true)
	_update_weapon_aim()


func collect_weapon(weapon_id: String, ammo: int = 30) -> void:
	var inventory := get_node_or_null("WeaponInventory")
	if inventory != null and inventory.has_method("collect"):
		inventory.collect(weapon_id, ammo)


func equip_weapon_scene(scene: PackedScene) -> void:
	if scene == null:
		return
	stop_firing()
	_fire_queued = false
	_cancel_burst()
	weapon_scene = scene
	_attach_weapon()


## Display-only pose for menu showcases; does not enable input or firing.
func set_display_pose() -> void:
	if _fire_player == null:
		return
	_fire_player.play("FirePose")
	_fire_weight = 1.0
	# Let the raised-arm pose reach the skeleton before aligning the weapon.
	await get_tree().create_timer(0.15).timeout
	_update_weapon_aim()


func start_firing() -> void:
	if not local_controller or not _alive:
		return
	_firing = true
	if _fire_cooldown <= 0.0 and _burst_remaining <= 0 and not _fire_queued:
		_fire_queued = true
		_fire_delay = FIRE_INPUT_DELAY
	_fire_hold = 0.18
	_fire_lowering_timer = 0.0
	_start_fire_animation()


func stop_firing() -> void:
	_firing = false


## Damage entry point. Pass the attacker's team to keep friendly fire off.
func take_damage(amount: int, source_team := "") -> void:
	if not _alive or amount <= 0:
		return
	if source_team != "" and source_team == team:
		return
	health = maxi(health - amount, 0)
	health_changed.emit(health, MAX_HEALTH)
	if local_controller:
		_start_damage_shake()
	if health <= 0:
		_die()


func get_health() -> int:
	return health


func is_alive() -> bool:
	return _alive


func _die() -> void:
	if not _alive:
		return
	_alive = false
	_firing = false
	_fire_hold = 0.0
	_fire_queued = false
	_fire_cooldown = 0.0
	_fire_delay = 0.0
	_cancel_burst()
	_fire_lowering_timer = 0.0
	_fire_weight = 0.0
	if _fire_player != null:
		_fire_player.stop()
	_hide_muzzle_flash()
	velocity = Vector3.ZERO
	_touch_move = Vector2.ZERO
	_jump_buffered = 0.0
	_coyote = 0.0

	var visual_root := get_node_or_null("VisualRoot") as Node3D
	if visual_root != null:
		visual_root.visible = false
	var collision := get_node_or_null("Collision") as CollisionShape3D
	if collision != null:
		collision.set_deferred("disabled", true)

	died.emit()
	await get_tree().create_timer(RESPAWN_DELAY).timeout
	if is_inside_tree():
		_respawn_after_death()


func _respawn_after_death() -> void:
	health = MAX_HEALTH
	_alive = true
	global_transform = _spawn_transform
	velocity = Vector3.ZERO
	_touch_move = Vector2.ZERO
	_jump_buffered = 0.0
	_coyote = 0.0
	_firing = false
	_fire_hold = 0.0
	_fire_queued = false
	_fire_cooldown = 0.0
	_fire_delay = 0.0
	_cancel_burst()
	_fire_lowering_timer = 0.0
	_fire_weight = 0.0
	_anim_state = AnimState.LOCOMOTION
	_anim_timer = 0.0
	_current_locomotion = ""

	var visual_root := get_node_or_null("VisualRoot") as Node3D
	if visual_root != null:
		visual_root.visible = true
	var collision := get_node_or_null("Collision") as CollisionShape3D
	if collision != null:
		collision.set_deferred("disabled", false)

	_play_animation("Idle_A", LOCOMOTION_BLEND)
	health_changed.emit(health, MAX_HEALTH)
	respawned.emit()


func respawn() -> void:
	if not _alive:
		return
	global_transform = _spawn_transform
	velocity = Vector3.ZERO
	_touch_move = Vector2.ZERO
	_jump_buffered = 0.0
	_coyote = 0.0
	_fire_delay = 0.0
	_anim_state = AnimState.LOCOMOTION
	_current_locomotion = ""
	if health != MAX_HEALTH:
		health = MAX_HEALTH
		health_changed.emit(health, MAX_HEALTH)
	_play_animation("Idle_A", LOCOMOTION_BLEND)


func _gather_input() -> InputFrame:
	var frame := _input_frame_pool[_input_frame_index]
	_input_frame_index = (_input_frame_index + 1) % MAX_INPUT_HISTORY

	var move := _touch_move
	if move.length_squared() < 0.0025:
		move = Input.get_vector("move_left", "move_right", "move_forward", "move_backward")
	frame.move = move.limit_length(1.0)
	frame.aim_yaw = _aim_yaw
	frame.aim_pitch = _aim_pitch

	if Input.is_action_just_pressed("jump"):
		_jump_buffered = jump_buffer_time
	frame.jump = _jump_buffered > 0.0

	return frame


func _update_animation(delta: float) -> void:
	if _jump_started:
		_jump_started = false
		_anim_state = AnimState.JUMP_START
		_anim_timer = _animation_length("Jump_Start")
		_current_locomotion = ""
		_play_animation("Jump_Start", JUMP_START_BLEND)
		return

	var on_floor := is_on_floor()

	match _anim_state:
		AnimState.LOCOMOTION:
			if not on_floor:
				_enter_airborne()
			else:
				_update_locomotion_animation()
		AnimState.JUMP_START:
			_anim_timer -= delta
			if _anim_timer <= 0.0:
				_enter_airborne()
		AnimState.AIRBORNE:
			if on_floor:
				_enter_land()
		AnimState.LAND:
			_land_elapsed += delta
			_anim_timer -= delta
			var landing_speed := Vector2(velocity.x, velocity.z).length()
			if (
				_anim_timer <= 0.0
				or (landing_speed > LAND_MOVING_SPEED and _land_elapsed >= LAND_MOVING_HOLD)
			):
				_anim_state = AnimState.LOCOMOTION
				_current_locomotion = ""
				# Blend out the planted landing pose faster while running, so the
				# feet don't appear to glide across the floor.
				_update_locomotion_animation(0.12 if landing_speed > LAND_MOVING_SPEED else LOCOMOTION_BLEND)


func _enter_airborne() -> void:
	_anim_state = AnimState.AIRBORNE
	_current_locomotion = ""
	_play_animation("Jump_Idle", AIR_BLEND)


func _enter_land() -> void:
	_anim_state = AnimState.LAND
	_land_elapsed = 0.0
	var full_land := _animation_length("Jump_Land")
	var planar_speed := Vector2(velocity.x, velocity.z).length()
	_anim_timer = minf(full_land, LAND_MOVING_HOLD) if planar_speed > LAND_MOVING_SPEED else full_land
	_current_locomotion = ""
	_play_animation("Jump_Land", LAND_BLEND)


func _update_locomotion_animation(blend_override := -1.0) -> void:
	var local_velocity: Vector3 = transform.basis.inverse() * velocity
	var planar := Vector2(local_velocity.x, local_velocity.z)
	var speed := planar.length()

	var anim := "Idle_A"
	if speed > 0.15:
		if absf(planar.x) > absf(planar.y) * 0.9:
			anim = "Running_Strafe_Right" if planar.x > 0.0 else "Running_Strafe_Left"
		elif planar.y > 0.0:
			anim = "Walking_Backwards"
		elif speed < run_speed * 0.55:
			anim = "Walking_A"
		else:
			anim = "Running_A"

	if anim == _current_locomotion:
		return

	var previous := _current_locomotion
	_current_locomotion = anim
	var sync_phase := (
		previous != ""
		and previous != "Idle_A"
		and anim != "Idle_A"
	)
	var blend := LOCOMOTION_BLEND if blend_override < 0.0 else blend_override
	_play_animation(anim, blend, sync_phase)


func _play_animation(anim_name: StringName, blend: float, sync_phase := false) -> void:
	if _animation_player.current_animation == anim_name:
		return

	var phase := 0.0
	var can_sync := sync_phase and _animation_player.current_animation != &"" and _animation_player.is_playing()
	if can_sync:
		var old_animation := _animation_player.get_animation(_animation_player.current_animation)
		if old_animation != null and old_animation.length > 0.0:
			phase = fposmod(_animation_player.current_animation_position, old_animation.length) / old_animation.length

	_animation_player.play(anim_name, blend)

	if can_sync:
		var new_animation := _animation_player.get_animation(anim_name)
		if new_animation != null and new_animation.length > 0.0:
			_animation_player.seek(phase * new_animation.length, true)


func _animation_length(anim_name: StringName) -> float:
	var animation := _animation_player.get_animation(anim_name)
	return animation.length if animation != null else 0.4


func _setup_camera() -> void:
	# Be robust to older player scenes that still contain a SpringArm3D.
	var spring := _camera_pivot.get_node_or_null("SpringArm3D") as SpringArm3D
	_camera = _camera_pivot.find_child("Camera3D", true, false) as Camera3D
	if _camera != null and _camera.get_parent() != _camera_pivot:
		var old_parent := _camera.get_parent()
		old_parent.remove_child(_camera)
		_camera_pivot.add_child(_camera)
	if spring != null:
		spring.queue_free()

	if _camera == null:
		push_error("Player camera not found.")
		return

	_camera.current = true
	_camera.position = Vector3(camera_shoulder, camera_height, camera_distance)
	_camera_ray_query = PhysicsRayQueryParameters3D.create(Vector3.ZERO, Vector3.ZERO, 2)
	_shot_ray_query = PhysicsRayQueryParameters3D.create(Vector3.ZERO, Vector3.ZERO, 2)
	_shot_ray_query.exclude = [get_rid()]

	_camera_shape = _camera_pivot.get_node_or_null("CameraShapeCast") as ShapeCast3D
	if _camera_shape == null:
		_camera_shape = ShapeCast3D.new()
		_camera_shape.name = "CameraShapeCast"
		var sphere := SphereShape3D.new()
		sphere.radius = 0.3
		_camera_shape.shape = sphere
		_camera_pivot.add_child(_camera_shape)
	# Collide only with world geometry (layer 2); ignore invisible camera ceilings
	# on layer 3 so standing on elevated objects does not trap the camera.
	_camera_shape.collision_mask = 2
	_camera_shape.enabled = true


func _update_camera_position() -> void:
	if _camera == null:
		return

	# The pitch/yaw were just changed this frame. Force the transform chain so
	# the shape cast and the backstop ray use the same pose as the camera.
	force_update_transform()
	_camera_pivot.force_update_transform()

	var desired := Vector3(camera_shoulder, camera_height, camera_distance)
	var safe_fraction := 1.0
	if _camera_shape != null:
		_camera_shape.target_position = desired
		_camera_shape.force_shapecast_update()
		if _camera_shape.is_colliding():
			safe_fraction = clampf(
				_camera_shape.get_closest_collision_safe_fraction(), 0.0, 1.0
			)

	# Backstop ray: the sphere cast can slip past a thin edge while walking
	# into a wall. A direct ray from the pivot catches it and pulls the camera
	# back in front of the obstacle.
	var pivot_position := _camera_pivot.global_position
	var target_position := _camera_pivot.global_transform * desired
	_camera_ray_query.from = pivot_position
	_camera_ray_query.to = target_position
	var hit := get_world_3d().direct_space_state.intersect_ray(_camera_ray_query)
	if not hit.is_empty():
		var full_distance := pivot_position.distance_to(target_position)
		if full_distance > 0.001:
			var allowed := maxf(
				pivot_position.distance_to(hit["position"]) - 0.08, 0.0
			)
			safe_fraction = minf(safe_fraction, allowed / full_distance)

	desired *= safe_fraction
	_camera.position = desired + _camera_shake_offset
	if _visual_model != null:
		_visual_model.visible = desired.length() >= camera_hide_distance


func _start_damage_shake() -> void:
	_camera_shake_time = DAMAGE_SHAKE_DURATION
	_camera_shake_phase = randf() * TAU


func _update_camera_shake(delta: float) -> void:
	if _camera_shake_time <= 0.0:
		if _camera_shake_offset != Vector3.ZERO:
			_camera_shake_offset = Vector3.ZERO
			if _camera != null:
				_camera.rotation.z = 0.0
		return

	_camera_shake_time = maxf(_camera_shake_time - delta, 0.0)
	var fade := _camera_shake_time / DAMAGE_SHAKE_DURATION
	_camera_shake_phase += delta * 72.0
	_camera_shake_offset = Vector3(
		sin(_camera_shake_phase * 1.7),
		cos(_camera_shake_phase * 1.3),
		0.0
	) * (DAMAGE_SHAKE_STRENGTH * fade)
	if _camera != null:
		_camera.rotation.z = (
			sin(_camera_shake_phase * 0.9)
			* deg_to_rad(DAMAGE_SHAKE_ROLL_DEGREES)
			* fade
		)


func _update_weapon_aim() -> void:
	if _weapon_pivot == null or _weapon == null or _weapon_hand_idx < 0 or _skeleton == null:
		return
	if _fire_weight <= 0.001:
		_weapon_pivot.transform.basis = Basis.IDENTITY
		return

	var hand_global := (
		_skeleton.global_transform.basis
		* _skeleton.get_bone_global_pose(_weapon_hand_idx).basis
	).orthonormalized()
	var desired_forward := (-global_transform.basis.z).normalized()
	var desired_up := Vector3.UP
	var desired_basis := Basis(
		desired_forward,
		desired_up,
		desired_forward.cross(desired_up)
	).orthonormalized()
	var source_basis := Basis(
		_weapon_forward_slot,
		_weapon_up_slot,
		_weapon_forward_slot.cross(_weapon_up_slot)
	).orthonormalized()
	var correction := hand_global.inverse() * desired_basis * source_basis.transposed()
	var correction_quat := correction.get_rotation_quaternion()
	var blended := Quaternion.IDENTITY.slerp(correction_quat, _fire_weight)
	_weapon_pivot.transform.basis = Basis(blended)


func _attach_weapon() -> void:
	_weapon = null
	_weapon_slot = null
	_weapon_pivot = null
	_weapon_hand_idx = -1
	var skeleton := _skeleton
	if skeleton == null:
		push_error("Player has no Skeleton3D; weapon was not attached.")
		return

	# Remove older weapon nodes if a scene still has them, so there is exactly
	# one runtime weapon (older saves may contain these).
	var old_slot := skeleton.get_node_or_null("WeaponSlot")
	if old_slot != null:
		skeleton.remove_child(old_slot)
		old_slot.queue_free()
	for legacy_name in ["BlasterB", "blasterB2"]:
		var legacy := find_child(legacy_name, true, false)
		if legacy != null:
			legacy.queue_free()

	if weapon_scene == null:
		push_error("Player.weapon_scene is not set.")
		return

	var weapon := weapon_scene.instantiate() as Node3D
	var grip_marker := weapon.get_node_or_null("Grip") as Node3D
	var muzzle_marker := weapon.get_node_or_null("Muzzle") as Node3D
	var up_marker := weapon.get_node_or_null("Up") as Node3D
	if grip_marker == null or muzzle_marker == null:
		push_error("Weapon scene must contain Grip and Muzzle Marker3D nodes.")
		return

	# Build the weapon's own frame from the authored markers: X = aim direction,
	# Y = top direction.
	var grip := grip_marker.position
	var forward := (muzzle_marker.position - grip).normalized()
	var up_hint := Vector3.UP
	if up_marker != null:
		up_hint = (up_marker.position - grip).normalized()
	var up := up_hint - forward * up_hint.dot(forward)
	if up.length_squared() < 0.0001:
		up = forward.cross(Vector3.RIGHT)
		if up.length_squared() < 0.0001:
			up = forward.cross(Vector3.UP)
	up = up.normalized()
	var source := Basis(forward, up, forward.cross(up))

	# Target frame in the hand bone's local space.
	var target_forward := weapon_forward_axis.normalized()
	var target_up_hint := weapon_up_axis
	var target_up := target_up_hint - target_forward * target_up_hint.dot(target_forward)
	if target_up.length_squared() < 0.0001:
		target_up = target_forward.cross(Vector3.RIGHT)
		if target_up.length_squared() < 0.0001:
			target_up = target_forward.cross(Vector3.UP)
	target_up = target_up.normalized()
	var target := Basis(target_forward, target_up, target_forward.cross(target_up))

	# Grip goes to the hand anchor; the muzzle follows target_forward.
	var rotation := target * source.transposed()
	# Optional roll around the barrel axis, without changing the aim direction.
	if not is_zero_approx(weapon_roll_degrees):
		rotation = Basis(target_forward, deg_to_rad(weapon_roll_degrees)) * rotation
	var origin := weapon_grip_offset - rotation * (grip * weapon_scale)
	weapon.transform = Transform3D(rotation * weapon_scale, origin)

	var slot := BoneAttachment3D.new()
	slot.name = "WeaponSlot"
	slot.bone_name = weapon_bone
	skeleton.add_child(slot)

	var weapon_pivot := Node3D.new()
	weapon_pivot.name = "WeaponPivot"
	slot.add_child(weapon_pivot)
	weapon_pivot.add_child(weapon)

	_weapon = weapon
	_weapon_slot = slot
	_weapon_pivot = weapon_pivot
	_weapon_hand_idx = skeleton.find_bone(weapon_bone)
	# Aim the actual visual barrel (+Z of the gun model) rather than the
	# authored Muzzle marker, so the gun can't be rolled/sideways while firing.
	_weapon_forward_slot = (weapon.transform.basis * Vector3(0.0, 0.0, 1.0)).normalized()
	_weapon_up_slot = (weapon.transform.basis * Vector3(0.0, 1.0, 0.0)).normalized()
	var up_correction := _weapon_up_slot - _weapon_forward_slot * _weapon_up_slot.dot(_weapon_forward_slot)
	if up_correction.length_squared() > 0.0001:
		_weapon_up_slot = up_correction.normalized()
	_attach_muzzle_flash_to_weapon()


func _setup_fire_animation() -> void:
	var skeleton := _skeleton
	if skeleton == null:
		return

	var chest_idx := skeleton.find_bone("chest")
	var upper_idx := skeleton.find_bone("upperarm.r")
	var lower_idx := skeleton.find_bone("lowerarm.r")
	var wrist_idx := skeleton.find_bone("wrist.r")
	var hand_idx := skeleton.find_bone("hand.r")
	if chest_idx < 0 or upper_idx < 0 or lower_idx < 0 or wrist_idx < 0 or hand_idx < 0:
		push_error("Fire animation bone chain is missing.")
		return

	# The rest/T-pose right arm points sideways. Rotate the whole straight arm
	# 90 degrees around the model Y axis so it points forward.
	var chest_rest := skeleton.get_bone_global_rest(chest_idx).basis
	var upper_rest := skeleton.get_bone_global_rest(upper_idx).basis
	var desired_upper_global := Basis(Vector3.UP, PI * 0.5) * upper_rest
	var upper_local := (chest_rest.transposed() * desired_upper_global).get_rotation_quaternion()

	var targets := {
		"upperarm.r": upper_local,
		"lowerarm.r": skeleton.get_bone_rest(lower_idx).basis.get_rotation_quaternion(),
		"wrist.r": skeleton.get_bone_rest(wrist_idx).basis.get_rotation_quaternion(),
		"hand.r": skeleton.get_bone_rest(hand_idx).basis.get_rotation_quaternion(),
	}

	# The fire player sits after the locomotion AnimationPlayer in the tree and
	# only animates the right arm, so it overrides that arm on top of every
	# base animation while leaving legs/body intact.
	_fire_targets = targets
	var fire_animation := Animation.new()
	fire_animation.length = 1.0
	fire_animation.loop_mode = Animation.LOOP_LINEAR
	for bone_name in targets:
		var track := fire_animation.add_track(Animation.TYPE_ROTATION_3D)
		fire_animation.track_set_path(track, NodePath("Rig_Medium/Skeleton3D:" + bone_name))
		fire_animation.rotation_track_insert_key(track, 0.0, targets[bone_name])
		fire_animation.rotation_track_insert_key(track, 1.0, targets[bone_name])

	var fire_library := AnimationLibrary.new()
	fire_library.add_animation("FirePose", fire_animation)

	_fire_player = AnimationPlayer.new()
	_fire_player.name = "FireAnimationPlayer"
	_fire_player.root_node = _animation_player.root_node
	_fire_player.add_animation_library("", fire_library)
	_animation_player.get_parent().add_child(_fire_player)

	_setup_muzzle_flash()


func _start_fire_animation() -> void:
	if _fire_player == null or _skeleton == null or _fire_targets.is_empty():
		return

	# Raise only the right arm from its current pose to the fire pose, then hold
	# it. Legs/body keep playing their current animation.
	var fire_animation := Animation.new()
	fire_animation.length = 3600.0
	fire_animation.loop_mode = Animation.LOOP_NONE
	for bone_name in _fire_targets:
		var bone_idx := _skeleton.find_bone(bone_name)
		if bone_idx < 0:
			continue
		var base_rotation := _skeleton.get_bone_pose_rotation(bone_idx)
		var track := fire_animation.add_track(Animation.TYPE_ROTATION_3D)
		fire_animation.track_set_path(track, NodePath("Rig_Medium/Skeleton3D:" + bone_name))
		fire_animation.rotation_track_insert_key(track, 0.0, base_rotation)
		fire_animation.rotation_track_insert_key(track, FIRE_RAISE_TIME, _fire_targets[bone_name])
		fire_animation.rotation_track_insert_key(track, 3600.0, _fire_targets[bone_name])

	_fire_player.stop()
	_fire_player.remove_animation_library("")
	var fire_library := AnimationLibrary.new()
	fire_library.add_animation("FirePose", fire_animation)
	_fire_player.add_animation_library("", fire_library)
	_fire_player.play("FirePose")
	_fire_lowering_timer = 0.0
	_fire_lower_tracks.clear()


func _start_fire_lower() -> void:
	if _fire_player == null or _skeleton == null or _fire_targets.is_empty():
		return

	# Animate the arm back into the pose the base locomotion clip will have by
	# the time the transition ends. Sampling ahead avoids a visible snap when
	# the fire layer is stopped (important while running, when the arm swings).
	_fire_lower_tracks.clear()
	var lower_animation := Animation.new()
	lower_animation.length = 10.0
	lower_animation.loop_mode = Animation.LOOP_NONE
	for bone_name in _fire_targets:
		var bone_idx := _skeleton.find_bone(bone_name)
		if bone_idx < 0:
			continue
		var target := _sample_base_rotation(bone_name, FIRE_LOWER_TIME)
		var track := lower_animation.add_track(Animation.TYPE_ROTATION_3D)
		lower_animation.track_set_path(track, NodePath("Rig_Medium/Skeleton3D:" + bone_name))
		lower_animation.rotation_track_insert_key(track, 0.0, _fire_targets[bone_name])
		lower_animation.rotation_track_insert_key(track, FIRE_LOWER_TIME, target)
		lower_animation.rotation_track_insert_key(track, 10.0, target)
		_fire_lower_tracks[bone_name] = track

	_fire_player.stop()
	_fire_player.remove_animation_library("")
	var lower_library := AnimationLibrary.new()
	lower_library.add_animation("FireLower", lower_animation)
	_fire_player.add_animation_library("", lower_library)
	_fire_player.play("FireLower")
	_fire_lowering_timer = FIRE_LOWER_TIME


func _update_fire_lower() -> void:
	if _fire_player == null or _fire_lower_tracks.is_empty():
		return
	var animation := _fire_player.get_animation("FireLower")
	if animation == null:
		return

	# Re-aim the final key at the base pose the arm will actually have when the
	# layer stops. The locomotion clip keeps advancing during the transition,
	# so a target sampled only once would leave a small snap at the end.
	var remaining := maxf(_fire_lowering_timer, 0.0)
	for bone_name in _fire_lower_tracks:
		var track: int = _fire_lower_tracks[bone_name]
		var target := _sample_base_rotation(bone_name, remaining)
		animation.rotation_track_insert_key(track, FIRE_LOWER_TIME, target)
		animation.rotation_track_insert_key(track, 10.0, target)


func _sample_base_rotation(bone_name: String, time_offset := 0.0) -> Quaternion:
	var bone_idx := _skeleton.find_bone(bone_name) if _skeleton != null else -1
	var fallback := Quaternion.IDENTITY
	if bone_idx >= 0:
		fallback = _skeleton.get_bone_pose_rotation(bone_idx)

	var anim_name := _animation_player.current_animation
	if anim_name == &"":
		return fallback
	var animation := _animation_player.get_animation(anim_name)
	if animation == null or animation.length <= 0.0:
		return fallback

	var sample_time := _animation_player.current_animation_position + time_offset
	sample_time = fposmod(sample_time, animation.length)

	for track in animation.get_track_count():
		var path := str(animation.track_get_path(track))
		if not path.ends_with(":" + bone_name):
			continue
		if animation.track_get_type(track) != Animation.TYPE_ROTATION_3D:
			continue
		return animation.rotation_track_interpolate(track, sample_time)

	return fallback


func _setup_muzzle_flash() -> void:
	if _muzzle_flash_pivot != null:
		return

	# Everything below lives under a pivot that gets parented to the weapon's
	# `flash` marker, so the flash follows the gun through recoil and sway.
	_muzzle_flash_pivot = Node3D.new()
	_muzzle_flash_pivot.name = "MuzzleFlash"
	add_child(_muzzle_flash_pivot)

	var flash_material := StandardMaterial3D.new()
	flash_material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	flash_material.albedo_color = Color(1.0, 0.8, 0.4)
	flash_material.emission_enabled = true
	flash_material.emission = Color(1.0, 0.55, 0.15)
	flash_material.emission_energy_multiplier = 5.0

	var flash_mesh := SphereMesh.new()
	flash_mesh.radius = 0.05
	flash_mesh.height = 0.1
	flash_mesh.radial_segments = 16
	flash_mesh.rings = 8

	_muzzle_flash = MeshInstance3D.new()
	_muzzle_flash.name = "Glow"
	_muzzle_flash.mesh = flash_mesh
	_muzzle_flash.material_override = flash_material
	_muzzle_flash.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_muzzle_flash.visible = false
	_muzzle_flash_pivot.add_child(_muzzle_flash)

	var flash_light := OmniLight3D.new()
	flash_light.light_color = Color(1.0, 0.6, 0.2)
	flash_light.light_energy = 1.8
	flash_light.omni_range = 3.0
	_muzzle_flash.add_child(flash_light)

	_muzzle_flash_sprite = MUZZLE_FLASH_SCENE.instantiate() as Sprite3D
	_muzzle_flash_sprite.name = "Flame"
	# Oriented manually every frame: it has to face the camera but still
	# inherit the weapon's position/rotation from its parent.
	_muzzle_flash_sprite.billboard = BaseMaterial3D.BILLBOARD_DISABLED
	_muzzle_flash_sprite.visible = false
	_muzzle_flash_sprite.finished.connect(_on_muzzle_flash_sprite_finished)
	_muzzle_flash_pivot.add_child(_muzzle_flash_sprite)
	_muzzle_flash_sprite.stop()

	_attach_muzzle_flash_to_weapon()


## Reparents the flash under the current weapon's `flash` marker and keeps its
## world size independent of `weapon_scale`.
func _attach_muzzle_flash_to_weapon() -> void:
	if _muzzle_flash_pivot == null:
		return
	var marker: Node3D = null
	if _weapon != null:
		marker = _find_weapon_flash_marker(_weapon)
	var parent: Node3D = marker if marker != null else self
	var parent_scale := 1.0
	if marker != null:
		parent_scale = maxf(_weapon.global_transform.basis.get_scale().x, 0.001)
	if _muzzle_flash_pivot.get_parent() != parent:
		_muzzle_flash_pivot.reparent(parent, false)
	_muzzle_flash_pivot.position = Vector3(0.0, 0.0, 0.05)
	_muzzle_flash_pivot.rotation = Vector3.ZERO
	_muzzle_flash_pivot.scale = Vector3.ONE * (1.0 / parent_scale)
	_hide_muzzle_flash()


func _hide_muzzle_flash() -> void:
	_muzzle_timer = 0.0
	if _muzzle_flash != null:
		_muzzle_flash.visible = false
	if _muzzle_flash_sprite != null:
		_muzzle_flash_sprite.stop()
		_muzzle_flash_sprite.visible = false


func _on_muzzle_flash_sprite_finished() -> void:
	if _muzzle_flash_sprite == null:
		return
	_muzzle_flash_sprite.stop()
	_muzzle_flash_sprite.visible = false


func _orient_muzzle_flash_sprite() -> void:
	if _camera == null or _weapon == null or _muzzle_flash_sprite == null:
		return
	var cam_basis := _camera.global_transform.basis
	var barrel := _weapon.global_transform.basis.z.normalized()
	var cam_forward := -cam_basis.z
	var projected := barrel - cam_forward * barrel.dot(cam_forward)
	var roll := 0.0
	if projected.length_squared() > 0.0001:
		projected = projected.normalized()
		roll = atan2(projected.dot(cam_basis.y), projected.dot(cam_basis.x))
	var sprite_transform := _muzzle_flash_sprite.global_transform
	sprite_transform.basis = cam_basis * Basis(Vector3(0.0, 0.0, 1.0), roll)
	_muzzle_flash_sprite.global_transform = sprite_transform



func _cancel_burst() -> void:
	_burst_remaining = 0
	_burst_timer = 0.0


func _update_firing(delta: float) -> void:
	if _burst_remaining > 0:
		_burst_timer = maxf(_burst_timer - delta, 0.0)
		if _burst_timer > 0.0:
			return
	else:
		_fire_cooldown = maxf(_fire_cooldown - delta, 0.0)
		if _fire_cooldown > 0.0:
			_fire_queued = false
			return
		if _fire_delay > 0.0:
			_fire_delay = maxf(_fire_delay - delta, 0.0)
			if _fire_delay > 0.0:
				return
		if not (_firing or _fire_queued):
			return

	_fire_queued = false
	_fire_delay = 0.0
	var next_burst := _burst_remaining - 1 if _burst_remaining > 0 else _current_burst_count() - 1
	if _try_fire():
		_fire_hold = maxf(_fire_hold, 0.18)
		if next_burst > 0:
			_burst_remaining = next_burst
			_burst_timer = _current_burst_shot_interval()
		else:
			_burst_remaining = 0
			_burst_timer = 0.0
			_fire_cooldown = _current_fire_interval()
	else:
		_fire_delay = 0.0
		_cancel_burst()
		_firing = false


func _active_weapon_id() -> String:
	var inventory := get_node_or_null("WeaponInventory")
	if inventory != null and inventory.has_method("active_slot"):
		var slot: Dictionary = inventory.active_slot()
		if not slot.is_empty():
			return str(slot["id"])
	return "b"


func _current_fire_interval() -> float:
	return float(WEAPON_FIRE_INTERVALS.get(_active_weapon_id(), DEFAULT_FIRE_INTERVAL))


func _current_burst_count() -> int:
	return int(WEAPON_BURST_COUNTS.get(_active_weapon_id(), DEFAULT_BURST_COUNT))


func _current_burst_shot_interval() -> float:
	return float(
		WEAPON_BURST_SHOT_INTERVALS.get(_active_weapon_id(), DEFAULT_BURST_SHOT_INTERVAL)
	)


func _current_tracer_color() -> Color:
	var weapon_id := _active_weapon_id()
	if weapon_id == "a":
		return TRACER_COLOR_SMG
	if weapon_id == "c":
		return TRACER_COLOR_BLASTER_C
	return TRACER_COLOR_DEFAULT


func _current_damage() -> int:
	return int(WEAPON_DAMAGE.get(_active_weapon_id(), DEFAULT_WEAPON_DAMAGE))


func _current_spread_degrees() -> float:
	return float(WEAPON_SPREAD_DEGREES.get(_active_weapon_id(), DEFAULT_SPREAD_DEGREES))


## Jitters a shot direction inside a cone. The random point is chosen uniformly
## over the cone's circular cross-section, so the middle isn't favored.
func _apply_spread(direction: Vector3) -> Vector3:
	var spread := _current_spread_degrees()
	if spread <= 0.0:
		return direction

	var up_hint := Vector3.UP if absf(direction.dot(Vector3.UP)) < 0.98 else Vector3.RIGHT
	var right := direction.cross(up_hint).normalized()
	var up := right.cross(direction).normalized()
	var radius := tan(deg_to_rad(spread)) * sqrt(randf())
	var angle := randf() * TAU
	return (
		direction + right * radius * cos(angle) + up * radius * sin(angle)
	).normalized()


func _try_fire() -> bool:
	var inventory := get_node_or_null("WeaponInventory")
	if inventory == null or not inventory.has_method("consume_ammo"):
		return false
	if not inventory.consume_ammo(1):
		return false
	_fire_shot()
	return true


func _fire_shot() -> void:
	if _camera == null:
		return

	var camera_forward := _apply_spread(-_camera.global_transform.basis.z)
	var from := _camera.global_position
	var to := from + camera_forward * 100.0
	var muzzle_marker: Node3D = null
	var grip_marker: Node3D = null
	if _weapon != null:
		muzzle_marker = _find_weapon_flash_marker(_weapon)
		grip_marker = _weapon.find_child("Grip", true, false) as Node3D
	# Bullets leave the hand at the gun's grip, not from the character's head.
	var shot_origin := from + camera_forward * 0.6
	if grip_marker != null:
		shot_origin = grip_marker.global_position
	elif muzzle_marker != null:
		shot_origin = muzzle_marker.global_position

	_shot_ray_query.from = from
	_shot_ray_query.to = to
	var hit := get_world_3d().direct_space_state.intersect_ray(_shot_ray_query)
	var end_position := to
	if not hit.is_empty():
		end_position = hit["position"]

	_spawn_tracer(shot_origin, end_position, _current_tracer_color())
	if muzzle_marker != null:
		_spawn_muzzle_flash(muzzle_marker)
		if _active_weapon_id() == "b":
			_play_blaster_b_shot(muzzle_marker)

	if not hit.is_empty():
		var hit_position: Vector3 = hit["position"]
		var hit_normal: Vector3 = hit["normal"]
		var collider := hit.get("collider") as Node
		var with_decal := collider != null and collider.is_in_group("bullet_decal")
		var is_target := collider != null and collider.is_in_group("target")
		var is_enemy := false
		if is_target:
			if collider.has_method("is_enemy_of"):
				is_enemy = bool(collider.call("is_enemy_of", team))
			else:
				is_enemy = true
		var headshot := false
		if is_enemy and collider.has_method("is_headshot"):
			headshot = bool(collider.call("is_headshot", hit_position))
		var damage := _current_damage()
		var delay := clampf(shot_origin.distance_to(end_position) / TRACER_SPEED, 0.015, 0.7)
		get_tree().create_timer(delay).timeout.connect(
			_spawn_hit_effects.bind(
				hit_position, hit_normal, with_decal, collider, is_enemy, headshot, damage
			)
		)

	if _muzzle_flash != null and muzzle_marker != null:
		_muzzle_flash.global_position = muzzle_marker.global_position
		_muzzle_flash.visible = true
		_muzzle_timer = 0.05


func _find_weapon_flash_marker(weapon: Node3D) -> Node3D:
	for child in weapon.find_children("*", "Node3D", true, false):
		if String(child.name).to_lower() == "flash":
			return child as Node3D
	return weapon.find_child("Muzzle", true, false) as Node3D


func _spawn_muzzle_flash(muzzle_marker: Node3D) -> void:
	if _muzzle_flash_pivot == null:
		return
	if _muzzle_flash_pivot.get_parent() != muzzle_marker:
		_attach_muzzle_flash_to_weapon()
	if _muzzle_flash != null:
		_muzzle_flash.visible = true
		_muzzle_timer = 0.05
	if _muzzle_flash_sprite != null:
		_muzzle_flash_sprite.visible = true
		_muzzle_flash_sprite.setup()
		_orient_muzzle_flash_sprite()


func _setup_weapon_sounds() -> void:
	for stream in BlasterBShotSounds:
		var player := AudioStreamPlayer3D.new()
		player.stream = stream
		player.unit_size = 8.0
		player.max_distance = 35.0
		player.volume_db = -3.0
		player.top_level = true
		if AudioServer.get_bus_index("Gameplay") >= 0:
			player.bus = "Gameplay"
		add_child(player)
		_blaster_b_sound_players.append(player)


func _play_blaster_b_shot(muzzle_marker: Node3D) -> void:
	if _blaster_b_sound_players.is_empty():
		return
	var player := _blaster_b_sound_players.pick_random() as AudioStreamPlayer3D
	player.global_position = muzzle_marker.global_position
	player.play()


func _spawn_tracer(from: Vector3, to: Vector3, color: Color) -> void:
	if from.distance_squared_to(to) < 0.01:
		return
	var tracer := EffectPool.acquire("tracer")
	tracer.setup(from, to, TRACER_SPEED, color)


func _spawn_hit_effects(
	position: Vector3,
	normal: Vector3,
	with_decal: bool,
	target: Node,
	is_enemy: bool,
	headshot: bool,
	damage: int
) -> void:
	_spawn_impact(position)
	if with_decal:
		_spawn_bullet_hole(position, normal)
	if is_enemy:
		if target != null and is_instance_valid(target):
			if target.has_method("flash_hit"):
				target.call("flash_hit")
			if target.has_method("take_damage"):
				target.call("take_damage", damage, position, team)
		_spawn_enemy_impact_sparks(position, normal)
		target_hit.emit(headshot)


func _spawn_enemy_impact_sparks(position: Vector3, normal: Vector3) -> void:
	var sparks := EffectPool.acquire("impact_sparks") as Sprite3D
	sparks.setup()
	sparks.global_position = position + normal.normalized() * 0.08


func _spawn_bullet_hole(position: Vector3, normal: Vector3) -> void:
	var hole := EffectPool.acquire("bullet_hole")
	hole.setup(position, normal)


func _spawn_impact(position: Vector3) -> void:
	var flash := EffectPool.acquire("impact_flash")
	flash.setup(position)


func _update_muzzle_flash(delta: float) -> void:
	if _muzzle_timer > 0.0:
		_muzzle_timer -= delta
		if _muzzle_timer <= 0.0 and _muzzle_flash != null:
			_muzzle_flash.visible = false
	if _muzzle_flash_sprite != null and _muzzle_flash_sprite.visible:
		_orient_muzzle_flash_sprite()
