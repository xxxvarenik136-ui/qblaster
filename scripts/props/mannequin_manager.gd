extends Node3D
## Spawns three team mannequins and respawns each one 10 seconds after death.
## The center mannequin is always on the player's team; the other two are enemies.

const TEAM_BLUE := "blue"
const TEAM_RED := "red"
const RESPAWN_TIME := 10.0
const SPAWN_POINTS: Array[Vector3] = [
	Vector3(-3.0, 0.0, -1.5),
	Vector3(0.0, 0.0, -2.5),
	Vector3(3.0, 0.0, -1.5),
]
const MANNEQUIN_SCENES := {
	TEAM_BLUE: preload("res://scenes/props/mannequin_blue.tscn"),
	TEAM_RED: preload("res://scenes/props/mannequin_red.tscn"),
}

var player_team := ""
var _mannequins: Array[Node3D] = []
var _respawn_queued: Array[bool] = []


func _ready() -> void:
	# The one mannequin authored in the arena is replaced by this managed set.
	var scene := get_tree().current_scene
	if scene != null:
		var legacy := scene.get_node_or_null("Arena/Props/Mannequin")
		if legacy != null:
			legacy.queue_free()


func start_with_team(team: String) -> void:
	if not MANNEQUIN_SCENES.has(team):
		return
	player_team = team
	_clear_mannequins()
	_mannequins.resize(SPAWN_POINTS.size())
	_respawn_queued.resize(SPAWN_POINTS.size())
	for i in SPAWN_POINTS.size():
		_spawn(i)


func _spawn(index: int) -> void:
	var slot_team := _team_for_slot(index)
	var scene: PackedScene = MANNEQUIN_SCENES[slot_team]
	var mannequin := scene.instantiate() as Node3D
	add_child(mannequin)
	mannequin.global_position = SPAWN_POINTS[index]
	mannequin.rotation.y = 0.0
	mannequin.call("set_team", slot_team)
	mannequin.died.connect(_on_mannequin_died.bind(index))
	_mannequins[index] = mannequin
	_respawn_queued[index] = false


func _team_for_slot(index: int) -> String:
	if index == 1:
		return player_team
	return TEAM_RED if player_team == TEAM_BLUE else TEAM_BLUE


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


func _clear_mannequins() -> void:
	for mannequin in _mannequins:
		if is_instance_valid(mannequin):
			mannequin.queue_free()
	_mannequins.clear()
	_respawn_queued.clear()
