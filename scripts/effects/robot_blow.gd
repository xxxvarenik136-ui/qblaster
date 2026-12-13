extends Sprite3D
## Plays the robot_blow sprite sheet once, then returns to the pool.

signal finished

@export var fps := 60.0

var _elapsed := 0.0
var _tween: Tween


func _ready() -> void:
	setup()


func setup() -> void:
	_elapsed = 0.0
	frame = 0
	var light := get_node_or_null("Light") as OmniLight3D
	if light != null:
		light.light_energy = 4.0
		_tween = create_tween()
		_tween.tween_property(light, "light_energy", 0.0, 0.45)
	set_process(true)


func _process(delta: float) -> void:
	_elapsed += delta
	var frame_count := hframes * vframes
	var index := int(_elapsed * fps)
	if index >= frame_count:
		finished.emit()
		return
	frame = index


func stop() -> void:
	if _tween != null and _tween.is_valid():
		_tween.kill()
	set_process(false)
