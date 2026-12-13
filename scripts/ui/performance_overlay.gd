extends Control
## Compact HUD performance readout: FPS, rendered polygons and object counts.

const PANEL_WIDTH := 330.0
const LINE_HEIGHT := 22.0
const PADDING := 8.0

var _settings: Node
var _timer := 0.0
var _line_count := 0
var _fps := 0
var _polygons := 0
var _objects_in_frame := 0
var _objects_on_map := 0


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	position = Vector2(20.0, 84.0)
	size = Vector2(PANEL_WIDTH, 80.0)
	_settings = get_node_or_null("/root/GameSettings")
	if _settings != null and _settings.has_signal("changed"):
		_settings.changed.connect(_on_settings_changed)
	_refresh_visibility()


func _on_settings_changed() -> void:
	_refresh_visibility()
	queue_redraw()


func _refresh_visibility() -> void:
	var show_fps := _settings != null and bool(_settings.get("show_fps"))
	var show_polygons := _settings != null and bool(_settings.get("dev_show_polygons"))
	var show_objects := _settings != null and bool(_settings.get("dev_show_objects"))
	_line_count = int(show_fps) + int(show_polygons) + int(show_objects)
	visible = _line_count > 0
	set_process(visible)
	if visible:
		_timer = 0.0
		queue_redraw()


func _process(delta: float) -> void:
	_timer -= delta
	if _timer <= 0.0:
		_timer = 0.25
		_update_metrics()
		queue_redraw()


func _update_metrics() -> void:
	_fps = Engine.get_frames_per_second()
	_polygons = int(
		Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME)
	)
	_objects_in_frame = int(
		Performance.get_monitor(Performance.RENDER_TOTAL_OBJECTS_IN_FRAME)
	)
	_objects_on_map = int(Performance.get_monitor(Performance.OBJECT_NODE_COUNT))


func _draw() -> void:
	if _line_count <= 0 or _settings == null:
		return

	var lines: Array[String] = []
	if bool(_settings.get("show_fps")):
		lines.append("FPS: %d" % _fps)
	if bool(_settings.get("dev_show_polygons")):
		lines.append("Полигоны: %s" % _format_number(_polygons))
	if bool(_settings.get("dev_show_objects")):
		lines.append(
			"Объекты: %s в кадре / %s на карте"
			% [
				_format_number(_objects_in_frame),
				_format_number(_objects_on_map),
			]
		)

	var font := ThemeDB.fallback_font
	var panel_height := PADDING * 2.0 + LINE_HEIGHT * lines.size()
	var panel := Rect2(Vector2.ZERO, Vector2(PANEL_WIDTH, panel_height))
	draw_rect(panel, Color(0.008, 0.02, 0.035, 0.78), true)
	draw_rect(panel, Color(0.18, 0.48, 0.6, 0.75), false, 1.0)
	for index in lines.size():
		draw_string(
			font,
			Vector2(PADDING, PADDING + 15.0 + LINE_HEIGHT * index),
			lines[index],
			HORIZONTAL_ALIGNMENT_LEFT,
			-1,
			14,
			Color(0.68, 0.94, 1.0, 0.95)
		)


static func _format_number(value: int) -> String:
	var text := str(value)
	var result := ""
	var digits := 0
	for index in range(text.length() - 1, -1, -1):
		result = text[index] + result
		digits += 1
		if digits % 3 == 0 and index > 0:
			result = " " + result
	return result
