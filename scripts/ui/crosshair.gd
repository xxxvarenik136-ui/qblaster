extends Control
## Minimal center crosshair for the third-person camera.

@export var gap := 7.0
@export var length := 7.0
@export var thickness := 2.0
@export var dot_radius := 1.8


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	resized.connect(queue_redraw)


func _draw() -> void:
	var center := size * 0.5
	var color := Color(0.85, 0.98, 1.0, 0.8)
	draw_circle(center, dot_radius, color, true, -1.0, true)
	draw_line(center + Vector2(gap, 0.0), center + Vector2(gap + length, 0.0), color, thickness, true)
	draw_line(center - Vector2(gap, 0.0), center - Vector2(gap + length, 0.0), color, thickness, true)
	draw_line(center + Vector2(0.0, gap), center + Vector2(0.0, gap + length), color, thickness, true)
	draw_line(center - Vector2(0.0, gap), center - Vector2(0.0, gap + length), color, thickness, true)
