extends Node
class_name BenchmarkRunner
## Runs the render benchmark against a temporary copy of the arena: a flying
## camera, extra mannequins and continuous SMG fire. Emits `finished` with FPS
## statistics (max, min, average and 0.1% low).

signal finished(results: Dictionary)

const WARMUP_SECONDS := 2.0
const DURATION_SECONDS := 12.0
const EXTRA_MANNEQUINS := 12
const ARENA_SCENE := "res://scenes/main.tscn"
const MANNEQUIN_SCENE := "res://scenes/props/mannequin.tscn"

## Updated every frame while the benchmark runs, for live progress UI.
var live_fps := 0.0
var elapsed := 0.0
var running := false

var _game_settings: Node
var _adaptive_was_on := true


func start() -> void:
	if running:
		return
	running = true
	_run()


func _run() -> void:
	var tree := get_tree()
	if tree == null:
		_finish({})
		return

	var previous_max_fps := Engine.max_fps
	var previous_vsync := DisplayServer.window_get_vsync_mode()
	Engine.max_fps = 0
	# Adaptive resolution would change the render scale mid-run and skew results.
	_game_settings = tree.root.get_node_or_null("GameSettings")
	if _game_settings != null and _game_settings.has_method("set_adaptive_resolution"):
		_adaptive_was_on = bool(_game_settings.get("adaptive_resolution"))
		_game_settings.call("set_adaptive_resolution", false)
	if DisplayServer.get_name() != "headless":
		DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)

	var mannequin_scene := load(MANNEQUIN_SCENE) as PackedScene
	var arena := (load(ARENA_SCENE) as PackedScene).instantiate() as Node3D
	if mannequin_scene == null or arena == null:
		Engine.max_fps = previous_max_fps
		_finish({})
		return

	tree.root.add_child(arena)
	# Route scene-relative lookups (shadow settings, spawns, wall gun) to the
	# temporary arena while the benchmark runs.
	var previous_scene := tree.current_scene
	tree.current_scene = arena
	for frame in range(8):
		await tree.process_frame

	if arena.has_method("_on_team_selected"):
		arena.call("_on_team_selected", "blue")
	var hud := arena.get_node_or_null("HUD") as CanvasLayer
	if hud != null:
		hud.visible = false

	var player := arena.get_node_or_null("Player") as CharacterBody3D
	if player == null:
		tree.current_scene = previous_scene
		arena.free()
		Engine.max_fps = previous_max_fps
		_finish({})
		return
	player.call("set_aim_pitch_degrees", 0.0)
	var inventory := player.get_node_or_null("WeaponInventory")
	if inventory != null:
		inventory.call("collect", "a", 60)
		inventory.call("equip_slot", 1)

	# The wall gun resolves its target from the current scene, so hand it the
	# benchmark player explicitly.
	var wall_gun := arena.get_node_or_null("WallGun")
	if wall_gun != null:
		wall_gun.call("setup", player)

	for index in EXTRA_MANNEQUINS:
		var mannequin := mannequin_scene.instantiate() as Node3D
		var angle := TAU * float(index) / float(EXTRA_MANNEQUINS)
		mannequin.position = Vector3(cos(angle) * 5.0, 0.0, sin(angle) * 5.0 - 1.0)
		arena.add_child(mannequin)

	var camera := Camera3D.new()
	camera.fov = 78.0
	camera.near = 0.05
	camera.far = 80.0
	arena.add_child(camera)
	camera.make_current()

	player.call("start_firing")

	# Warm-up: let shaders compile and the scene settle before sampling.
	elapsed = 0.0
	live_fps = 0.0
	var warmup_end := Time.get_ticks_msec() + int(WARMUP_SECONDS * 1000.0)
	while Time.get_ticks_msec() < warmup_end:
		await tree.process_frame

	var samples: Array[float] = []
	var camera_time := 0.0
	var previous_tick := Time.get_ticks_usec()
	var started := Time.get_ticks_msec()
	while Time.get_ticks_msec() - started < int(DURATION_SECONDS * 1000.0):
		await tree.process_frame
		var now := Time.get_ticks_usec()
		var delta := float(now - previous_tick) / 1000000.0
		previous_tick = now
		camera_time += delta
		elapsed = float(Time.get_ticks_msec() - started) / 1000.0
		camera.position = Vector3(
			cos(camera_time * 0.45) * 9.0,
			3.6,
			sin(camera_time * 0.45) * 9.0
		)
		camera.look_at(Vector3(0.0, 1.1, -1.0), Vector3.UP)
		var fps := 1.0 / maxf(delta, 0.000001)
		live_fps = fps
		samples.append(fps)

	player.call("stop_firing")
	tree.current_scene = previous_scene
	arena.queue_free()
	await tree.process_frame
	await tree.process_frame

	Engine.max_fps = previous_max_fps
	if DisplayServer.get_name() != "headless":
		DisplayServer.window_set_vsync_mode(previous_vsync)

	_finish(_calculate(samples))


func _calculate(samples: Array[float]) -> Dictionary:
	if samples.is_empty():
		return {}
	var minimum := INF
	var maximum := 0.0
	var total := 0.0
	for value in samples:
		minimum = minf(minimum, value)
		maximum = maxf(maximum, value)
		total += value

	var sorted := samples.duplicate()
	sorted.sort()
	var low_count := maxi(1, int(ceil(float(sorted.size()) * 0.001)))
	var low_total := 0.0
	for index in low_count:
		low_total += sorted[index]

	return {
		"fps_max": maximum,
		"fps_min": minimum,
		"fps_avg": total / float(samples.size()),
		"fps_low": low_total / float(low_count),
		"frames": samples.size(),
		"seconds": DURATION_SECONDS,
	}


func _finish(results: Dictionary) -> void:
	if _game_settings != null and _game_settings.has_method("set_adaptive_resolution"):
		_game_settings.call("set_adaptive_resolution", _adaptive_was_on)
	_game_settings = null
	live_fps = 0.0
	running = false
	finished.emit(results)
