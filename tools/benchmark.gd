extends SceneTree
## Render benchmark from the command line.
## Run with: godot --path . --script res://tools/benchmark.gd


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	var runner := BenchmarkRunner.new()
	root.add_child(runner)
	runner.start()
	var results: Dictionary = await runner.finished
	_print_results(results)
	runner.queue_free()
	quit(0 if not results.is_empty() else 1)


func _print_results(results: Dictionary) -> void:
	if results.is_empty():
		print("BENCHMARK: no frames collected")
		return
	print("BENCHMARK: frames=", results["frames"], " seconds=", results["seconds"])
	print("FPS MAX: ", snappedf(results["fps_max"], 0.01))
	print("FPS MIN: ", snappedf(results["fps_min"], 0.01))
	print("FPS AVG: ", snappedf(results["fps_avg"], 0.01))
	print(
		"FPS 0.1% LOW (average of worst 0.1% frames): ",
		snappedf(results["fps_low"], 0.01)
	)
