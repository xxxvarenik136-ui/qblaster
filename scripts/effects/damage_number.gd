extends Label3D
## Reusable floating damage number with the same rise/fade animation as before.

signal finished

const DRIFT_TIME := 0.9

var _tween: Tween


func setup(amount: int, hit_position: Vector3) -> void:
	stop()
	text = str(amount)
	modulate = Color(1.0, 0.92, 0.5, 1.0)
	outline_modulate = Color(0.015, 0.01, 0.005, 0.95)
	var start := hit_position + Vector3(0.0, 0.25, 0.0) + Vector3(
		randf_range(-0.2, 0.2), 0.0, randf_range(-0.2, 0.2)
	)
	global_transform = Transform3D(Basis.IDENTITY, start)
	scale = Vector3.ONE * 0.6

	var drift := Vector3(
		randf_range(-0.25, 0.25), randf_range(0.7, 1.0), randf_range(-0.25, 0.25)
	)
	_tween = create_tween().set_parallel(true)
	_tween.tween_property(self, "global_position", start + drift, DRIFT_TIME).set_trans(
		Tween.TRANS_QUAD
	).set_ease(Tween.EASE_OUT)
	_tween.tween_property(self, "scale", Vector3.ONE, 0.12)
	_tween.tween_property(self, "modulate:a", 0.0, DRIFT_TIME)
	_tween.tween_property(self, "outline_modulate:a", 0.0, DRIFT_TIME)
	_tween.tween_callback(finished.emit)


func stop() -> void:
	if _tween != null and _tween.is_valid():
		_tween.kill()
