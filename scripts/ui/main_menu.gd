extends Node3D
## Main menu rendered over the real arena with an animated, armed robot.

const MenuStyle = preload("res://scripts/ui/menu_style.gd")
const SettingsPanel = preload("res://scripts/ui/settings_panel.gd")
const UI_FONT = preload("res://assets/fonts/RussoOne-Regular.ttf")
const LOGO_FONT = preload("res://LilitaOne-Regular.ttf")
const GAME_SCENE := "res://scenes/main.tscn"
const ARSENAL_SCENE := "res://scenes/arsenal.tscn"
const CAMERA_TARGET := Vector3(1.85, 1.15, 1.35)
const GOLD := Color(1.0, 0.67, 0.08)
const PALE_GOLD := Color(1.0, 0.91, 0.64)
const NAVY := Color(0.018, 0.055, 0.105)

@onready var _hero: CharacterBody3D = $Hero
@onready var _camera: Camera3D = $MenuCamera
@onready var _menu_layer: CanvasLayer = $MenuLayer

var _settings: Control
var _friends_dialog: Control
var _transitioning := false
var _main_ui: Control
var _benchmark_runner: BenchmarkRunner
var _benchmark_overlay: Control
var _benchmark_status: Label
var _benchmark_results: Control
var _benchmark_stats: VBoxContainer
var _benchmark_frames: Label
var _benchmark_running := false


func _ready() -> void:
	_remove_drones()
	_setup_hero()
	_build_main_ui()
	_main_ui = _menu_layer.get_node("MainMenuUI")
	_settings = SettingsPanel.new()
	_menu_layer.add_child(_settings)
	_settings.visible = false
	_settings.benchmark_requested.connect(_run_benchmark)
	_friends_dialog = _build_friends_dialog()
	_menu_layer.add_child(_friends_dialog)
	_friends_dialog.visible = false
	_benchmark_overlay = _build_benchmark_overlay()
	_menu_layer.add_child(_benchmark_overlay)
	_benchmark_overlay.visible = false
	_benchmark_results = _build_benchmark_results()
	_menu_layer.add_child(_benchmark_results)
	_benchmark_results.visible = false


func _remove_drones() -> void:
	# The pickups belong to the gameplay arena, but look like flying drones here.
	for pickup_path in ["Arena/WeaponPickupA", "Arena/WeaponPickupC"]:
		var pickup := get_node_or_null(pickup_path)
		if pickup != null:
			pickup.queue_free()


func _setup_hero() -> void:
	_hero.set_team("blue")
	_hero.set_selection_hidden(false)
	# Player._ready() resets yaw, so apply the showcase facing from the menu.
	_hero.rotation.y = PI
	_hero.call("set_display_pose")
	_hero.collision_layer = 0
	_hero.collision_mask = 0
	var collision := _hero.get_node_or_null("Collision") as CollisionShape3D
	if collision != null:
		collision.set_deferred("disabled", true)
	var hero_camera := _hero.find_child("Camera3D", true, false) as Camera3D
	if hero_camera != null:
		hero_camera.current = false
	_camera.make_current()
	_camera.look_at(CAMERA_TARGET, Vector3.UP)


static func _set_rect(
	control: Control, left: float, top: float, right: float, bottom: float
) -> void:
	control.anchor_left = left
	control.anchor_top = top
	control.anchor_right = right
	control.anchor_bottom = bottom


static func _make_label(text: String, font_size: int, color: Color) -> Label:
	var label := Label.new()
	label.text = text
	label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	label.add_theme_font_override("font", UI_FONT)
	label.add_theme_font_size_override("font_size", font_size)
	label.add_theme_color_override("font_color", color)
	return label


func _build_main_ui() -> void:
	var root := Control.new()
	root.name = "MainMenuUI"
	root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_menu_layer.add_child(root)

	var shade := ColorRect.new()
	shade.color = Color(0.005, 0.012, 0.022, 0.08)
	shade.mouse_filter = Control.MOUSE_FILTER_IGNORE
	shade.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	root.add_child(shade)

	var gradient := Gradient.new()
	gradient.offsets = PackedFloat32Array([0.0, 0.32, 0.64, 1.0])
	gradient.colors = PackedColorArray([
		Color(0.008, 0.022, 0.045, 0.68),
		Color(0.008, 0.022, 0.045, 0.34),
		Color(0.008, 0.022, 0.045, 0.06),
		Color(0.008, 0.022, 0.045, 0.0),
	])
	var gradient_texture := GradientTexture2D.new()
	gradient_texture.gradient = gradient
	gradient_texture.width = 1280
	gradient_texture.height = 64
	gradient_texture.fill_from = Vector2.ZERO
	gradient_texture.fill_to = Vector2.RIGHT
	var gradient_rect := TextureRect.new()
	gradient_rect.texture = gradient_texture
	gradient_rect.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	gradient_rect.stretch_mode = TextureRect.STRETCH_SCALE
	gradient_rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
	gradient_rect.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	root.add_child(gradient_rect)

	var eyebrow := _make_label("ARENA COMBAT PROTOCOL", 15, MenuStyle.CYAN)
	_set_rect(eyebrow, 0.10, 0.06, 0.43, 0.095)
	root.add_child(eyebrow)

	var logo := _make_label("QBLASTER", 82, GOLD)
	_set_rect(logo, 0.035, 0.078, 0.46, 0.225)
	logo.add_theme_font_override("font", LOGO_FONT)
	logo.add_theme_color_override("font_outline_color", NAVY)
	logo.add_theme_constant_override("outline_size", 13)
	logo.add_theme_color_override("font_shadow_color", Color(0.015, 0.045, 0.09, 0.9))
	logo.add_theme_constant_override("shadow_offset_x", 5)
	logo.add_theme_constant_override("shadow_offset_y", 7)
	root.add_child(logo)

	_build_top_bar(root)

	var play_button := _make_play_button()
	_set_rect(play_button, 0.035, 0.735, 0.275, 0.94)
	play_button.pressed.connect(_play)
	root.add_child(play_button)

	var arsenal_button := _make_nav_button("▰  АРСЕНАЛ")
	_set_rect(arsenal_button, 0.282, 0.735, 0.435, 0.795)
	arsenal_button.pressed.connect(_open_arsenal)
	root.add_child(arsenal_button)

	var settings_button := _make_nav_button("⚙  НАСТРОЙКИ")
	_set_rect(settings_button, 0.282, 0.81, 0.435, 0.87)
	settings_button.pressed.connect(func() -> void: _settings.open())
	root.add_child(settings_button)

	var friends_button := _make_nav_button("●●  ДРУЗЬЯ")
	_set_rect(friends_button, 0.282, 0.885, 0.393, 0.945)
	friends_button.pressed.connect(func() -> void: _friends_dialog.visible = true)
	root.add_child(friends_button)

	var quit_button := _make_nav_button("↪", 24)
	_set_rect(quit_button, 0.401, 0.885, 0.435, 0.945)
	quit_button.alignment = HORIZONTAL_ALIGNMENT_CENTER
	quit_button.tooltip_text = "ВЫЙТИ ИЗ ИГРЫ"
	quit_button.pressed.connect(func() -> void: get_tree().quit())
	root.add_child(quit_button)

	var footer := _make_label(
		"VERSION 2.0  //  READY TO BATTLE", 12, Color(0.52, 0.68, 0.77, 0.95)
	)
	_set_rect(footer, 0.035, 0.958, 0.42, 0.99)
	root.add_child(footer)


func _build_top_bar(root: Control) -> void:
	var panel := PanelContainer.new()
	panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_set_rect(panel, 0.65, 0.03, 0.985, 0.118)
	var panel_style := MenuStyle.style_box(
		Color(0.018, 0.065, 0.115, 0.94), Color(0.20, 0.43, 0.58, 0.95), 2, 10
	)
	panel_style.content_margin_left = 12.0
	panel_style.content_margin_right = 12.0
	panel_style.content_margin_top = 6.0
	panel_style.content_margin_bottom = 6.0
	panel.add_theme_stylebox_override("panel", panel_style)
	root.add_child(panel)

	var row := HBoxContainer.new()
	row.mouse_filter = Control.MOUSE_FILTER_IGNORE
	row.add_theme_constant_override("separation", 10)
	panel.add_child(row)

	var emblem := _make_label("⬡", 34, MenuStyle.CYAN)
	emblem.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	row.add_child(emblem)

	var unit_box := VBoxContainer.new()
	unit_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	unit_box.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	unit_box.add_theme_constant_override("separation", 3)
	row.add_child(unit_box)
	var unit_label := _make_label("[LV. 08] BLUE UNIT", 14, MenuStyle.TEXT)
	unit_box.add_child(unit_label)

	var xp_bar := ProgressBar.new()
	xp_bar.mouse_filter = Control.MOUSE_FILTER_IGNORE
	xp_bar.custom_minimum_size = Vector2(140.0, 6.0)
	xp_bar.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	xp_bar.max_value = 100.0
	xp_bar.value = 72.0
	xp_bar.show_percentage = false
	var xp_track := StyleBoxFlat.new()
	xp_track.bg_color = Color(0.015, 0.04, 0.075)
	xp_track.set_corner_radius_all(3)
	var xp_fill := StyleBoxFlat.new()
	xp_fill.bg_color = MenuStyle.CYAN
	xp_fill.set_corner_radius_all(3)
	xp_bar.add_theme_stylebox_override("background", xp_track)
	xp_bar.add_theme_stylebox_override("fill", xp_fill)
	unit_box.add_child(xp_bar)

	var coins := _make_label("⚙  0", 19, GOLD)
	coins.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	row.add_child(coins)
	var energy := _make_label("ϟ  0", 23, MenuStyle.CYAN)
	energy.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	row.add_child(energy)


func _make_play_button() -> Button:
	var button := Button.new()
	button.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	button.add_theme_stylebox_override(
		"normal", _play_style(Color(0.96, 0.43, 0.055), Color(1.0, 0.82, 0.30))
	)
	button.add_theme_stylebox_override(
		"hover", _play_style(Color(1.0, 0.55, 0.09), Color(1.0, 0.94, 0.55))
	)
	button.add_theme_stylebox_override(
		"pressed", _play_style(Color(0.82, 0.31, 0.035), Color(1.0, 0.74, 0.20))
	)
	button.add_theme_stylebox_override(
		"focus", MenuStyle.style_box(Color(0, 0, 0, 0), PALE_GOLD, 2, 14)
	)

	var content := HBoxContainer.new()
	content.mouse_filter = Control.MOUSE_FILTER_IGNORE
	content.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	content.offset_left = 16.0
	content.offset_right = -12.0
	content.offset_top = 8.0
	content.offset_bottom = -10.0
	content.alignment = BoxContainer.ALIGNMENT_CENTER
	content.add_theme_constant_override("separation", 10)
	button.add_child(content)

	var triangle := _make_label("▶", 46, Color(1.0, 0.97, 0.83))
	triangle.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	triangle.add_theme_color_override("font_shadow_color", Color(0.35, 0.15, 0.02, 0.65))
	triangle.add_theme_constant_override("shadow_offset_y", 3)
	content.add_child(triangle)

	var labels := VBoxContainer.new()
	labels.mouse_filter = Control.MOUSE_FILTER_IGNORE
	labels.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	labels.alignment = BoxContainer.ALIGNMENT_CENTER
	labels.add_theme_constant_override("separation", 2)
	content.add_child(labels)
	var title := _make_label("ИГРАТЬ", 34, Color(1.0, 0.96, 0.80))
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	title.add_theme_color_override("font_shadow_color", Color(0.35, 0.15, 0.02, 0.7))
	title.add_theme_constant_override("shadow_offset_y", 3)
	labels.add_child(title)
	var mode := _make_label("DEATHMATCH  ›", 15, PALE_GOLD)
	mode.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	labels.add_child(mode)
	return button


func _play_style(background: Color, border: Color) -> StyleBoxFlat:
	var style := MenuStyle.style_box(background, border, 3, 14)
	style.border_width_bottom = 7
	style.shadow_color = Color(0.01, 0.025, 0.045, 0.7)
	style.shadow_size = 9
	style.shadow_offset = Vector2(0.0, 5.0)
	return style


func _make_nav_button(text: String, font_size: int = 17) -> Button:
	var button := MenuStyle.make_button(text, MenuStyle.CYAN, false, font_size)
	button.add_theme_font_override("font", UI_FONT)
	button.custom_minimum_size.y = 38.0
	button.alignment = HORIZONTAL_ALIGNMENT_LEFT
	var normal := MenuStyle.style_box(
		Color(0.018, 0.065, 0.115, 0.94), Color(0.22, 0.48, 0.62, 0.95), 1, 7
	)
	var hover := MenuStyle.style_box(
		Color(0.035, 0.13, 0.20, 0.98), MenuStyle.CYAN, 2, 7
	)
	var pressed := MenuStyle.style_box(
		Color(0.025, 0.09, 0.15, 1.0), MenuStyle.CYAN, 2, 7
	)
	for style in [normal, hover, pressed]:
		style.content_margin_left = 12.0
		style.content_margin_right = 10.0
		style.content_margin_top = 4.0
		style.content_margin_bottom = 4.0
	button.add_theme_stylebox_override("normal", normal)
	button.add_theme_stylebox_override("hover", hover)
	button.add_theme_stylebox_override("pressed", pressed)
	return button


func _build_friends_dialog() -> Control:
	var overlay := Control.new()
	overlay.name = "FriendsDialog"
	overlay.mouse_filter = Control.MOUSE_FILTER_STOP
	overlay.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)

	var dim := ColorRect.new()
	dim.color = Color(0.003, 0.009, 0.017, 0.78)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	overlay.add_child(dim)

	var panel := PanelContainer.new()
	panel.anchor_left = 0.5
	panel.anchor_right = 0.5
	panel.anchor_top = 0.5
	panel.anchor_bottom = 0.5
	panel.offset_left = -260.0
	panel.offset_right = 260.0
	panel.offset_top = -145.0
	panel.offset_bottom = 145.0
	panel.add_theme_stylebox_override(
		"panel",
		MenuStyle.style_box(Color(0.012, 0.025, 0.043, 0.99), MenuStyle.CYAN, 2, 10)
	)
	overlay.add_child(panel)

	var column := VBoxContainer.new()
	column.alignment = BoxContainer.ALIGNMENT_CENTER
	column.add_theme_constant_override("separation", 18)
	panel.add_child(column)
	var title := _make_label("ДРУЗЬЯ", 34, MenuStyle.TEXT)
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	column.add_child(title)
	var message := _make_label(
		"Список друзей появится в следующем обновлении.", 18, MenuStyle.MUTED
	)
	message.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	message.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(message)
	var close_button := MenuStyle.make_button("НАЗАД", MenuStyle.CYAN, true, 18)
	close_button.pressed.connect(func() -> void: overlay.visible = false)
	column.add_child(close_button)
	return overlay


func _build_benchmark_overlay() -> Control:
	var overlay := Control.new()
	overlay.name = "BenchmarkOverlay"
	overlay.mouse_filter = Control.MOUSE_FILTER_STOP
	overlay.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)

	var dim := ColorRect.new()
	dim.color = Color(0.003, 0.009, 0.017, 0.86)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	overlay.add_child(dim)

	var panel := PanelContainer.new()
	panel.anchor_left = 0.5
	panel.anchor_right = 0.5
	panel.anchor_top = 0.5
	panel.anchor_bottom = 0.5
	panel.offset_left = -320.0
	panel.offset_right = 320.0
	panel.offset_top = -140.0
	panel.offset_bottom = 140.0
	panel.add_theme_stylebox_override(
		"panel",
		MenuStyle.style_box(Color(0.012, 0.025, 0.043, 0.99), MenuStyle.CYAN, 2, 10)
	)
	overlay.add_child(panel)

	var column := VBoxContainer.new()
	column.alignment = BoxContainer.ALIGNMENT_CENTER
	column.add_theme_constant_override("separation", 16)
	panel.add_child(column)

	var title := _make_label("БЕНЧМАРК", 36, GOLD)
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	title.add_theme_color_override("font_outline_color", NAVY)
	title.add_theme_constant_override("outline_size", 6)
	column.add_child(title)

	var subtitle := _make_label(
		"ПРОЛЁТ КАМЕРЫ · 12 СЕК · СТРЕЛЬБА ИЗ ПП", 15, MenuStyle.CYAN
	)
	subtitle.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	column.add_child(subtitle)

	_benchmark_status = _make_label("ПРОГРЕВ СЦЕНЫ...", 24, MenuStyle.TEXT)
	_benchmark_status.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	column.add_child(_benchmark_status)

	var hint := _make_label("Не закрывайте окно игры.", 14, MenuStyle.MUTED)
	hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	column.add_child(hint)
	return overlay


func _build_benchmark_results() -> Control:
	var overlay := Control.new()
	overlay.name = "BenchmarkResults"
	overlay.mouse_filter = Control.MOUSE_FILTER_STOP
	overlay.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)

	var dim := ColorRect.new()
	dim.color = Color(0.003, 0.009, 0.017, 0.82)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	overlay.add_child(dim)

	var panel := PanelContainer.new()
	panel.anchor_left = 0.5
	panel.anchor_right = 0.5
	panel.anchor_top = 0.5
	panel.anchor_bottom = 0.5
	panel.offset_left = -340.0
	panel.offset_right = 340.0
	panel.offset_top = -300.0
	panel.offset_bottom = 300.0
	panel.add_theme_stylebox_override(
		"panel",
		MenuStyle.style_box(Color(0.012, 0.025, 0.043, 0.99), GOLD, 2, 12)
	)
	overlay.add_child(panel)

	var column := VBoxContainer.new()
	column.alignment = BoxContainer.ALIGNMENT_CENTER
	column.add_theme_constant_override("separation", 14)
	panel.add_child(column)

	var title := _make_label("РЕЗУЛЬТАТЫ БЕНЧМАРКА", 32, GOLD)
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	title.add_theme_color_override("font_outline_color", NAVY)
	title.add_theme_constant_override("outline_size", 6)
	column.add_child(title)

	var subtitle := _make_label(
		"ARENA FLIGHT · ДОП. МАНЕКЕНЫ · НЕПРЕРЫВНЫЙ ОГОНЬ", 14, MenuStyle.CYAN
	)
	subtitle.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	column.add_child(subtitle)

	_benchmark_stats = VBoxContainer.new()
	_benchmark_stats.add_theme_constant_override("separation", 10)
	column.add_child(_benchmark_stats)

	_benchmark_frames = _make_label("", 15, MenuStyle.MUTED)
	_benchmark_frames.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	column.add_child(_benchmark_frames)

	var close_button := MenuStyle.make_button("ЗАКРЫТЬ", MenuStyle.CYAN, true, 19)
	close_button.custom_minimum_size = Vector2(0.0, 54.0)
	close_button.pressed.connect(func() -> void: overlay.visible = false)
	column.add_child(close_button)
	return overlay


func _make_stat_row(title: String, accent: Color) -> Label:
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 14)
	_benchmark_stats.add_child(row)

	var name_label := _make_label(title, 18, MenuStyle.MUTED)
	name_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	name_label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	row.add_child(name_label)

	var value := _make_label("--", 34, accent)
	value.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	value.add_theme_color_override("font_outline_color", NAVY)
	value.add_theme_constant_override("outline_size", 6)
	row.add_child(value)
	return value


func _show_benchmark_results(results: Dictionary) -> void:
	# Rebuild the stat rows so the plate always shows exactly four values.
	for child in _benchmark_stats.get_children():
		child.free()

	if results.is_empty():
		var failed := _make_label("БЕНЧМАРК НЕ ЗАПУСТИЛСЯ", 26, MenuStyle.DANGER)
		failed.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		_benchmark_stats.add_child(failed)
		_benchmark_frames.text = ""
	else:
		_make_stat_row("МАКС FPS", GOLD).text = "%.1f" % results["fps_max"]
		_make_stat_row("МИН FPS", MenuStyle.DANGER).text = "%.1f" % results["fps_min"]
		_make_stat_row("СРЕДНИЙ FPS", MenuStyle.CYAN).text = "%.1f" % results["fps_avg"]
		_make_stat_row(
			"0.1% LOW FPS", Color(1.0, 0.82, 0.35)
		).text = "%.1f" % results["fps_low"]
		_benchmark_frames.text = "КАДРОВ: %d   ·   ДЛИТЕЛЬНОСТЬ: %d СЕК   ·   FPS-ЛИМИТ: %s" % [
			int(results["frames"]),
			int(results["seconds"]),
			"ВЫКЛ" if int(GameSettings.get("fps_limit")) == 0 else str(GameSettings.get("fps_limit")),
		]

	_benchmark_results.visible = true


func _run_benchmark() -> void:
	if _benchmark_running:
		return
	_benchmark_running = true
	_benchmark_results.visible = false
	_main_ui.visible = false
	_friends_dialog.visible = false
	_settings.visible = false
	_benchmark_overlay.visible = true
	_benchmark_status.text = "ПРОГРЕВ СЦЕНЫ..."

	_benchmark_runner = BenchmarkRunner.new()
	_menu_layer.add_child(_benchmark_runner)
	_benchmark_runner.start()
	var results: Dictionary = await _benchmark_runner.finished

	_benchmark_runner.queue_free()
	_benchmark_runner = null
	_benchmark_overlay.visible = false
	_benchmark_running = false
	_camera.make_current()
	_main_ui.visible = true
	_show_benchmark_results(results)


func _process(_delta: float) -> void:
	if not _benchmark_running or _benchmark_runner == null:
		return
	if _benchmark_runner.elapsed <= 0.0:
		_benchmark_status.text = "ПРОГРЕВ СЦЕНЫ..."
	else:
		_benchmark_status.text = "FPS: %d      %.1f / %.0f СЕК" % [
			int(_benchmark_runner.live_fps),
			_benchmark_runner.elapsed,
			BenchmarkRunner.DURATION_SECONDS,
		]


func _play() -> void:
	if _transitioning:
		return
	_transitioning = true
	get_tree().change_scene_to_file(GAME_SCENE)


func _open_arsenal() -> void:
	if _transitioning:
		return
	_transitioning = true
	get_tree().change_scene_to_file(ARSENAL_SCENE)


func _unhandled_input(_event: InputEvent) -> void:
	if not Input.is_action_just_pressed("ui_cancel"):
		return
	if _settings != null and _settings.visible:
		_settings.call("handle_back")
	elif _friends_dialog != null and _friends_dialog.visible:
		_friends_dialog.visible = false
	else:
		return
	get_viewport().set_input_as_handled()
