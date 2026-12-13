extends Sprite3D
## Plays the 30-frame impact sparks sheet once, then frees itself.

@export var fps := 60.0

var _elapsed := 0.0


func _ready() -> void:
	frame = 0
	_elapsed = 0.0
	set_process(true)


func _process(delta: float) -> void:
	_elapsed += delta
	var frame_count := hframes * vframes
	var index := int(_elapsed * fps)
	if index >= frame_count:
		queue_free()
		return
	frame = index
