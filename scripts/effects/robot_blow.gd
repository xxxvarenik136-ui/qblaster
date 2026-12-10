extends Sprite3D
## Plays the 8-frame robot_blow sprite sheet once, then frees itself.

@export var fps := 8.89

var _elapsed := 0.0


func _ready() -> void:
	frame = 0
	var light := get_node_or_null("Light") as OmniLight3D
	if light != null:
		var tween := create_tween()
		tween.tween_property(light, "light_energy", 0.0, 0.45)
	set_process(true)


func _process(delta: float) -> void:
	_elapsed += delta
	var frame_count := hframes * vframes
	var index := int(_elapsed * fps)
	if index >= frame_count:
		queue_free()
		return
	frame = index
