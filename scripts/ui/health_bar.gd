extends Control
## Top-left player health readout. While dead it turns into a respawn countdown.

const BLUE_COLOR := Color(0.25, 0.62, 1.0)
const RED_COLOR := Color(1.0, 0.32, 0.22)
const LOW_COLOR := Color(1.0, 0.28, 0.2)
const MID_COLOR := Color(1.0, 0.78, 0.2)
const HIGH_COLOR := Color(0.35, 0.95, 0.45)
const RESPAWN_TIME := 5.0

var _health := 100
var _max_health := 100
var _dead := false
var _respawn_left := 0.0
var _team_color := BLUE_COLOR
var _player: Node


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	visible = false
	set_process(false)
	resized.connect(queue_redraw)


func setup(player: Node) -> void:
	if player == null:
		return
	_player = player
	var max_constant: Variant = null
	var script: Script = player.get_script()
	if script != null:
		max_constant = script.get_script_constant_map().get("MAX_HEALTH")
	_max_health = int(max_constant) if max_constant != null else 100
	if _max_health <= 0:
		_max_health = 100
	var health_value: Variant = player.get("health")
	_health = _max_health if health_value == null else int(health_value)
	_health = clampi(_health, 0, _max_health)
	if player.has_signal("health_changed"):
		player.health_changed.connect(_on_health_changed)
	if player.has_signal("died"):
		player.died.connect(_on_died)
	if player.has_signal("respawned"):
		player.respawned.connect(_on_respawned)
	if player.has_method("get_team"):
		set_team(str(player.get_team()))
	visible = true
	queue_redraw()


func set_team(value: String) -> void:
	_team_color = RED_COLOR if value == "red" else BLUE_COLOR
	queue_redraw()


func _on_health_changed(current: int, max_health: int) -> void:
	_health = current
	_max_health = maxi(max_health, 1)
	queue_redraw()


func _on_died() -> void:
	_dead = true
	_respawn_left = RESPAWN_TIME
	set_process(true)
	queue_redraw()


func _on_respawned() -> void:
	_dead = false
	_respawn_left = 0.0
	set_process(false)
	queue_redraw()


func _process(delta: float) -> void:
	if not _dead:
		set_process(false)
		return
	_respawn_left = maxf(_respawn_left - delta, 0.0)
	queue_redraw()


func _draw() -> void:
	var font := ThemeDB.fallback_font
	var panel := Rect2(Vector2.ZERO, size)
	draw_rect(panel, Color(0.012, 0.025, 0.045, 0.62), true)
	draw_rect(panel, Color(_team_color.r, _team_color.g, _team_color.b, 0.75), false, 2.0)

	var padding := 12.0
	var bar_rect := Rect2(padding, size.y - 22.0, size.x - padding * 2.0, 11.0)
	var header_size := 19

	if _dead:
		var countdown := "ВОЗРОЖДЕНИЕ  %.1f" % _respawn_left
		draw_string(
			font,
			Vector2(padding, 25.0),
			countdown,
			HORIZONTAL_ALIGNMENT_LEFT,
			-1,
			header_size,
			Color(1.0, 0.42, 0.34, 0.98)
		)
		draw_rect(bar_rect, Color(0.09, 0.11, 0.14, 0.95), true)
		var progress := 1.0 - clampf(_respawn_left / RESPAWN_TIME, 0.0, 1.0)
		draw_rect(
			Rect2(bar_rect.position, Vector2(bar_rect.size.x * progress, bar_rect.size.y)),
			Color(1.0, 0.32, 0.22, 0.9),
			true
		)
		return

	var ratio := clampf(float(_health) / float(maxi(_max_health, 1)), 0.0, 1.0)
	var fill_color := HIGH_COLOR
	if ratio <= 0.3:
		fill_color = LOW_COLOR
	elif ratio <= 0.6:
		fill_color = MID_COLOR

	draw_string(
		font,
		Vector2(padding, 25.0),
		"HP",
		HORIZONTAL_ALIGNMENT_LEFT,
		-1,
		header_size,
		Color(0.72, 0.86, 0.94, 0.95)
	)
	var value := "%d / %d" % [_health, _max_health]
	var value_size := font.get_string_size(value, HORIZONTAL_ALIGNMENT_LEFT, -1, header_size)
	draw_string(
		font,
		Vector2(size.x - padding - value_size.x, 25.0),
		value,
		HORIZONTAL_ALIGNMENT_LEFT,
		-1,
		header_size,
		Color(0.9, 0.97, 1.0, 0.96)
	)

	draw_rect(bar_rect, Color(0.07, 0.09, 0.12, 0.92), true)
	draw_rect(
		Rect2(bar_rect.position, Vector2(bar_rect.size.x * ratio, bar_rect.size.y)),
		fill_color,
		true
	)
	draw_rect(bar_rect, Color(1.0, 1.0, 1.0, 0.18), false, 1.0)
