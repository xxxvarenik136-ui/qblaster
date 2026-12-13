extends Control
## Modal developer diagnostics menu opened from the settings panel.

signal closed
signal benchmark_requested

const MenuStyle = preload("res://scripts/ui/menu_style.gd")

var _polygon_toggle: Button
var _object_toggle: Button
var _benchmark_button: Button


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_STOP

	var dim := ColorRect.new()
	dim.color = Color(0.003, 0.009, 0.017, 0.82)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(dim)

	var panel := PanelContainer.new()
	panel.anchor_left = 0.5
	panel.anchor_right = 0.5
	panel.anchor_top = 0.5
	panel.anchor_bottom = 0.5
	panel.offset_left = -300.0
	panel.offset_right = 300.0
	panel.offset_top = -235.0
	panel.offset_bottom = 235.0
	panel.add_theme_stylebox_override(
		"panel",
		MenuStyle.style_box(Color(0.012, 0.025, 0.043, 0.99), MenuStyle.CYAN, 2, 10)
	)
	add_child(panel)

	var column := VBoxContainer.new()
	column.add_theme_constant_override("separation", 16)
	panel.add_child(column)

	var title := Label.new()
	title.text = "РЕЖИМ РАЗРАБОТЧИКА"
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	title.add_theme_font_size_override("font_size", 28)
	title.add_theme_color_override("font_color", MenuStyle.TEXT)
	column.add_child(title)

	var hint := Label.new()
	hint.text = "Диагностика отображается в HUD во время игры."
	hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	hint.add_theme_font_size_override("font_size", 15)
	hint.add_theme_color_override("font_color", MenuStyle.MUTED)
	column.add_child(hint)

	_polygon_toggle = _make_toggle_row(
		column, "Полигоны в кадре", GameSettings.dev_show_polygons
	)
	_polygon_toggle.toggled.connect(_on_polygons_toggled)
	_object_toggle = _make_toggle_row(
		column, "Объекты в кадре и на карте", GameSettings.dev_show_objects
	)
	_object_toggle.toggled.connect(_on_objects_toggled)

	var bench_hint := Label.new()
	bench_hint.text = "Бенчмарк: пролёт камеры, доп. манекены, стрельба из ПП."
	bench_hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	bench_hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	bench_hint.add_theme_font_size_override("font_size", 14)
	bench_hint.add_theme_color_override("font_color", MenuStyle.MUTED)
	column.add_child(bench_hint)

	_benchmark_button = MenuStyle.make_button(
		"▶  ЗАПУСТИТЬ БЕНЧМАРК", MenuStyle.CYAN, true, 18
	)
	_benchmark_button.custom_minimum_size = Vector2(0.0, 52.0)
	_benchmark_button.pressed.connect(_on_benchmark_pressed)
	column.add_child(_benchmark_button)

	var close_button := MenuStyle.make_button("ЗАКРЫТЬ", MenuStyle.CYAN, true, 18)
	close_button.custom_minimum_size = Vector2(0.0, 48.0)
	close_button.pressed.connect(close)
	column.add_child(close_button)


func _make_toggle_row(parent: VBoxContainer, text: String, initial: bool) -> Button:
	var row := HBoxContainer.new()
	row.custom_minimum_size = Vector2(0.0, 44.0)
	row.add_theme_constant_override("separation", 16)
	parent.add_child(row)

	var label := Label.new()
	label.text = text
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	label.add_theme_font_size_override("font_size", 17)
	label.add_theme_color_override("font_color", MenuStyle.TEXT)
	row.add_child(label)

	var toggle := MenuStyle.make_button("", MenuStyle.CYAN, false, 16)
	toggle.toggle_mode = true
	toggle.button_pressed = initial
	toggle.text = "ВКЛ" if initial else "ВЫКЛ"
	toggle.custom_minimum_size = Vector2(110.0, 38.0)
	row.add_child(toggle)
	return toggle


func _on_polygons_toggled(enabled: bool) -> void:
	_polygon_toggle.text = "ВКЛ" if enabled else "ВЫКЛ"
	GameSettings.set_dev_show_polygons(enabled)


func _on_objects_toggled(enabled: bool) -> void:
	_object_toggle.text = "ВКЛ" if enabled else "ВЫКЛ"
	GameSettings.set_dev_show_objects(enabled)


func _on_benchmark_pressed() -> void:
	_benchmark_button.disabled = true
	_benchmark_button.text = "ЗАПУСК..."
	benchmark_requested.emit()


func close() -> void:
	closed.emit()
	queue_free()
