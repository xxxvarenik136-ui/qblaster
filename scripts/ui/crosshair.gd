extends Control
## Minimal center crosshair with hit feedback: extra diagonal ticks on a hit,
## and a dark-red color for a short time after a headshot.

const HIT_MARKER_TIME := 0.2
const HEADSHOT_TIME := 0.03

@export var gap := 7.0
@export var length := 7.0
@export var thickness := 2.0
@export var dot_radius := 1.8
@export var base_color := Color(0.85, 0.98, 1.0, 0.8)
@export var headshot_color := Color(0.58, 0.03, 0.02, 0.98)

var _marker_left := 0.0
var _headshot_left := 0.0


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	resized.connect(queue_redraw)
	set_process(false)


func show_hit(headshot: bool) -> void:
	_marker_left = HIT_MARKER_TIME
	if headshot:
		_headshot_left = HEADSHOT_TIME
	set_process(true)
	queue_redraw()


func _process(delta: float) -> void:
	_marker_left = maxf(_marker_left - delta, 0.0)
	_headshot_left = maxf(_headshot_left - delta, 0.0)
	if _marker_left <= 0.0 and _headshot_left <= 0.0:
		set_process(false)
	queue_redraw()


func _draw() -> void:
	var center := size * 0.5
	var color := headshot_color if _headshot_left > 0.0 else base_color

	draw_circle(center, dot_radius, color, true, -1.0, true)
	draw_line(center + Vector2(gap, 0.0), center + Vector2(gap + length, 0.0), color, thickness, true)
	draw_line(center - Vector2(gap, 0.0), center - Vector2(gap + length, 0.0), color, thickness, true)
	draw_line(center + Vector2(0.0, gap), center + Vector2(0.0, gap + length), color, thickness, true)
	draw_line(center - Vector2(0.0, gap), center - Vector2(0.0, gap + length), color, thickness, true)

	if _marker_left <= 0.0:
		return

	# Extra diagonal ticks around the corners, fading out quickly.
	var marker_color := color
	marker_color.a *= clampf(_marker_left / HIT_MARKER_TIME, 0.0, 1.0)
	var inner := gap + length + 2.0
	var outer := inner + length * 1.25
	for i in 4:
		var direction := Vector2.from_angle(PI * 0.25 + float(i) * PI * 0.5)
		draw_line(
			center + direction * inner,
			center + direction * outer,
			marker_color,
			thickness * 1.15,
			true
		)
