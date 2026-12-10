extends Node3D
## Keeps three mannequin targets in the arena and respawns each one 10 seconds
## after it is destroyed.

const MANNEQUIN_SCENE := preload("res://scenes/props/mannequin.tscn")
const RESPAWN_TIME := 10.0
const SPAWN_POINTS: Array[Vector3] = [
	Vector3(-3.0, 0.0, -1.5),
	Vector3(0.0, 0.0, -2.5),
	Vector3(3.0, 0.0, -1.5),
]

var _mannequins: Array[Node3D] = []
var _respawn_queued: Array[bool] = []


func _ready() -> void:
	# The one mannequin authored in the arena is replaced by this managed set.
	var scene := get_tree().current_scene
	if scene != null:
		var legacy := scene.get_node_or_null("Arena/Props/Mannequin")
		if legacy != null:
			legacy.queue_free()

	_mannequins.resize(SPAWN_POINTS.size())
	_respawn_queued.resize(SPAWN_POINTS.size())
	for i in SPAWN_POINTS.size():
		_spawn(i)


func _spawn(index: int) -> void:
	var mannequin := MANNEQUIN_SCENE.instantiate() as Node3D
	add_child(mannequin)
	mannequin.global_position = SPAWN_POINTS[index]
	mannequin.rotation.y = 0.0
	mannequin.died.connect(_on_mannequin_died.bind(index))
	_mannequins[index] = mannequin
	_respawn_queued[index] = false


func _on_mannequin_died(index: int) -> void:
	if _respawn_queued[index]:
		return
	_respawn_queued[index] = true
	get_tree().create_timer(RESPAWN_TIME).timeout.connect(_respawn.bind(index))


func _respawn(index: int) -> void:
	_respawn_queued[index] = false
	var old := _mannequins[index]
	if is_instance_valid(old):
		old.queue_free()
	_spawn(index)
