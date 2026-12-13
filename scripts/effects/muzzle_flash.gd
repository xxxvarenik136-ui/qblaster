extends Sprite3D
## Plays the 8-frame muzzle flash sheet once, then returns to the pool.

signal finished

@export var fps := 60.0

var _elapsed := 0.0


func _ready() -> void:
	setup()


func setup() -> void:
	frame = 0
	_elapsed = 0.0
	rotation = Vector3.ZERO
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
	set_process(false)
