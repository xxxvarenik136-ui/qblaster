extends Control
## Four-tab settings dialog shown over the live main-menu scene.

signal benchmark_requested

const MenuStyle = preload("res://scripts/ui/menu_style.gd")
const Crosshair = preload("res://scripts/ui/crosshair.gd")
const LayoutEditor = preload("res://scripts/ui/control_layout_editor.gd")
const DeveloperPanel = preload("res://scripts/ui/developer_panel.gd")

var _pages: Array[Control] = []
var _tab_buttons: Array[Button] = []
var _tab_group := ButtonGroup.new()
var _layout_editor: Control
var _developer_panel: Control

var _sensitivity_value: Label
var _length_value: Label
var _thickness_value: Label
var _gap_value: Label
var _length_slider: HSlider
var _thickness_slider: HSlider
var _gap_slider: HSlider
var _crosshair_preview: Control
var _color_picker: ColorPickerButton
var _quality_options: OptionButton
var _quality_scale: Label
var _fps_limit_group := ButtonGroup.new()
var _fps_limit_buttons: Array[Button] = []
var _shadow_group := ButtonGroup.new()
var _shadow_buttons: Array[Button] = []
var _aa_group := ButtonGroup.new()
var _aa_buttons: Array[Button] = []
var _master_volume_value: Label
var _fps_value: Label
var _fps_toggle: Button
var _fps_timer := 0.0


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_STOP

	var dim := ColorRect.new()
	dim.color = Color(0.003, 0.009, 0.017, 0.76)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(dim)

	var panel := PanelContainer.new()
	panel.anchor_left = 0.035
	panel.anchor_right = 0.965
	panel.anchor_top = 0.045
	panel.anchor_bottom = 0.955
	panel.add_theme_stylebox_override(
		"panel",
		MenuStyle.style_box(Color(0.012, 0.025, 0.043, 0.98), Color(0.18, 0.43, 0.54, 0.95), 2, 10)
	)
	add_child(panel)

	var content := VBoxContainer.new()
	content.add_theme_constant_override("separation", 14)
	panel.add_child(content)

	var header := HBoxContainer.new()
	header.custom_minimum_size = Vector2(0.0, 46.0)
	content.add_child(header)
	var title := Label.new()
	title.text = "НАСТРОЙКИ"
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	title.add_theme_font_size_override("font_size", 34)
	title.add_theme_color_override("font_color", MenuStyle.TEXT)
	header.add_child(title)
	var close_button := MenuStyle.make_button("ЗАКРЫТЬ", MenuStyle.MUTED, false, 16)
	close_button.custom_minimum_size = Vector2(132.0, 44.0)
	close_button.pressed.connect(close)
	header.add_child(close_button)

	var tabs := HBoxContainer.new()
	tabs.custom_minimum_size = Vector2(0.0, 50.0)
	tabs.add_theme_constant_override("separation", 8)
	content.add_child(tabs)
	var tab_names := ["ЗВУК", "ИГРА", "ГРАФИКА", "СЕТЕВОЙ РЕЖИМ"]
	for index in tab_names.size():
		var tab := MenuStyle.make_button(tab_names[index], MenuStyle.CYAN, false, 17)
		tab.toggle_mode = true
		tab.button_group = _tab_group
		tab.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		tab.pressed.connect(_select_tab.bind(index))
		tabs.add_child(tab)
		_tab_buttons.append(tab)

	var page_host := PanelContainer.new()
	page_host.size_flags_vertical = Control.SIZE_EXPAND_FILL
	page_host.add_theme_stylebox_override(
		"panel",
		MenuStyle.style_box(Color(0.006, 0.016, 0.028, 0.72), Color(0.08, 0.19, 0.26, 0.85), 1, 5)
	)
	content.add_child(page_host)

	_pages.append(_make_sound_page(page_host))
	_pages.append(_make_game_page(page_host))
	_pages.append(_make_graphics_page(page_host))
	_pages.append(_make_empty_page(page_host))
	_select_tab(0)
	set_process(false)


func open() -> void:
	visible = true
	_select_tab(1)
	_update_fps_label()
	set_process(true)


func close() -> void:
	if is_instance_valid(_layout_editor) or is_instance_valid(_developer_panel):
		return
	visible = false
	set_process(false)


func _process(delta: float) -> void:
	if not visible or _fps_value == null:
		return
	_fps_timer -= delta
	if _fps_timer <= 0.0:
		_update_fps_label()


func _update_fps_label() -> void:
	_fps_timer = 0.25
	if _fps_value != null:
		_fps_value.text = "%d FPS" % Engine.get_frames_per_second()


func handle_back() -> void:
	if is_instance_valid(_layout_editor):
		_layout_editor.call("_cancel")
	elif is_instance_valid(_developer_panel):
		_developer_panel.call("close")
	else:
		close()


func _select_tab(index: int) -> void:
	for page_index in _pages.size():
		_pages[page_index].visible = page_index == index
	for button_index in _tab_buttons.size():
		_tab_buttons[button_index].button_pressed = button_index == index


func _make_empty_page(parent: Control) -> Control:
	var page := Control.new()
	page.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(page)
	return page


func _make_page_content(parent: Control) -> VBoxContainer:
	var page := MarginContainer.new()
	page.add_theme_constant_override("margin_left", 22)
	page.add_theme_constant_override("margin_right", 22)
	page.add_theme_constant_override("margin_top", 18)
	page.add_theme_constant_override("margin_bottom", 18)
	parent.add_child(page)

	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	page.add_child(scroll)

	var column := VBoxContainer.new()
	column.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	column.add_theme_constant_override("separation", 10)
	scroll.add_child(column)
	return column


func _make_sound_page(parent: Control) -> Control:
	var column := _make_page_content(parent)
	column.add_child(_section_title("ЗВУК"))
	var volume := _make_slider_row(
		column, "Общая громкость", 0.0, 1.0, 0.01, GameSettings.master_volume
	)
	_master_volume_value = volume["value"]
	_master_volume_value.text = "%d%%" % roundi(GameSettings.master_volume * 100.0)
	var slider: HSlider = volume["slider"]
	slider.value_changed.connect(_on_master_volume_changed)

	var description := Label.new()
	description.text = (
		"Громкость применяется ко всем звукам игры и сохраняется в настройках."
	)
	description.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	description.add_theme_font_size_override("font_size", 16)
	description.add_theme_color_override("font_color", MenuStyle.MUTED)
	column.add_child(description)
	return column.get_parent().get_parent() as Control


func _make_game_page(parent: Control) -> Control:
	var column := _make_page_content(parent)
	column.add_child(_section_title("УПРАВЛЕНИЕ И ПРИЦЕЛ"))
	_make_fps_row(column)

	var developer_button := MenuStyle.make_button(
		"РЕЖИМ РАЗРАБОТЧИКА", MenuStyle.MUTED, false, 17
	)
	developer_button.pressed.connect(_open_developer_panel)
	column.add_child(developer_button)

	var sensitivity := _make_slider_row(
		column, "Чувствительность обзора", 0.25, 2.5, 0.05, GameSettings.look_sensitivity
	)
	_sensitivity_value = sensitivity["value"]
	_sensitivity_value.text = "%d%%" % roundi(GameSettings.look_sensitivity * 100.0)
	var sensitivity_slider: HSlider = sensitivity["slider"]
	sensitivity_slider.value_changed.connect(_on_sensitivity_changed)

	_length_slider = _add_crosshair_slider(
		column, "Длина прицела", 3.0, 24.0, 1.0, GameSettings.crosshair_length
	)
	_length_value = _length_slider.get_meta("value_label")
	_length_value.text = "%d px" % roundi(GameSettings.crosshair_length)
	_length_slider.value_changed.connect(_on_crosshair_slider_changed)

	_thickness_slider = _add_crosshair_slider(
		column, "Толщина прицела", 1.0, 8.0, 0.5, GameSettings.crosshair_thickness
	)
	_thickness_value = _thickness_slider.get_meta("value_label")
	_thickness_value.text = "%.1f px" % GameSettings.crosshair_thickness
	_thickness_slider.value_changed.connect(_on_crosshair_slider_changed)

	_gap_slider = _add_crosshair_slider(
		column, "Зазор прицела", 0.0, 24.0, 1.0, GameSettings.crosshair_gap
	)
	_gap_value = _gap_slider.get_meta("value_label")
	_gap_value.text = "%d px" % roundi(GameSettings.crosshair_gap)
	_gap_slider.value_changed.connect(_on_crosshair_slider_changed)

	var color_row := HBoxContainer.new()
	color_row.custom_minimum_size = Vector2(0.0, 42.0)
	color_row.add_theme_constant_override("separation", 16)
	column.add_child(color_row)
	color_row.add_child(_row_label("Цвет прицела"))
	var color_spacer := Control.new()
	color_spacer.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	color_row.add_child(color_spacer)
	_color_picker = ColorPickerButton.new()
	_color_picker.text = "ИЗМЕНИТЬ"
	_color_picker.color = GameSettings.crosshair_color
	_color_picker.edit_alpha = false
	_color_picker.custom_minimum_size = Vector2(180.0, 40.0)
	_color_picker.add_theme_font_size_override("font_size", 16)
	_color_picker.color_changed.connect(_on_crosshair_color_changed)
	color_row.add_child(_color_picker)

	var preview_panel := PanelContainer.new()
	preview_panel.custom_minimum_size = Vector2(0.0, 108.0)
	preview_panel.add_theme_stylebox_override(
		"panel",
		MenuStyle.style_box(Color(0.015, 0.035, 0.052, 1.0), Color(0.11, 0.27, 0.35, 1.0), 1, 4)
	)
	column.add_child(preview_panel)
	var preview_column := VBoxContainer.new()
	preview_column.add_theme_constant_override("separation", 0)
	preview_panel.add_child(preview_column)
	var preview_title := Label.new()
	preview_title.text = "ПРЕДПРОСМОТР"
	preview_title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	preview_title.add_theme_font_size_override("font_size", 13)
	preview_title.add_theme_color_override("font_color", MenuStyle.MUTED)
	preview_column.add_child(preview_title)
	_crosshair_preview = Crosshair.new()
	_crosshair_preview.custom_minimum_size = Vector2(0.0, 64.0)
	_crosshair_preview.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_crosshair_preview.length = GameSettings.crosshair_length
	_crosshair_preview.thickness = GameSettings.crosshair_thickness
	_crosshair_preview.gap = GameSettings.crosshair_gap
	_crosshair_preview.base_color = GameSettings.crosshair_color
	preview_column.add_child(_crosshair_preview)

	var layout_description := Label.new()
	layout_description.text = "Настрой отдельно положение джойстика и кнопок JUMP / FIRE."
	layout_description.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	layout_description.add_theme_font_size_override("font_size", 15)
	layout_description.add_theme_color_override("font_color", MenuStyle.MUTED)
	column.add_child(layout_description)
	var layout_button := MenuStyle.make_button("ПЕРЕМЕСТИТЬ КНОПКИ УПРАВЛЕНИЯ", MenuStyle.CYAN, false, 17)
	layout_button.pressed.connect(_open_layout_editor)
	column.add_child(layout_button)
	return column.get_parent().get_parent() as Control


func _make_graphics_page(parent: Control) -> Control:
	var column := _make_page_content(parent)
	column.add_child(_section_title("ОГРАНИЧЕНИЕ FPS"))
	var fps_row := HBoxContainer.new()
	fps_row.custom_minimum_size = Vector2(0.0, 44.0)
	fps_row.add_theme_constant_override("separation", 8)
	column.add_child(fps_row)
	var options := [[30, "30 FPS"], [60, "60 FPS"], [90, "90 FPS"], [0, "БЕЗ ОГРАНИЧЕНИЙ"]]
	for option in options:
		var value: int = option[0]
		var button := MenuStyle.make_button(option[1], MenuStyle.CYAN, false, 16)
		button.toggle_mode = true
		button.button_group = _fps_limit_group
		button.button_pressed = GameSettings.fps_limit == value
		button.custom_minimum_size.y = 44.0
		button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		button.pressed.connect(_on_fps_limit_pressed.bind(value))
		fps_row.add_child(button)
		_fps_limit_buttons.append(button)
	var fps_hint := Label.new()
	fps_hint.text = "По умолчанию ограничение выключено; VSync отключён для точного лимита."
	fps_hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	fps_hint.add_theme_font_size_override("font_size", 15)
	fps_hint.add_theme_color_override("font_color", MenuStyle.MUTED)
	column.add_child(fps_hint)

	column.add_child(_section_title("ТЕНИ"))
	_make_choice_row(
		column,
		[0, 1, 2, 3],
		["ВЫКЛ", "НИЗКИЕ", "СРЕДНИЕ", "МАКС"],
		_shadow_group,
		_shadow_buttons,
		GameSettings.shadow_quality,
		_on_shadow_selected
	)
	column.add_child(_section_title("СГЛАЖИВАНИЕ"))
	_make_choice_row(
		column,
		[0, 1, 2, 3],
		["ВЫКЛ", "FXAA", "MSAA 2x", "MSAA 4x"],
		_aa_group,
		_aa_buttons,
		GameSettings.antialiasing,
		_on_aa_selected
	)

	column.add_child(_section_title("ПРЕСЕТЫ"))
	var preset_row := HBoxContainer.new()
	preset_row.custom_minimum_size = Vector2(0.0, 44.0)
	preset_row.add_theme_constant_override("separation", 8)
	column.add_child(preset_row)
	var preset_names := ["МИН", "СРЕДНИЕ", "МАКС"]
	for index in preset_names.size():
		var button := MenuStyle.make_button(preset_names[index], MenuStyle.CYAN, false, 16)
		button.custom_minimum_size.y = 42.0
		button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		button.pressed.connect(_on_graphics_preset.bind(index))
		preset_row.add_child(button)

	column.add_child(_section_title("РАЗРЕШЕНИЕ 3D-СЦЕНЫ"))

	var quality_row := HBoxContainer.new()
	quality_row.custom_minimum_size = Vector2(0.0, 48.0)
	quality_row.add_theme_constant_override("separation", 16)
	column.add_child(quality_row)
	quality_row.add_child(_row_label("Качество разрешения"))
	_quality_options = OptionButton.new()
	_quality_options.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_quality_options.custom_minimum_size = Vector2(0.0, 44.0)
	_quality_options.add_theme_font_size_override("font_size", 18)
	for quality_name in GameSettings.QUALITY_NAMES:
		_quality_options.add_item(quality_name)
	_quality_options.selected = GameSettings.graphics_quality
	_quality_options.item_selected.connect(_on_quality_selected)
	quality_row.add_child(_quality_options)

	_quality_scale = Label.new()
	_quality_scale.add_theme_font_size_override("font_size", 20)
	_quality_scale.add_theme_color_override("font_color", MenuStyle.CYAN)
	column.add_child(_quality_scale)
	_update_quality_scale()

	var device := Label.new()
	device.text = "Устройство: " + GameSettings.get_device_description()
	device.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	device.add_theme_font_size_override("font_size", 16)
	device.add_theme_color_override("font_color", MenuStyle.TEXT)
	column.add_child(device)

	var recommended := Label.new()
	recommended.text = (
		"Автовыбор для этого устройства: "
		+ GameSettings.get_quality_name(GameSettings.detect_recommended_quality())
	)
	recommended.add_theme_font_size_override("font_size", 16)
	recommended.add_theme_color_override("font_color", MenuStyle.MUTED)
	column.add_child(recommended)

	var explanation := Label.new()
	explanation.text = (
		"Низкое разрешение снижает нагрузку на устройство, максимальное сохраняет "
		+ "полную чёткость. При первом запуске качество выбирается по возможностям устройства."
	)
	explanation.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	explanation.custom_minimum_size = Vector2(0.0, 74.0)
	explanation.add_theme_font_size_override("font_size", 16)
	explanation.add_theme_color_override("font_color", MenuStyle.MUTED)
	column.add_child(explanation)

	var auto_button := MenuStyle.make_button("ВЫБРАТЬ АВТОМАТИЧЕСКИ", MenuStyle.CYAN, false, 17)
	auto_button.pressed.connect(_on_auto_quality)
	column.add_child(auto_button)
	return column.get_parent().get_parent() as Control


func _section_title(text: String) -> Label:
	var label := Label.new()
	label.text = text
	label.add_theme_font_size_override("font_size", 20)
	label.add_theme_color_override("font_color", MenuStyle.TEXT)
	return label


func _row_label(text: String) -> Label:
	var label := Label.new()
	label.text = text
	label.custom_minimum_size = Vector2(245.0, 0.0)
	label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	label.add_theme_font_size_override("font_size", 17)
	label.add_theme_color_override("font_color", MenuStyle.TEXT)
	return label


func _make_slider_row(
	parent: VBoxContainer,
	text: String,
	minimum: float,
	maximum: float,
	step: float,
	initial: float
) -> Dictionary:
	var row := HBoxContainer.new()
	row.custom_minimum_size = Vector2(0.0, 42.0)
	row.add_theme_constant_override("separation", 16)
	parent.add_child(row)
	row.add_child(_row_label(text))
	var slider := HSlider.new()
	slider.min_value = minimum
	slider.max_value = maximum
	slider.step = step
	slider.value = initial
	slider.custom_minimum_size = Vector2(180.0, 32.0)
	slider.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	slider.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	row.add_child(slider)
	var value := Label.new()
	value.custom_minimum_size = Vector2(82.0, 0.0)
	value.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	value.add_theme_font_size_override("font_size", 17)
	value.add_theme_color_override("font_color", MenuStyle.CYAN)
	row.add_child(value)
	return {"slider": slider, "value": value}


func _add_crosshair_slider(
	parent: VBoxContainer,
	text: String,
	minimum: float,
	maximum: float,
	step: float,
	initial: float
) -> HSlider:
	var row := _make_slider_row(parent, text, minimum, maximum, step, initial)
	var slider: HSlider = row["slider"]
	slider.set_meta("value_label", row["value"])
	return slider


func _make_fps_row(parent: VBoxContainer) -> void:
	var row := HBoxContainer.new()
	row.custom_minimum_size = Vector2(0.0, 42.0)
	row.add_theme_constant_override("separation", 16)
	parent.add_child(row)
	row.add_child(_row_label("Счётчик FPS"))

	_fps_value = Label.new()
	_fps_value.text = "%d FPS" % Engine.get_frames_per_second()
	_fps_value.custom_minimum_size = Vector2(90.0, 0.0)
	_fps_value.add_theme_font_size_override("font_size", 18)
	_fps_value.add_theme_color_override("font_color", MenuStyle.CYAN)
	row.add_child(_fps_value)

	var spacer := Control.new()
	spacer.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(spacer)

	_fps_toggle = MenuStyle.make_button("", MenuStyle.CYAN, false, 16)
	_fps_toggle.toggle_mode = true
	_fps_toggle.button_pressed = GameSettings.show_fps
	_fps_toggle.text = "ВКЛ" if GameSettings.show_fps else "ВЫКЛ"
	_fps_toggle.custom_minimum_size = Vector2(110.0, 38.0)
	_fps_toggle.toggled.connect(_on_fps_toggled)
	row.add_child(_fps_toggle)


func _on_fps_toggled(enabled: bool) -> void:
	_fps_toggle.text = "ВКЛ" if enabled else "ВЫКЛ"
	GameSettings.set_show_fps(enabled)


func _on_master_volume_changed(value: float) -> void:
	_master_volume_value.text = "%d%%" % roundi(value * 100.0)
	GameSettings.set_master_volume(value)


func _on_sensitivity_changed(value: float) -> void:
	_sensitivity_value.text = "%d%%" % roundi(value * 100.0)
	GameSettings.set_look_sensitivity(value)


func _on_crosshair_slider_changed(_value: float) -> void:
	_apply_crosshair()


func _on_crosshair_color_changed(_color: Color) -> void:
	_apply_crosshair()


func _apply_crosshair() -> void:
	GameSettings.set_crosshair(
		_length_slider.value,
		_thickness_slider.value,
		_color_picker.color,
		_gap_slider.value
	)
	_length_value.text = "%d px" % roundi(_length_slider.value)
	_thickness_value.text = "%.1f px" % _thickness_slider.value
	_gap_value.text = "%d px" % roundi(_gap_slider.value)
	_crosshair_preview.length = GameSettings.crosshair_length
	_crosshair_preview.thickness = GameSettings.crosshair_thickness
	_crosshair_preview.gap = GameSettings.crosshair_gap
	_crosshair_preview.base_color = GameSettings.crosshair_color
	_crosshair_preview.queue_redraw()


func _make_choice_row(
	parent: VBoxContainer,
	values: Array,
	labels: Array,
	group: ButtonGroup,
	buttons: Array[Button],
	selected: int,
	callback: Callable
) -> void:
	var row := HBoxContainer.new()
	row.custom_minimum_size = Vector2(0.0, 44.0)
	row.add_theme_constant_override("separation", 8)
	parent.add_child(row)
	for index in values.size():
		var button := MenuStyle.make_button(labels[index], MenuStyle.CYAN, false, 15)
		button.toggle_mode = true
		button.button_group = group
		button.button_pressed = selected == values[index]
		button.custom_minimum_size.y = 42.0
		button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		button.pressed.connect(callback.bind(values[index]))
		row.add_child(button)
		buttons.append(button)


func _on_shadow_selected(value: int) -> void:
	GameSettings.set_shadow_quality(value)


func _on_aa_selected(value: int) -> void:
	GameSettings.set_antialiasing(value)


func _on_graphics_preset(index: int) -> void:
	GameSettings.set_graphics_preset(index)


func _on_fps_limit_pressed(value: int) -> void:
	GameSettings.set_fps_limit(value)


func _on_quality_selected(index: int) -> void:
	GameSettings.set_graphics_quality(index)
	_update_quality_scale()


func _on_auto_quality() -> void:
	var recommended := GameSettings.detect_recommended_quality()
	_quality_options.selected = recommended
	GameSettings.set_graphics_quality(recommended)
	_update_quality_scale()


func _update_quality_scale() -> void:
	if _quality_scale == null:
		return
	var scale_percent := roundi(GameSettings.get_render_scale() * 100.0)
	var render_size := GameSettings.get_render_size()
	_quality_scale.text = "Масштаб рендера: %d%%   ·   3D: %d×%d" % [
		scale_percent, render_size.x, render_size.y
	]


func _open_layout_editor() -> void:
	if is_instance_valid(_layout_editor):
		return
	_layout_editor = LayoutEditor.new()
	add_child(_layout_editor)
	_layout_editor.closed.connect(_on_layout_editor_closed)


func _on_layout_editor_closed() -> void:
	_layout_editor = null


func _open_developer_panel() -> void:
	if is_instance_valid(_developer_panel):
		return
	_developer_panel = DeveloperPanel.new()
	add_child(_developer_panel)
	_developer_panel.closed.connect(_on_developer_panel_closed)
	_developer_panel.benchmark_requested.connect(_on_benchmark_requested)


func _on_developer_panel_closed() -> void:
	_developer_panel = null


func _on_benchmark_requested() -> void:
	# Close the developer panel and the settings dialog, then let the menu run
	# the benchmark and show the results plate.
	if is_instance_valid(_developer_panel):
		_developer_panel.call("close")
	_developer_panel = null
	visible = false
	set_process(false)
	benchmark_requested.emit()
