extends Control
## Centered respawn countdown shown over the death camera.

const RESPAWN_TIME := 5.0
const PANEL_SIZE := Vector2(380.0, 132.0)

var _remaining := 0.0
var _active := false


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	visible = false
	set_process(false)
	resized.connect(queue_redraw)


func setup(player: Node) -> void:
	if player == null:
		return
	if player.has_signal("died"):
		player.died.connect(_on_died)
	if player.has_signal("respawned"):
		player.respawned.connect(_on_respawned)


func _on_died() -> void:
	_remaining = RESPAWN_TIME
	_active = true
	visible = true
	set_process(true)
	queue_redraw()


func _on_respawned() -> void:
	_active = false
	visible = false
	set_process(false)


func _process(delta: float) -> void:
	if not _active:
		return
	_remaining = maxf(_remaining - delta, 0.0)
	queue_redraw()


func _draw() -> void:
	if not _active:
		return

	var font := ThemeDB.fallback_font
	var panel := Rect2(
		Vector2((size.x - PANEL_SIZE.x) * 0.5, size.y * 0.72),
		PANEL_SIZE
	)
	draw_rect(panel, Color(0.012, 0.022, 0.038, 0.84), true)
	draw_rect(panel, Color(1.0, 0.3, 0.2, 0.85), false, 2.0)
	draw_rect(panel.grow(-6.0), Color(1.0, 1.0, 1.0, 0.07), false, 1.0)

	var title := "ВОЗРОЖДЕНИЕ ЧЕРЕЗ"
	var title_size := 20
	var title_width := font.get_string_size(
		title, HORIZONTAL_ALIGNMENT_LEFT, -1, title_size
	).x
	draw_string(
		font,
		panel.position + Vector2((panel.size.x - title_width) * 0.5, 32.0),
		title,
		HORIZONTAL_ALIGNMENT_LEFT,
		-1,
		title_size,
		Color(1.0, 0.56, 0.46, 0.96)
	)

	var seconds := "%d" % int(ceil(_remaining))
	var number_size := 54
	var number_width := font.get_string_size(
		seconds, HORIZONTAL_ALIGNMENT_LEFT, -1, number_size
	).x
	draw_string(
		font,
		panel.position + Vector2((panel.size.x - number_width) * 0.5, 96.0),
		seconds,
		HORIZONTAL_ALIGNMENT_LEFT,
		-1,
		number_size,
		Color(0.97, 0.99, 1.0, 1.0)
	)

	var ratio := clampf(_remaining / RESPAWN_TIME, 0.0, 1.0)
	var bar := Rect2(
		panel.position + Vector2(24.0, panel.size.y - 18.0),
		Vector2(panel.size.x - 48.0, 6.0)
	)
	draw_rect(bar, Color(0.08, 0.09, 0.12, 0.95), true)
	draw_rect(
		Rect2(bar.position, Vector2(bar.size.x * ratio, bar.size.y)),
		Color(1.0, 0.3, 0.2, 0.92),
		true
	)
