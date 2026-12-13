extends Control
## Bottom weapon bar with live 3D previews of every gun.
##
## Each slot renders its weapon scene in a small transparent SubViewport; the
## selected gun is drawn in full color, the rest are dimmed like silhouettes.
## Ammo is shown directly under each model. Reads state from WeaponInventory.

const SLOT_COUNT := 8
const VIEW_RESOLUTION := 192
const ICON_MARGIN := 1.14

var _inventory: Node
var _icon_size := 64.0
var _slot_gap := 6.0
var _margin := 16.0
var _ammo_height := 20.0
var _use_touch_events := true
var _views: Array[SubViewport] = []
var _views_built := false


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_STOP
	_use_touch_events = bool(ProjectSettings.get_setting(
		"input_devices/pointing/emulate_touch_from_mouse", true
	))
	get_viewport().size_changed.connect(_update_layout)
	_update_layout()


func setup(inventory: Node) -> void:
	_inventory = inventory
	if _inventory != null and _inventory.has_signal("changed"):
		if not _inventory.changed.is_connected(_on_inventory_changed):
			_inventory.changed.connect(_on_inventory_changed)
	_build_weapon_views()
	_update_layout()
	queue_redraw()


func _on_inventory_changed() -> void:
	queue_redraw()


func _update_layout() -> void:
	var viewport_size := get_viewport_rect().size
	if viewport_size.x <= 0.0 or viewport_size.y <= 0.0:
		return

	# Keep the row to the right of the joystick and left of the jump button.
	var short := minf(viewport_size.x, viewport_size.y)
	var joystick_radius := clampf(short * 0.155, 78.0, 132.0)
	_margin = clampf(short * 0.05, 16.0, 40.0)
	var jump_radius := clampf(short * 0.095, 48.0, 80.0)
	_slot_gap = clampf(short * 0.008, 4.0, 8.0)

	var start_x := _margin + joystick_radius * 2.0 + 12.0
	var end_x := viewport_size.x - _margin - jump_radius * 2.0 - 12.0
	var available := maxf(end_x - start_x, 8.0 * 34.0 + 7.0 * _slot_gap)
	_icon_size = clampf((available - 7.0 * _slot_gap) / 8.0, 34.0, 96.0)
	_ammo_height = clampf(short * 0.032, 18.0, 26.0)
	var row_width := 8.0 * _icon_size + 7.0 * _slot_gap

	position = Vector2(start_x, viewport_size.y - _margin - _icon_size - _ammo_height)
	size = Vector2(row_width, _icon_size + _ammo_height)
	queue_redraw()


func _draw() -> void:
	if _inventory == null:
		return

	var font := ThemeDB.fallback_font
	var active_index: int = int(_inventory.active_index)
	var stride := _icon_size + _slot_gap

	for i in SLOT_COUNT:
		var icon_rect := Rect2(i * stride, 0.0, _icon_size, _icon_size)
		var owned := false
		var active := false
		var infinite := false
		var ammo := 0

		if i < _inventory.slots.size():
			var slot: Dictionary = _inventory.slots[i]
			owned = bool(slot.get("owned", false))
			infinite = bool(slot.get("infinite", false))
			ammo = int(slot.get("ammo", 0))
			active = owned and i == active_index

		var background := Color(0.02, 0.03, 0.045, 0.38)
		if not owned:
			background = Color(0.012, 0.016, 0.025, 0.24)
		elif active:
			background = Color(0.05, 0.17, 0.21, 0.5)
		draw_rect(icon_rect, background, true)

		if i < _views.size():
			var tint := Color(1.0, 1.0, 1.0, 1.0)
			if not owned:
				tint = Color(0.13, 0.15, 0.19, 1.0)
			elif not active:
				tint = Color(0.36, 0.4, 0.48, 1.0)
			draw_texture_rect(
				_views[i].get_texture(),
				icon_rect.grow(-2.0),
				false,
				tint
			)

		if active:
			draw_rect(icon_rect.grow(-1.0), Color(0.4, 0.95, 1.0, 0.9), false, 2.0)

		var ammo_text := "—"
		if owned:
			ammo_text = "∞" if infinite else str(ammo)
		var ammo_size := int(clampf(_icon_size * 0.24, 13.0, 20.0))
		var ammo_width := font.get_string_size(
			ammo_text, HORIZONTAL_ALIGNMENT_LEFT, -1, ammo_size
		).x
		var ammo_color := Color(0.3, 0.34, 0.38, 0.7)
		if owned:
			ammo_color = Color(0.55, 0.92, 1.0, 0.95) if active else Color(0.7, 0.76, 0.82, 0.82)
		draw_string(
			font,
			Vector2(
				icon_rect.position.x + (_icon_size - ammo_width) * 0.5,
				_icon_size + _ammo_height - 5.0
			),
			ammo_text,
			HORIZONTAL_ALIGNMENT_LEFT,
			-1,
			ammo_size,
			ammo_color
		)


func _gui_input(event: InputEvent) -> void:
	if event is InputEventScreenTouch:
		if event.pressed:
			_select_at(event.position)
			accept_event()
	elif event is InputEventMouseButton and not _use_touch_events:
		if event.button_index == MOUSE_BUTTON_LEFT and event.pressed:
			_select_at(event.position)
			accept_event()


func _select_at(local_position: Vector2) -> void:
	if _inventory == null:
		return
	if local_position.y < 0.0 or local_position.y > _icon_size + _ammo_height:
		return
	var stride := _icon_size + _slot_gap
	var index := int(floor(local_position.x / stride))
	if index < 0 or index >= SLOT_COUNT:
		return
	if local_position.x - index * stride > _icon_size:
		return
	_inventory.equip_slot(index)


func _build_weapon_views() -> void:
	if _views_built or _inventory == null:
		return
	_views_built = true
	for i in SLOT_COUNT:
		if i >= _inventory.slots.size():
			break
		var slot: Dictionary = _inventory.slots[i]
		var scene: PackedScene = slot.get("scene")

		var view := SubViewport.new()
		view.name = "WeaponView%d" % i
		view.size = Vector2i(VIEW_RESOLUTION, VIEW_RESOLUTION)
		view.transparent_bg = true
		view.own_world_3d = true
		view.gui_disable_input = true
		view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
		add_child(view)
		_views.append(view)
		if scene != null:
			_populate_view(view, scene)

	# The models are static: render them for a few frames, then freeze.
	get_tree().create_timer(0.3).timeout.connect(_freeze_views)


func _populate_view(view: SubViewport, scene: PackedScene) -> void:
	var environment := Environment.new()
	environment.background_mode = Environment.BG_CLEAR_COLOR
	environment.background_color = Color(0.0, 0.0, 0.0, 0.0)
	environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	environment.ambient_light_color = Color(0.72, 0.8, 0.9)
	environment.ambient_light_energy = 0.75
	var world_env := WorldEnvironment.new()
	world_env.environment = environment
	view.add_child(world_env)

	var key_light := DirectionalLight3D.new()
	key_light.light_color = Color(0.92, 0.96, 1.0)
	key_light.light_energy = 1.5
	key_light.rotation_degrees = Vector3(-42, -35, 0)
	view.add_child(key_light)

	var rim_light := DirectionalLight3D.new()
	rim_light.light_color = Color(0.35, 0.65, 1.0)
	rim_light.light_energy = 0.8
	rim_light.rotation_degrees = Vector3(-12, 150, 0)
	view.add_child(rim_light)

	var weapon := scene.instantiate() as Node3D
	view.add_child(weapon)
	var bounds := _mesh_bounds(weapon)
	if bounds.size.length_squared() <= 0.000001:
		return

	var center := bounds.get_center()
	var max_dim := maxf(bounds.size.x, maxf(bounds.size.y, bounds.size.z))
	if max_dim < 0.001:
		max_dim = 1.0

	var camera := Camera3D.new()
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	camera.near = 0.01
	camera.far = 1000.0
	var eye_dir := Vector3(1.0, 0.5, 0.3).normalized()
	camera.position = center + eye_dir * max_dim * 4.0
	view.add_child(camera)
	camera.look_at(center, Vector3.UP)

	# Fit the orthographic frame to the model's projected screen bounds.
	var inverse := camera.global_transform.affine_inverse()
	var extent_x := 0.0
	var extent_y := 0.0
	for corner_index in 8:
		var corner := bounds.position + Vector3(
			bounds.size.x * float(corner_index & 1),
			bounds.size.y * float((corner_index >> 1) & 1),
			bounds.size.z * float((corner_index >> 2) & 1)
		)
		var projected := inverse * corner
		extent_x = maxf(extent_x, absf(projected.x))
		extent_y = maxf(extent_y, absf(projected.y))
	camera.size = maxf(extent_x, extent_y) * 2.0 * ICON_MARGIN


func _mesh_bounds(root: Node3D) -> AABB:
	var bounds := AABB()
	var first := true
	for child in root.find_children("*", "MeshInstance3D", true, false):
		var mesh_instance := child as MeshInstance3D
		if mesh_instance == null or mesh_instance.mesh == null:
			continue
		var box: AABB = mesh_instance.global_transform * mesh_instance.mesh.get_aabb()
		if first:
			bounds = box
			first = false
		else:
			bounds = bounds.merge(box)
	return bounds


func _freeze_views() -> void:
	# The previews are static 3D models. Keep the last rendered texture and stop
	# rendering those eight sub-viewports every frame.
	for view in _views:
		view.render_target_update_mode = SubViewport.UPDATE_DISABLED
