extends Control
## Full-screen team picker shown at the start of the level.

signal team_selected(team: String)

const TEAM_BLUE := "blue"
const TEAM_RED := "red"
const BLUE_COLOR := Color(0.18, 0.52, 1.0)
const RED_COLOR := Color(1.0, 0.24, 0.16)
const TITLE_COLOR := Color(0.86, 0.97, 1.0)

var _chosen := false


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_STOP
	resized.connect(queue_redraw)
	queue_redraw()


func _gui_input(event: InputEvent) -> void:
	if _chosen:
		return
	if event is InputEventScreenTouch:
		if event.pressed:
			var team := _team_at(event.position)
			if team != "":
				_choose(team)
				accept_event()
	elif event is InputEventMouseButton:
		if event.button_index == MOUSE_BUTTON_LEFT and event.pressed:
			var team := _team_at(event.position)
			if team != "":
				_choose(team)
				accept_event()


func _choose(team: String) -> void:
	_chosen = true
	visible = false
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	team_selected.emit(team)


func _team_at(point: Vector2) -> String:
	var buttons := _button_rects()
	if buttons[0].has_point(point):
		return TEAM_BLUE
	if buttons[1].has_point(point):
		return TEAM_RED
	return ""


func _button_rects() -> Array[Rect2]:
	var button_width := clampf(size.x * 0.28, 190.0, 430.0)
	var button_height := clampf(size.y * 0.24, 110.0, 230.0)
	var gap := clampf(size.x * 0.04, 20.0, 60.0)
	var total_width := button_width * 2.0 + gap
	var top := size.y * 0.48
	var left_x := (size.x - total_width) * 0.5
	return [
		Rect2(left_x, top, button_width, button_height),
		Rect2(left_x + button_width + gap, top, button_width, button_height),
	]


func _draw() -> void:
	var font := ThemeDB.fallback_font
	draw_rect(Rect2(Vector2.ZERO, size), Color(0.008, 0.016, 0.03, 0.9), true)

	var title := "ВЫБЕРИ КОМАНДУ"
	var title_size := int(clampf(size.y * 0.075, 28.0, 60.0))
	var title_width := font.get_string_size(
		title, HORIZONTAL_ALIGNMENT_LEFT, -1, title_size
	).x
	draw_string(
		font,
		Vector2((size.x - title_width) * 0.5, size.y * 0.3),
		title,
		HORIZONTAL_ALIGNMENT_LEFT,
		-1,
		title_size,
		TITLE_COLOR
	)

	var subtitle := "1 СОЮЗНИК  ·  2 ПРОТИВНИКА"
	var subtitle_size := int(clampf(size.y * 0.025, 14.0, 24.0))
	var subtitle_width := font.get_string_size(
		subtitle, HORIZONTAL_ALIGNMENT_LEFT, -1, subtitle_size
	).x
	draw_string(
		font,
		Vector2((size.x - subtitle_width) * 0.5, size.y * 0.37),
		subtitle,
		HORIZONTAL_ALIGNMENT_LEFT,
		-1,
		subtitle_size,
		Color(0.55, 0.72, 0.82, 0.9)
	)

	var buttons := _button_rects()
	_draw_team_button(buttons[0], "BLUE", BLUE_COLOR, font)
	_draw_team_button(buttons[1], "RED", RED_COLOR, font)

	var hint := "Цвет выбранной команды будет у твоего союзника"
	var hint_size := int(clampf(size.y * 0.022, 13.0, 20.0))
	var hint_width := font.get_string_size(
		hint, HORIZONTAL_ALIGNMENT_LEFT, -1, hint_size
	).x
	draw_string(
		font,
		Vector2((size.x - hint_width) * 0.5, size.y * 0.82),
		hint,
		HORIZONTAL_ALIGNMENT_LEFT,
		-1,
		hint_size,
		Color(0.45, 0.58, 0.68, 0.8)
	)


func _draw_team_button(rect: Rect2, text: String, color: Color, font: Font) -> void:
	draw_rect(rect, Color(color.r, color.g, color.b, 0.2), true)
	draw_rect(rect, color, false, 3.0)
	draw_rect(rect.grow(-7.0), Color(1.0, 1.0, 1.0, 0.08), false, 1.0)

	var font_size := int(clampf(rect.size.y * 0.3, 20.0, 52.0))
	var text_size := font.get_string_size(
		text, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size
	)
	draw_string(
		font,
		rect.position + Vector2(
			(rect.size.x - text_size.x) * 0.5,
			rect.size.y * 0.58
		),
		text,
		HORIZONTAL_ALIGNMENT_LEFT,
		-1,
		font_size,
		Color(0.96, 0.99, 1.0, 0.98)
	)
