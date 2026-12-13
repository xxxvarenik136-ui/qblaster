extends Node
## Persistent game preferences shared by the main menu and gameplay scenes.

signal changed

const SETTINGS_PATH := "user://settings.cfg"
const CONTROL_IDS := ["joystick", "jump", "fire"]
const DEFAULT_POSITION := Vector2(-1.0, -1.0)
const QUALITY_NAMES := ["Низкое", "Среднее", "Высокое", "Максимальное"]
const QUALITY_SCALES := [0.55, 0.70, 0.85, 1.0]
const FPS_LIMITS := [0, 30, 60, 90]
const GAMEPLAY_BUS := "Gameplay"

var look_sensitivity := 1.0
var crosshair_length := 7.0
var crosshair_thickness := 2.0
var crosshair_gap := 7.0
var crosshair_color := Color(0.85, 0.98, 1.0, 0.8)
var graphics_quality := 2
var shadow_quality := 2
var antialiasing := 1
var fps_limit := 0
var master_volume := 1.0
var show_fps := false
var dev_show_polygons := false
var dev_show_objects := false

var _control_positions: Dictionary = {}


func _ready() -> void:
	_setup_gameplay_bus()
	load_settings()
	apply_graphics()
	apply_audio()
	apply_fps_limit()
	get_tree().scene_changed.connect(_on_scene_changed)
	call_deferred("_apply_shadow_settings")


func load_settings() -> void:
	graphics_quality = detect_recommended_quality()
	fps_limit = 0
	var config := ConfigFile.new()
	if config.load(SETTINGS_PATH) != OK:
		return

	look_sensitivity = clampf(
		float(config.get_value("game", "look_sensitivity", 1.0)), 0.25, 2.5
	)
	crosshair_length = clampf(
		float(config.get_value("crosshair", "length", 7.0)), 3.0, 24.0
	)
	crosshair_thickness = clampf(
		float(config.get_value("crosshair", "thickness", 2.0)), 1.0, 8.0
	)
	crosshair_gap = clampf(
		float(config.get_value("crosshair", "gap", 7.0)), 0.0, 24.0
	)
	var saved_color: Variant = config.get_value("crosshair", "color", crosshair_color)
	if saved_color is Color:
		crosshair_color = saved_color
	graphics_quality = clampi(
		int(config.get_value("graphics", "quality", graphics_quality)), 0, 3
	)
	shadow_quality = clampi(int(config.get_value("graphics", "shadow_quality", 2)), 0, 3)
	antialiasing = clampi(int(config.get_value("graphics", "antialiasing", 1)), 0, 3)
	var saved_fps_limit := int(config.get_value("graphics", "fps_limit", 0))
	fps_limit = saved_fps_limit if saved_fps_limit in FPS_LIMITS else 0
	master_volume = clampf(float(config.get_value("audio", "master_volume", 1.0)), 0.0, 1.0)
	show_fps = bool(config.get_value("hud", "show_fps", false))
	dev_show_polygons = bool(config.get_value("developer", "show_polygons", false))
	dev_show_objects = bool(config.get_value("developer", "show_objects", false))

	for control_id in CONTROL_IDS:
		var saved_position: Variant = config.get_value(
			"controls", control_id, DEFAULT_POSITION
		)
		if saved_position is Vector2:
			_control_positions[control_id] = saved_position


func save_settings() -> void:
	var config := ConfigFile.new()
	config.set_value("game", "look_sensitivity", look_sensitivity)
	config.set_value("crosshair", "length", crosshair_length)
	config.set_value("crosshair", "thickness", crosshair_thickness)
	config.set_value("crosshair", "gap", crosshair_gap)
	config.set_value("crosshair", "color", crosshair_color)
	config.set_value("graphics", "quality", graphics_quality)
	config.set_value("graphics", "shadow_quality", shadow_quality)
	config.set_value("graphics", "antialiasing", antialiasing)
	config.set_value("graphics", "fps_limit", fps_limit)
	config.set_value("audio", "master_volume", master_volume)
	config.set_value("hud", "show_fps", show_fps)
	config.set_value("developer", "show_polygons", dev_show_polygons)
	config.set_value("developer", "show_objects", dev_show_objects)
	for control_id in CONTROL_IDS:
		config.set_value(
			"controls", control_id, _control_positions.get(control_id, DEFAULT_POSITION)
		)
	var error := config.save(SETTINGS_PATH)
	if error != OK:
		push_warning("Could not save game settings (error %d)." % error)


func set_look_sensitivity(value: float) -> void:
	look_sensitivity = clampf(value, 0.25, 2.5)
	save_settings()
	changed.emit()


func set_crosshair(
	length_value: float,
	thickness_value: float,
	color_value: Color,
	gap_value := -1.0
) -> void:
	crosshair_length = clampf(length_value, 3.0, 24.0)
	crosshair_thickness = clampf(thickness_value, 1.0, 8.0)
	if gap_value >= 0.0:
		crosshair_gap = clampf(gap_value, 0.0, 24.0)
	crosshair_color = color_value
	save_settings()
	changed.emit()


func set_show_fps(value: bool) -> void:
	show_fps = value
	save_settings()
	changed.emit()


func set_dev_show_polygons(value: bool) -> void:
	dev_show_polygons = value
	save_settings()
	changed.emit()


func set_dev_show_objects(value: bool) -> void:
	dev_show_objects = value
	save_settings()
	changed.emit()


func set_graphics_quality(value: int) -> void:
	graphics_quality = clampi(value, 0, 3)
	apply_graphics()
	save_settings()
	changed.emit()


func set_shadow_quality(value: int) -> void:
	shadow_quality = clampi(value, 0, 3)
	_apply_shadow_settings()
	save_settings()
	changed.emit()


func set_antialiasing(value: int) -> void:
	antialiasing = clampi(value, 0, 3)
	apply_antialiasing()
	save_settings()
	changed.emit()


func set_graphics_preset(index: int) -> void:
	match index:
		0:
			graphics_quality = 0
			shadow_quality = 0
			antialiasing = 0
		1:
			graphics_quality = 2
			shadow_quality = 2
			antialiasing = 1
		2:
			graphics_quality = 3
			shadow_quality = 3
			antialiasing = 3
	apply_graphics()
	_apply_shadow_settings()
	save_settings()
	changed.emit()


func apply_antialiasing() -> void:
	var viewport := get_tree().root
	match antialiasing:
		0:
			viewport.msaa_3d = Viewport.MSAA_DISABLED
			viewport.screen_space_aa = Viewport.SCREEN_SPACE_AA_DISABLED
		1:
			viewport.msaa_3d = Viewport.MSAA_DISABLED
			viewport.screen_space_aa = Viewport.SCREEN_SPACE_AA_FXAA
		2:
			viewport.msaa_3d = Viewport.MSAA_2X
			viewport.screen_space_aa = Viewport.SCREEN_SPACE_AA_DISABLED
		3:
			viewport.msaa_3d = Viewport.MSAA_4X
			viewport.screen_space_aa = Viewport.SCREEN_SPACE_AA_DISABLED


func _apply_shadow_settings() -> void:
	var scene := get_tree().current_scene
	if scene == null:
		return
	for node in scene.find_children("*", "DirectionalLight3D", true, false):
		var light := node as DirectionalLight3D
		light.shadow_enabled = shadow_quality > 0
		if shadow_quality > 0:
			light.directional_shadow_mode = 1 if shadow_quality < 3 else 2
			light.directional_shadow_max_distance = [30.0, 60.0, 120.0][shadow_quality - 1]


func _on_scene_changed() -> void:
	call_deferred("_apply_shadow_settings")


func set_fps_limit(value: int) -> void:
	fps_limit = value if value in FPS_LIMITS else 0
	apply_fps_limit()
	save_settings()
	changed.emit()


func apply_fps_limit() -> void:
	Engine.max_fps = fps_limit
	# VSync would silently cap the requested limit to the display refresh rate.
	# Disable it so 30/60/90 are exact and "unlimited" really means unlimited.
	if DisplayServer.get_name() != "headless":
		DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)


func set_master_volume(value: float) -> void:
	master_volume = clampf(value, 0.0, 1.0)
	apply_audio()
	save_settings()
	changed.emit()


func apply_audio() -> void:
	var master := AudioServer.get_bus_index("Master")
	if master < 0:
		return
	var muted := master_volume <= 0.001
	AudioServer.set_bus_mute(master, muted)
	AudioServer.set_bus_volume_db(
		master, linear_to_db(clampf(master_volume, 0.0001, 1.0))
	)


func _setup_gameplay_bus() -> void:
	var index := AudioServer.get_bus_index(GAMEPLAY_BUS)
	if index < 0:
		AudioServer.add_bus()
		index = AudioServer.bus_count - 1
		AudioServer.set_bus_name(index, GAMEPLAY_BUS)
		AudioServer.set_bus_send(index, "Master")

	if AudioServer.get_bus_effect_count(index) > 0:
		return

	var eq := AudioEffectEQ6.new()
	eq.set_band_gain_db(0, -4.0) # low rumble
	eq.set_band_gain_db(1, -2.0)
	eq.set_band_gain_db(2, 1.0)
	eq.set_band_gain_db(3, 1.0)
	eq.set_band_gain_db(4, 2.0) # presence
	eq.set_band_gain_db(5, 1.0)
	AudioServer.add_bus_effect(index, eq)

	var compressor := AudioEffectCompressor.new()
	compressor.threshold = -14.0
	compressor.ratio = 3.0
	compressor.gain = 2.0
	compressor.attack_us = 5000.0
	compressor.release_ms = 120.0
	compressor.mix = 1.0
	AudioServer.add_bus_effect(index, compressor)

	var reverb := AudioEffectReverb.new()
	reverb.room_size = 0.58
	reverb.damping = 0.45
	reverb.spread = 0.8
	reverb.hipass = 0.3
	reverb.dry = 0.86
	reverb.wet = 0.24
	reverb.predelay_msec = 20.0
	reverb.predelay_feedback = 0.3
	AudioServer.add_bus_effect(index, reverb)


func get_control_position(control_id: String) -> Vector2:
	return _control_positions.get(control_id, DEFAULT_POSITION)


func set_control_positions(positions: Dictionary) -> void:
	for control_id in CONTROL_IDS:
		var value: Variant = positions.get(control_id, DEFAULT_POSITION)
		if value is Vector2:
			_control_positions[control_id] = value
	save_settings()
	changed.emit()


func apply_graphics() -> void:
	if not is_inside_tree():
		return
	var viewport := get_tree().root
	viewport.scaling_3d_scale = QUALITY_SCALES[graphics_quality]
	apply_antialiasing()


func get_quality_name(index: int = -1) -> String:
	return QUALITY_NAMES[graphics_quality if index < 0 else clampi(index, 0, 3)]


func get_device_description() -> String:
	var adapter := RenderingServer.get_video_adapter_name().strip_edges()
	if adapter.is_empty():
		adapter = OS.get_name()
	return "%s  ·  %d потоков CPU" % [adapter, OS.get_processor_count()]


func detect_recommended_quality() -> int:
	var processor_count := OS.get_processor_count()
	var memory_bytes := float(OS.get_memory_info().get("physical", 0))
	var memory_gb := memory_bytes / 1073741824.0
	var adapter := RenderingServer.get_video_adapter_name().to_lower()

	if (
		adapter.contains("llvmpipe")
		or adapter.contains("softpipe")
		or adapter.contains("software")
		or adapter.contains("swiftshader")
	):
		return 0

	if OS.has_feature("mobile"):
		if memory_gb > 0.0 and memory_gb < 4.0:
			return 0
		if processor_count >= 8 and memory_gb >= 8.0:
			return 2
		return 1

	var adapter_type := RenderingServer.get_video_adapter_type()
	if adapter_type == RenderingDevice.DEVICE_TYPE_DISCRETE_GPU:
		if processor_count >= 8 and (memory_gb <= 0.0 or memory_gb >= 8.0):
			return 3
		return 2
	if adapter_type == RenderingDevice.DEVICE_TYPE_INTEGRATED_GPU:
		return 2 if memory_gb >= 8.0 else 1
	return 1
