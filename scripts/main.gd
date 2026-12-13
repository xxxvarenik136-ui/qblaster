extends Node3D
## Local game bootstrap. Later this node will also own the connection, player
## spawning and snapshot dispatch for the authoritative server.

const PerformanceOverlay = preload("res://scripts/ui/performance_overlay.gd")

@onready var _player: CharacterBody3D = $Player
@onready var _controls: Control = $HUD/MobileControls
@onready var _crosshair: Control = $HUD/Crosshair
@onready var _hotbar: Control = $HUD/WeaponHotbar
@onready var _team_select: Control = $HUD/TeamSelect
@onready var _health_bar: Control = $HUD/HealthBar
@onready var _low_health_vignette: Control = $HUD/LowHealthVignette
@onready var _death_timer: Control = $DeathOverlay/DeathTimer
@onready var _hud: CanvasLayer = $HUD
@onready var _death_camera: Camera3D = $DeathCamera
@onready var _player_camera: Camera3D = $Player/CameraPivot/Camera3D
@onready var _mannequin_manager: Node3D = $MannequinManager
@onready var _wall_gun: Node3D = $WallGun
@onready var _inventory: Node = $Player/WeaponInventory
@onready var _spawn: Marker3D = $Arena/Spawn


func _ready() -> void:
	var spawn := _spawn.global_transform
	spawn.basis = Basis(Vector3.UP, _spawn.rotation.y)
	_player.set_spawn_transform(spawn)
	_player.touch_look_sensitivity *= GameSettings.look_sensitivity
	_crosshair.length = GameSettings.crosshair_length
	_crosshair.thickness = GameSettings.crosshair_thickness
	_crosshair.gap = GameSettings.crosshair_gap
	_crosshair.base_color = GameSettings.crosshair_color
	_crosshair.queue_redraw()

	_controls.move_changed.connect(_player.set_move_input)
	_controls.look_changed.connect(_player.add_look_input)
	_controls.jump_pressed.connect(_player.request_jump)
	_controls.fire_pressed.connect(_player.start_firing)
	_controls.fire_released.connect(_player.stop_firing)
	_player.target_hit.connect(_on_target_hit)
	_player.died.connect(_on_player_died)
	_player.respawned.connect(_on_player_respawned)
	_team_select.team_selected.connect(_on_team_selected)

	_death_camera.look_at(Vector3(0.0, 0.3, -0.5), Vector3.UP)

	_hotbar.setup(_inventory)
	_health_bar.setup(_player)
	_low_health_vignette.setup(_player)
	_death_timer.setup(_player)

	var performance_overlay := PerformanceOverlay.new()
	performance_overlay.name = "PerformanceOverlay"
	_hud.add_child(performance_overlay)
	_wall_gun.setup(_player)
	_controls.ui_blockers.append(_hotbar)
	_controls.ui_blockers.append(_team_select)
	_player.set_physics_process(false)
	_player.set_selection_hidden(true)


func _on_team_selected(team: String) -> void:
	_player.set_team(team)
	_health_bar.set_team(team)
	_player.set_physics_process(true)
	_player.set_selection_hidden(false)
	_mannequin_manager.start_with_team(team)


func _on_player_died() -> void:
	_hud.visible = false
	_death_camera.make_current()


func _on_player_respawned() -> void:
	_hud.visible = true
	_player_camera.make_current()


func _on_target_hit(headshot: bool) -> void:
	if _crosshair != null:
		_crosshair.call("show_hit", headshot)


func _unhandled_input(_event: InputEvent) -> void:
	if Input.is_action_just_pressed("ui_cancel"):
		get_tree().quit()
