extends SceneTree
## Render benchmark: a flying camera, continuous SMG fire and extra targets.
## Run with: godot --path . --script res://tools/benchmark.gd

const DURATION := 12.0
const WARMUP := 2.0
const EXTRA_MANNEQUINS := 12

var _mannequin_scene: PackedScene


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	Engine.max_fps = 0
	if DisplayServer.get_name() != "headless":
		DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)

	# Loaded at runtime so autoloads (EffectPool) exist before the scene parses.
	_mannequin_scene = load("res://scenes/props/mannequin.tscn")
	var main := (load("res://scenes/main.tscn") as PackedScene).instantiate()
	root.add_child(main)
	current_scene = main
	for frame in range(8):
		await process_frame
	main.call("_on_team_selected", "blue")
	main.get_node("HUD/TeamSelect").visible = false

	var player := main.get_node("Player") as CharacterBody3D
	player.call("set_aim_pitch_degrees", 0.0)
	var inventory := player.get_node("WeaponInventory")
	inventory.call("collect", "a", 60)
	inventory.call("equip_slot", 1)

	for i in EXTRA_MANNEQUINS:
		var mannequin := _mannequin_scene.instantiate() as Node3D
		var angle := TAU * float(i) / float(EXTRA_MANNEQUINS)
		mannequin.position = Vector3(cos(angle) * 5.0, 0.0, sin(angle) * 5.0 - 1.0)
		main.add_child(mannequin)

	var camera := Camera3D.new()
	camera.fov = 78.0
	camera.near = 0.05
	camera.far = 80.0
	main.add_child(camera)
	camera.make_current()

	player.call("start_firing")
	var warmup_end := Time.get_ticks_msec() + int(WARMUP * 1000.0)
	while Time.get_ticks_msec() < warmup_end:
		await process_frame

	var samples: Array[float] = []
	var camera_time := 0.0
	var previous_tick := Time.get_ticks_usec()
	var started := Time.get_ticks_msec()
	while Time.get_ticks_msec() - started < int(DURATION * 1000.0):
		await process_frame
		var now := Time.get_ticks_usec()
		var delta := float(now - previous_tick) / 1000000.0
		previous_tick = now
		camera_time += delta
		camera.position = Vector3(
			cos(camera_time * 0.45) * 9.0,
			3.6,
			sin(camera_time * 0.45) * 9.0
		)
		camera.look_at(Vector3(0.0, 1.1, -1.0), Vector3.UP)
		samples.append(1.0 / maxf(delta, 0.000001))

	player.call("stop_firing")
	_print_results(samples)
	main.queue_free()
	quit()


func _print_results(samples: Array[float]) -> void:
	if samples.is_empty():
		print("BENCHMARK: no frames collected")
		return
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
	var low_average := low_total / float(low_count)

	print("BENCHMARK: frames=", samples.size(), " seconds=", DURATION)
	print("FPS MAX: ", snappedf(maximum, 0.01))
	print("FPS MIN: ", snappedf(minimum, 0.01))
	print("FPS AVG: ", snappedf(total / float(samples.size()), 0.01))
	print("FPS 0.1% LOW (average of worst 0.1% frames): ", snappedf(low_average, 0.01))
