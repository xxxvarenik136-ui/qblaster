extends Node3D
## Local game bootstrap. Later this node will also own the connection, player
## spawning and snapshot dispatch for the authoritative server.

@onready var _player: CharacterBody3D = $Player
@onready var _controls: Control = $HUD/MobileControls
@onready var _crosshair: Control = $HUD/Crosshair
@onready var _hotbar: Control = $HUD/WeaponHotbar
@onready var _inventory: Node = $Player/WeaponInventory
@onready var _spawn: Marker3D = $Arena/Spawn


func _ready() -> void:
	var spawn := _spawn.global_transform
	spawn.basis = Basis(Vector3.UP, _spawn.rotation.y)
	_player.set_spawn_transform(spawn)

	_controls.move_changed.connect(_player.set_move_input)
	_controls.look_changed.connect(_player.add_look_input)
	_controls.jump_pressed.connect(_player.request_jump)
	_controls.fire_pressed.connect(_player.start_firing)
	_controls.fire_released.connect(_player.stop_firing)
	_player.target_hit.connect(_on_target_hit)

	_hotbar.setup(_inventory)
	_controls.ui_blockers.append(_hotbar)


func _on_target_hit(headshot: bool) -> void:
	if _crosshair != null:
		_crosshair.call("show_hit", headshot)


func _unhandled_input(_event: InputEvent) -> void:
	if Input.is_action_just_pressed("ui_cancel"):
		get_tree().quit()
