extends Control
## Interactive editor for the joystick, JUMP and FIRE positions.

signal closed

const MenuStyle = preload("res://scripts/ui/menu_style.gd")
const MobileControls = preload("res://scripts/ui/mobile_controls.gd")
const CONTROL_IDS := ["joystick", "jump", "fire"]
const DEFAULT_POSITION := Vector2(-1.0, -1.0)

var _preview: Control
var _positions: Dictionary = {}
var _dragged := ""
var _drag_offset := Vector2.ZERO
var _touch_id := -1
var _mouse_dragging := false


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_STOP

	for control_id in CONTROL_IDS:
		_positions[control_id] = GameSettings.get_control_position(control_id)

	var dim := ColorRect.new()
	dim.color = Color(0.005, 0.012, 0.022, 0.94)
	dim.mouse_filter = Control.MOUSE_FILTER_IGNORE
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(dim)

	_preview = MobileControls.new()
	_preview.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_preview.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(_preview)
	_preview.set_process_input(false)
	_preview.set_layout_override(_positions)

	var title := Label.new()
	title.text = "РАСПОЛОЖЕНИЕ КНОПОК"
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	title.add_theme_font_size_override("font_size", 30)
	title.add_theme_color_override("font_color", MenuStyle.TEXT)
	title.anchor_left = 0.5
	title.anchor_right = 0.5
	title.offset_left = -420.0
	title.offset_right = 420.0
	title.offset_top = 22.0
	title.offset_bottom = 62.0
	add_child(title)

	var hint := Label.new()
	hint.text = "Перетаскивай джойстик, JUMP и FIRE в удобное место"
	hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	hint.add_theme_font_size_override("font_size", 17)
	hint.add_theme_color_override("font_color", MenuStyle.MUTED)
	hint.anchor_left = 0.5
	hint.anchor_right = 0.5
	hint.offset_left = -420.0
	hint.offset_right = 420.0
	hint.offset_top = 64.0
	hint.offset_bottom = 94.0
	add_child(hint)

	var buttons := HBoxContainer.new()
	buttons.anchor_left = 0.5
	buttons.anchor_right = 0.5
	buttons.anchor_top = 1.0
	buttons.anchor_bottom = 1.0
	buttons.offset_left = -350.0
	buttons.offset_right = 350.0
	buttons.offset_top = -82.0
	buttons.offset_bottom = -24.0
	buttons.add_theme_constant_override("separation", 12)
	add_child(buttons)

	var cancel_button := MenuStyle.make_button("ОТМЕНА", MenuStyle.MUTED, false, 18)
	cancel_button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	cancel_button.pressed.connect(_cancel)
	buttons.add_child(cancel_button)

	var reset_button := MenuStyle.make_button("СБРОСИТЬ", MenuStyle.CYAN, false, 18)
	reset_button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	reset_button.pressed.connect(_reset)
	buttons.add_child(reset_button)

	var save_button := MenuStyle.make_button("СОХРАНИТЬ", MenuStyle.CYAN, true, 18)
	save_button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	save_button.pressed.connect(_save)
	buttons.add_child(save_button)

	resized.connect(_refresh_preview)
	_refresh_preview.call_deferred()


func _refresh_preview() -> void:
	if _preview != null:
		_preview.set_layout_override(_positions)


func _gui_input(event: InputEvent) -> void:
	if event is InputEventScreenTouch:
		if event.pressed:
			_begin_drag(event.position, event.index)
		elif event.index == _touch_id:
			_end_drag()
			accept_event()
	elif event is InputEventScreenDrag:
		if event.index == _touch_id:
			_update_drag(event.position)
			accept_event()
	elif event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		if _touch_id != -1:
			return
		if event.pressed:
			_begin_drag(event.position, -2)
		elif _mouse_dragging:
			_end_drag()
			accept_event()
	elif event is InputEventMouseMotion and _mouse_dragging and _touch_id == -1:
		_update_drag(event.position)
		accept_event()


func _begin_drag(point: Vector2, pointer_id: int) -> void:
	_dragged = _preview.control_at(point)
	if _dragged.is_empty():
		return
	_drag_offset = _preview.get_control_center(_dragged) - point
	if pointer_id == -2:
		_mouse_dragging = true
	else:
		_touch_id = pointer_id
	accept_event()


func _update_drag(point: Vector2) -> void:
	if _dragged.is_empty() or _preview.size.x <= 0.0 or _preview.size.y <= 0.0:
		return
	var radius: float = _preview.get_control_radius(_dragged)
	var center := point + _drag_offset
	center.x = clampf(center.x, radius + 8.0, _preview.size.x - radius - 8.0)
	center.y = clampf(center.y, radius + 8.0, _preview.size.y - radius - 8.0)
	var normalized := center / _preview.size
	_positions[_dragged] = normalized
	_preview.set_control_override(_dragged, normalized)


func _end_drag() -> void:
	_dragged = ""
	_touch_id = -1
	_mouse_dragging = false


func _reset() -> void:
	_end_drag()
	for control_id in CONTROL_IDS:
		_positions[control_id] = DEFAULT_POSITION
	_refresh_preview()


func _save() -> void:
	_end_drag()
	GameSettings.set_control_positions(_positions)
	_close()


func _cancel() -> void:
	_end_drag()
	_close()


func _close() -> void:
	closed.emit()
	queue_free()
