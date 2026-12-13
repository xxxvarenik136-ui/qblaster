extends Control
## Multi-touch HUD: fixed left joystick, drag-to-look, jump button.
##
## All touches are routed here (instead of relying on GUI focus) so that the
## joystick, look gesture and jump button can be used with three fingers at the
## same time.

signal move_changed(value: Vector2)
signal look_changed(relative_pixels: Vector2)
signal jump_pressed()
signal fire_pressed()
signal fire_released()

const COLOR_BASE := Color(0.55, 0.85, 1.0, 0.13)
const COLOR_RING := Color(0.65, 0.92, 1.0, 0.48)
const COLOR_KNOB := Color(0.65, 0.92, 1.0, 0.34)
const COLOR_KNOB_RING := Color(0.85, 0.98, 1.0, 0.75)
const COLOR_JUMP := Color(1.0, 0.62, 0.25, 0.16)
const COLOR_JUMP_RING := Color(1.0, 0.72, 0.38, 0.62)
const COLOR_FIRE := Color(1.0, 0.22, 0.16, 0.18)
const COLOR_FIRE_RING := Color(1.0, 0.42, 0.32, 0.7)
const LOOK_SENSITIVITY_CAP := 180.0
const CONTROL_IDS := ["joystick", "jump", "fire"]

var joystick_radius := 112.0
var knob_radius := 46.0
var jump_radius := 68.0
var fire_radius := 60.0
var margin := 36.0

var _joy_center := Vector2.ZERO
var _jump_center := Vector2.ZERO
var _fire_center := Vector2.ZERO

var _move_touch := -1
var _look_touch := -1
var _jump_touch := -1
var _fire_touch := -1
var _knob_offset := Vector2.ZERO
var _move_value := Vector2.ZERO
var _jump_flash := 0.0
var _fire_flash := 0.0

## HUD controls (weapon bar, etc.) that should swallow touches instead of
## starting a look gesture.
var ui_blockers: Array[Control] = []

## Optional normalized positions used by the interactive layout editor.
## Vector2(-1, -1) keeps the responsive default position.
var layout_override: Dictionary = {}


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	resized.connect(_update_layout)
	_update_layout.call_deferred()
	set_process(false)


func _input(event: InputEvent) -> void:
	if event is InputEventScreenTouch:
		if event.pressed:
			_on_touch_down(event)
		else:
			_on_touch_up(event)
	elif event is InputEventScreenDrag:
		_on_touch_drag(event)


func _process(delta: float) -> void:
	if _jump_flash <= 0.0 and _fire_flash <= 0.0:
		set_process(false)
		return
	_jump_flash = maxf(_jump_flash - delta * 4.0, 0.0)
	_fire_flash = maxf(_fire_flash - delta * 5.0, 0.0)
	queue_redraw()


func _is_over_ui(position: Vector2) -> bool:
	for blocker in ui_blockers:
		if blocker != null and blocker.visible and blocker.get_global_rect().has_point(position):
			return true
	return false


func _on_touch_down(event: InputEventScreenTouch) -> void:
	_update_layout()

	if _is_over_ui(event.position):
		return

	if _move_touch == -1 and event.position.distance_to(_joy_center) <= joystick_radius * 1.25:
		_move_touch = event.index
		_update_move(event.position)
		get_viewport().set_input_as_handled()
		return

	if _jump_touch == -1 and event.position.distance_to(_jump_center) <= jump_radius * 1.25:
		_jump_touch = event.index
		_jump_flash = 1.0
		set_process(true)
		jump_pressed.emit()
		get_viewport().set_input_as_handled()
		return

	if _fire_touch == -1 and event.position.distance_to(_fire_center) <= fire_radius * 1.25:
		_fire_touch = event.index
		_fire_flash = 1.0
		set_process(true)
		fire_pressed.emit()
		get_viewport().set_input_as_handled()
		return

	if _look_touch == -1:
		_look_touch = event.index
		get_viewport().set_input_as_handled()


func _on_touch_up(event: InputEventScreenTouch) -> void:
	if event.index == _move_touch:
		_move_touch = -1
		_knob_offset = Vector2.ZERO
		_move_value = Vector2.ZERO
		move_changed.emit(Vector2.ZERO)
		queue_redraw()
		get_viewport().set_input_as_handled()
	elif event.index == _jump_touch:
		_jump_touch = -1
		get_viewport().set_input_as_handled()
	elif event.index == _fire_touch:
		_fire_touch = -1
		fire_released.emit()
		get_viewport().set_input_as_handled()
	elif event.index == _look_touch:
		_look_touch = -1
		get_viewport().set_input_as_handled()


func _on_touch_drag(event: InputEventScreenDrag) -> void:
	if event.index == _move_touch:
		_update_move(event.position)
		queue_redraw()
		get_viewport().set_input_as_handled()
	elif event.index == _look_touch:
		look_changed.emit(event.relative)
		get_viewport().set_input_as_handled()
	elif event.index == _fire_touch:
		# Holding FIRE and dragging the same finger aims the camera, so the
		# player never has to lift the trigger finger to look around.
		look_changed.emit(event.relative)
		get_viewport().set_input_as_handled()


func _update_move(position: Vector2) -> void:
	var offset := position - _joy_center
	var max_distance := joystick_radius * 0.82
	if offset.length() > max_distance:
		offset = offset.normalized() * max_distance
	_knob_offset = offset

	var raw := offset / max_distance
	var deadzone := 0.12
	if raw.length() < deadzone:
		_move_value = Vector2.ZERO
	else:
		_move_value = raw.normalized() * ((raw.length() - deadzone) / (1.0 - deadzone))
	_move_value = _move_value.limit_length(1.0)
	move_changed.emit(_move_value)
	queue_redraw()


func _update_layout() -> void:
	if size.x <= 0.0 or size.y <= 0.0:
		return
	var short_side := minf(size.x, size.y)
	joystick_radius = clampf(short_side * 0.155, 78.0, 132.0)
	knob_radius = joystick_radius * 0.42
	jump_radius = clampf(short_side * 0.095, 48.0, 80.0)
	fire_radius = clampf(short_side * 0.085, 46.0, 72.0)
	margin = clampf(short_side * 0.05, 16.0, 40.0)
	_joy_center = Vector2(margin + joystick_radius, size.y - margin - joystick_radius)
	_jump_center = Vector2(size.x - margin - jump_radius, size.y - margin - jump_radius)
	_fire_center = Vector2(
		size.x - margin - jump_radius,
		size.y - margin - jump_radius - fire_radius * 1.75
	)
	_joy_center = _saved_or_default_center("joystick", _joy_center, joystick_radius)
	_jump_center = _saved_or_default_center("jump", _jump_center, jump_radius)
	_fire_center = _saved_or_default_center("fire", _fire_center, fire_radius)
	queue_redraw()


func _saved_or_default_center(
	control_id: String, default_center: Vector2, radius: float
) -> Vector2:
	var normalized := Vector2(-1.0, -1.0)
	if layout_override.has(control_id):
		normalized = layout_override[control_id]
	else:
		var settings := get_node_or_null("/root/GameSettings")
		if settings != null:
			normalized = settings.get_control_position(control_id)
	if normalized.x < 0.0 or normalized.y < 0.0:
		return default_center
	var half_size := size * 0.5
	var minimum := Vector2(
		minf(radius + 8.0, half_size.x), minf(radius + 8.0, half_size.y)
	)
	var maximum := Vector2(
		maxf(size.x - radius - 8.0, half_size.x),
		maxf(size.y - radius - 8.0, half_size.y)
	)
	return Vector2(
		clampf(normalized.x * size.x, minimum.x, maximum.x),
		clampf(normalized.y * size.y, minimum.y, maximum.y)
	)


func set_layout_override(positions: Dictionary) -> void:
	layout_override = positions.duplicate()
	_update_layout()


func set_control_override(control_id: String, normalized: Vector2) -> void:
	layout_override[control_id] = normalized
	_update_layout()


func get_control_center(control_id: String) -> Vector2:
	match control_id:
		"joystick":
			return _joy_center
		"jump":
			return _jump_center
		"fire":
			return _fire_center
	return Vector2.ZERO


func get_control_radius(control_id: String) -> float:
	match control_id:
		"joystick":
			return joystick_radius
		"jump":
			return jump_radius
		"fire":
			return fire_radius
	return 0.0


func control_at(point: Vector2) -> String:
	var closest := ""
	var closest_distance := INF
	for control_id in CONTROL_IDS:
		var distance := point.distance_to(get_control_center(control_id))
		if distance <= get_control_radius(control_id) * 1.15 and distance < closest_distance:
			closest = control_id
			closest_distance = distance
	return closest


func _draw() -> void:
	_draw_joystick()
	_draw_jump_button()
	_draw_fire_button()


func _draw_joystick() -> void:
	draw_circle(_joy_center, joystick_radius, COLOR_BASE, true, -1.0, true)
	draw_arc(_joy_center, joystick_radius, 0.0, TAU, 72, COLOR_RING, 2.5, true)
	draw_arc(_joy_center, joystick_radius * 0.84, 0.0, TAU, 56, Color(0.65, 0.92, 1.0, 0.13), 1.5, true)

	# Cardinal ticks tell which way is "forward" without cluttering the screen.
	var tick := joystick_radius * 0.88
	var tick_len := joystick_radius * 0.08
	var directions: Array[Vector2] = [Vector2.UP, Vector2.DOWN, Vector2.LEFT, Vector2.RIGHT]
	for direction in directions:
		var start := _joy_center + direction * (tick - tick_len)
		var end := _joy_center + direction * tick
		draw_line(start, end, Color(0.65, 0.92, 1.0, 0.32), 2.5, true)

	var knob := _joy_center + _knob_offset
	draw_circle(knob, knob_radius, COLOR_KNOB, true, -1.0, true)
	draw_arc(knob, knob_radius, 0.0, TAU, 48, COLOR_KNOB_RING, 2.0, true)
	draw_circle(knob, knob_radius * 0.18, Color(0.85, 0.98, 1.0, 0.55), true, -1.0, true)


func _draw_jump_button() -> void:
	var flash := _jump_flash
	var fill := COLOR_JUMP.lerp(Color(1.0, 0.72, 0.38, 0.42), flash)
	var ring := COLOR_JUMP_RING.lerp(Color(1.0, 0.9, 0.7, 1.0), flash)
	draw_circle(_jump_center, jump_radius, fill, true, -1.0, true)
	draw_arc(_jump_center, jump_radius, 0.0, TAU, 56, ring, 3.0, true)

	var arrow_color := Color(1.0, 0.9, 0.72, 0.9)
	var tip := _jump_center + Vector2(0.0, -jump_radius * 0.38)
	var left := _jump_center + Vector2(-jump_radius * 0.24, -jump_radius * 0.04)
	var right := _jump_center + Vector2(jump_radius * 0.24, -jump_radius * 0.04)
	var shaft_bottom := _jump_center + Vector2(0.0, jump_radius * 0.32)
	draw_colored_polygon(PackedVector2Array([tip, left, right]), arrow_color)
	draw_line(_jump_center + Vector2(0.0, -jump_radius * 0.04), shaft_bottom, arrow_color, 7.0, true)

	var font := ThemeDB.fallback_font
	var font_size := int(clampf(jump_radius * 0.26, 13.0, 20.0))
	var text := "JUMP"
	var text_size := font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size)
	draw_string(
		font,
		_jump_center + Vector2(-text_size.x * 0.5, jump_radius * 0.68),
		text,
		HORIZONTAL_ALIGNMENT_LEFT,
		-1,
		font_size,
		Color(1.0, 0.9, 0.72, 0.62)
	)


func _draw_fire_button() -> void:
	var flash := _fire_flash
	var fill := COLOR_FIRE.lerp(Color(1.0, 0.38, 0.22, 0.55), flash)
	var ring := COLOR_FIRE_RING.lerp(Color(1.0, 0.85, 0.65, 1.0), flash)
	draw_circle(_fire_center, fire_radius, fill, true, -1.0, true)
	draw_arc(_fire_center, fire_radius, 0.0, TAU, 56, ring, 3.0, true)

	var icon := _fire_center + Vector2(0.0, -fire_radius * 0.08)
	var icon_color := Color(1.0, 0.86, 0.7, 0.95)
	var icon_radius := fire_radius * 0.23
	draw_arc(icon, icon_radius, 0.0, TAU, 32, icon_color, 3.0, true)
	draw_circle(icon, fire_radius * 0.05, icon_color, true, -1.0, true)
	var gap := icon_radius + 3.0
	var arm := fire_radius * 0.10
	draw_line(icon + Vector2(gap, 0.0), icon + Vector2(gap + arm, 0.0), icon_color, 3.0, true)
	draw_line(icon - Vector2(gap, 0.0), icon - Vector2(gap + arm, 0.0), icon_color, 3.0, true)
	draw_line(icon + Vector2(0.0, gap), icon + Vector2(0.0, gap + arm), icon_color, 3.0, true)
	draw_line(icon - Vector2(0.0, gap), icon - Vector2(0.0, gap + arm), icon_color, 3.0, true)

	var font := ThemeDB.fallback_font
	var font_size := int(clampf(fire_radius * 0.26, 13.0, 20.0))
	var text := "FIRE"
	var text_size := font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size)
	draw_string(
		font,
		_fire_center + Vector2(-text_size.x * 0.5, fire_radius * 0.68),
		text,
		HORIZONTAL_ALIGNMENT_LEFT,
		-1,
		font_size,
		Color(1.0, 0.9, 0.72, 0.7)
	)
