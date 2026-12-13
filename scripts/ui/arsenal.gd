extends Node3D
## Playable arsenal gallery: shoot the eight targets and pick up the weapons
## from the pedestals.

const MenuStyle = preload("res://scripts/ui/menu_style.gd")
const UI_FONT = preload("res://assets/fonts/RussoOne-Regular.ttf")
const PerformanceOverlay = preload("res://scripts/ui/performance_overlay.gd")
const MENU_SCENE := "res://scenes/main_menu.tscn"
const DEATH_CAMERA_TARGET := Vector3(0.0, 1.4, -6.0)

@onready var _player: CharacterBody3D = $Player
@onready var _player_camera: Camera3D = $Player/CameraPivot/Camera3D
@onready var _inventory: Node = $Player/WeaponInventory
@onready var _spawn: Marker3D = $Spawn
@onready var _controls: Control = $HUD/MobileControls
@onready var _crosshair: Control = $HUD/Crosshair
@onready var _hotbar: Control = $HUD/WeaponHotbar
@onready var _health_bar: Control = $HUD/HealthBar
@onready var _low_health_vignette: Control = $HUD/LowHealthVignette
@onready var _death_timer: Control = $DeathOverlay/DeathTimer
@onready var _hud: CanvasLayer = $HUD
@onready var _death_camera: Camera3D = $DeathCamera

var _transitioning := false
var _back_button: Button


func _ready() -> void:
	var spawn := _spawn.global_transform
	spawn.basis = Basis(Vector3.UP, _spawn.rotation.y)
	_player.set_spawn_transform(spawn)
	_player.set_team("blue")
	_player.set_aim_pitch_degrees(2.0)
	var settings := get_node_or_null("/root/GameSettings")
	if settings != null:
		_player.touch_look_sensitivity *= float(settings.look_sensitivity)
		_crosshair.length = float(settings.crosshair_length)
		_crosshair.thickness = float(settings.crosshair_thickness)
		_crosshair.gap = float(settings.crosshair_gap)
		_crosshair.base_color = settings.crosshair_color
	_crosshair.queue_redraw()

	_controls.move_changed.connect(_player.set_move_input)
	_controls.look_changed.connect(_player.add_look_input)
	_controls.jump_pressed.connect(_player.request_jump)
	_controls.fire_pressed.connect(_player.start_firing)
	_controls.fire_released.connect(_player.stop_firing)
	_player.target_hit.connect(_on_target_hit)
	_player.died.connect(_on_player_died)
	_player.respawned.connect(_on_player_respawned)

	_hotbar.setup(_inventory)
	_health_bar.setup(_player)
	_low_health_vignette.setup(_player)
	_death_timer.setup(_player)

	var performance_overlay := PerformanceOverlay.new()
	performance_overlay.name = "PerformanceOverlay"
	_hud.add_child(performance_overlay)
	_controls.ui_blockers.append(_hotbar)
	_death_camera.look_at(DEATH_CAMERA_TARGET, Vector3.UP)
	_player_camera.make_current()

	_build_ui()


func _build_ui() -> void:
	var layer := CanvasLayer.new()
	layer.name = "ArsenalUI"
	layer.layer = 10
	add_child(layer)

	var root := Control.new()
	root.name = "Root"
	root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(root)

	var title := _make_label("АРСЕНАЛ", 30, Color(1.0, 0.67, 0.08))
	title.anchor_left = 0.38
	title.anchor_top = 0.022
	title.anchor_right = 0.62
	title.anchor_bottom = 0.078
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	title.add_theme_color_override("font_outline_color", Color(0.018, 0.055, 0.105))
	title.add_theme_constant_override("outline_size", 8)
	title.add_theme_color_override("font_shadow_color", Color(0.015, 0.045, 0.09, 0.9))
	title.add_theme_constant_override("shadow_offset_x", 3)
	title.add_theme_constant_override("shadow_offset_y", 4)
	root.add_child(title)

	var subtitle := _make_label("8 МИШЕНЕЙ  //  3 ПУШКИ", 12, MenuStyle.CYAN)
	subtitle.anchor_left = 0.33
	subtitle.anchor_top = 0.082
	subtitle.anchor_right = 0.67
	subtitle.anchor_bottom = 0.113
	subtitle.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	root.add_child(subtitle)

	_back_button = MenuStyle.make_button("←  НАЗАД", MenuStyle.CYAN, false, 18)
	_back_button.name = "BackButton"
	_back_button.add_theme_font_override("font", UI_FONT)
	_back_button.custom_minimum_size = Vector2(150.0, 46.0)
	_back_button.anchor_left = 0.845
	_back_button.anchor_top = 0.035
	_back_button.anchor_right = 0.965
	_back_button.anchor_bottom = 0.1
	_back_button.pressed.connect(_back_to_menu)
	root.add_child(_back_button)
	_controls.ui_blockers.append(_back_button)

	var hint := _make_label("ESC — В МЕНЮ", 11, Color(0.46, 0.62, 0.71, 0.9))
	hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	hint.anchor_left = 0.84
	hint.anchor_top = 0.108
	hint.anchor_right = 0.965
	hint.anchor_bottom = 0.136
	root.add_child(hint)


static func _make_label(text: String, font_size: int, color: Color) -> Label:
	var label := Label.new()
	label.text = text
	label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	label.add_theme_font_override("font", UI_FONT)
	label.add_theme_font_size_override("font_size", font_size)
	label.add_theme_color_override("font_color", color)
	return label


func _on_target_hit(headshot: bool) -> void:
	if _crosshair != null:
		_crosshair.call("show_hit", headshot)


func _on_player_died() -> void:
	_hud.visible = false
	_death_camera.make_current()


func _on_player_respawned() -> void:
	_hud.visible = true
	_player_camera.make_current()


func _back_to_menu() -> void:
	if _transitioning:
		return
	_transitioning = true
	get_tree().change_scene_to_file(MENU_SCENE)


func _unhandled_input(_event: InputEvent) -> void:
	if not Input.is_action_just_pressed("ui_cancel"):
		return
	_back_to_menu()
	get_viewport().set_input_as_handled()
