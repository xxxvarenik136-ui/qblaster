extends SceneTree
## Builds the playable arsenal gallery: scenes/arsenal.tscn.
## Same KayKit Prototype Bits assets as the gameplay arena, but a wider hall
## with eight shootable targets and a weapon pedestal in front of every target.

const FLOOR := preload("res://KayKit_Prototype_Bits_1.1_FREE/Assets/gltf/Floor.gltf")
const WALL := preload("res://KayKit_Prototype_Bits_1.1_FREE/Assets/gltf/Wall.gltf")
const WALL_DECORATED := preload("res://KayKit_Prototype_Bits_1.1_FREE/Assets/gltf/Wall_Decorated.gltf")
const PILLAR_B := preload("res://KayKit_Prototype_Bits_1.1_FREE/Assets/gltf/Pillar_B.gltf")
const CUBE_SMALL := preload("res://KayKit_Prototype_Bits_1.1_FREE/Assets/gltf/Primitive_Cube_Small.gltf")
const PALLET := preload("res://KayKit_Prototype_Bits_1.1_FREE/Assets/gltf/Pallet_Small_Decorated_A.gltf")
const TARGET_SCENE := preload("res://scenes/arsenal/target.tscn")
const PICKUP_SCRIPT := preload("res://scripts/arsenal/arsenal_pickup.gd")
const PLAYER_SCENE := preload("res://scenes/player/player.tscn")
const MOBILE_CONTROLS_SCRIPT := preload("res://scripts/ui/mobile_controls.gd")
const CROSSHAIR_SCRIPT := preload("res://scripts/ui/crosshair.gd")
const HOTBAR_SCRIPT := preload("res://scripts/ui/weapon_hotbar.gd")
const HEALTH_BAR_SCRIPT := preload("res://scripts/ui/health_bar.gd")
const DEATH_TIMER_SCRIPT := preload("res://scripts/ui/death_timer.gd")
const LOW_HEALTH_VIGNETTE_SCRIPT := preload("res://scripts/ui/low_health_vignette.gd")
const FLOOR_SHADOWS_SCRIPT := preload("res://scripts/level/floor_shadows.gd")
const WEAPONS := [
	preload("res://scenes/weapons/blaster_b.tscn"),
	preload("res://scenes/weapons/blaster_a.tscn"),
	preload("res://scenes/weapons/blaster_c.tscn"),
]
const WEAPON_IDS := ["b", "a", "c"]
const WEAPON_LETTERS := ["B", "A", "C"]
const WEAPON_SCALES := [2.5, 1.95, 1.95]
const WEAPON_COLORS := [
	Color(0.16, 0.78, 1.0),
	Color(1.0, 0.7, 0.16),
	Color(0.36, 1.0, 0.46),
]
const EMPTY_COLOR := Color(0.2, 0.36, 0.46)
const UI_FONT := preload("res://assets/fonts/RussoOne-Regular.ttf")

const HALF_X := 16.0
const HALF_Z := 10.0
const SLOT_XS := [-14.0, -10.0, -6.0, -2.0, 2.0, 6.0, 10.0, 14.0]
const TARGET_Z := -9.72
const TARGET_Y := 2.4
const PEDESTAL_Z := -7.0
const SPAWN_POSITION := Vector3(0.0, 0.0, 6.0)


func _initialize() -> void:
	var root := Node3D.new()
	root.name = "Arsenal"
	root.set_script(load("res://scripts/ui/arsenal.gd"))

	_add_environment(root)
	_add_ceiling(root)
	_add_camera_ceiling(root)
	_add_floor(root)
	_add_walls(root)
	_add_pillars(root)
	_add_props(root)
	_add_displays(root)
	_add_player(root)
	_add_hud(root)

	var packed := PackedScene.new()
	var error := packed.pack(root)
	if error != OK:
		push_error("Could not pack arsenal: %s" % error)
		quit(1)
		return
	error = ResourceSaver.save(packed, "res://scenes/arsenal.tscn")
	print("saved arsenal.tscn: ", error)
	quit(0 if error == OK else 1)


func _add_environment(root: Node3D) -> void:
	var environment := Environment.new()
	environment.background_mode = Environment.BG_COLOR
	environment.background_color = Color(0.025, 0.035, 0.055, 1.0)
	environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	environment.ambient_light_color = Color(0.6, 0.7, 0.86, 1.0)
	environment.ambient_light_energy = 1.12
	var world_env := WorldEnvironment.new()
	world_env.name = "WorldEnvironment"
	world_env.environment = environment
	root.add_child(world_env)
	world_env.owner = root

	var sun := DirectionalLight3D.new()
	sun.name = "Sun"
	sun.rotation_degrees = Vector3(-48.0, -35.0, 0.0)
	sun.light_color = Color(1.0, 0.95, 0.82, 1.0)
	sun.light_energy = 1.3
	sun.directional_shadow_mode = 1
	sun.shadow_enabled = true
	root.add_child(sun)
	sun.owner = root

	var cyan_light := OmniLight3D.new()
	cyan_light.name = "CyanLight"
	cyan_light.position = Vector3(-11.0, 4.2, 5.0)
	cyan_light.light_color = Color(0.3, 0.75, 1.0, 1.0)
	cyan_light.light_energy = 1.25
	cyan_light.omni_range = 18.0
	root.add_child(cyan_light)
	cyan_light.owner = root

	var warm_light := OmniLight3D.new()
	warm_light.name = "WarmLight"
	warm_light.position = Vector3(11.0, 4.2, 5.0)
	warm_light.light_color = Color(1.0, 0.55, 0.25, 1.0)
	warm_light.light_energy = 1.0
	warm_light.omni_range = 18.0
	root.add_child(warm_light)
	warm_light.owner = root

	for side in [-1.0, 1.0]:
		var target_light := OmniLight3D.new()
		target_light.name = "TargetLight" + ("West" if side < 0.0 else "East")
		target_light.position = Vector3(side * 8.0, 3.6, -6.0)
		target_light.light_color = Color(0.86, 0.92, 1.0, 1.0)
		target_light.light_energy = 1.35
		target_light.omni_range = 14.0
		root.add_child(target_light)
		target_light.owner = root

	var center_fill := OmniLight3D.new()
	center_fill.name = "CenterFill"
	center_fill.position = Vector3(0.0, 3.4, 2.5)
	center_fill.light_color = Color(1.0, 0.94, 0.84, 1.0)
	center_fill.light_energy = 1.15
	center_fill.omni_range = 20.0
	root.add_child(center_fill)
	center_fill.owner = root


func _add_ceiling(root: Node3D) -> void:
	var ceiling_material := StandardMaterial3D.new()
	ceiling_material.albedo_color = Color(0.035, 0.045, 0.06, 1.0)
	ceiling_material.roughness = 0.9

	var panel_material := StandardMaterial3D.new()
	panel_material.albedo_color = Color(0.2, 0.3, 0.38, 1.0)
	panel_material.emission_enabled = true
	panel_material.emission = Color(0.34, 0.56, 0.72, 1.0)
	panel_material.emission_energy_multiplier = 1.25

	var body := MeshInstance3D.new()
	body.name = "Ceiling"
	var ceiling_mesh := BoxMesh.new()
	ceiling_mesh.size = Vector3(36.0, 0.2, 24.0)
	body.mesh = ceiling_mesh
	body.position = Vector3(0.0, 5.7, 0.0)
	body.material_override = ceiling_material
	body.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	root.add_child(body)
	body.owner = root

	var panel_mesh := BoxMesh.new()
	panel_mesh.size = Vector3(2.4, 0.06, 0.6)
	for ix in 3:
		for iz in 2:
			var panel := MeshInstance3D.new()
			panel.name = "CeilingPanel_%d_%d" % [ix, iz]
			panel.mesh = panel_mesh
			panel.position = Vector3(-9.0 + ix * 9.0, 5.56, -3.5 + iz * 7.0)
			panel.material_override = panel_material
			panel.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			root.add_child(panel)
			panel.owner = root


func _add_camera_ceiling(root: Node3D) -> void:
	var body := StaticBody3D.new()
	body.name = "CameraCeiling"
	body.collision_layer = 4
	body.collision_mask = 0
	root.add_child(body)
	body.owner = root

	var shape := BoxShape3D.new()
	shape.size = Vector3(80.0, 0.2, 80.0)
	var collision := CollisionShape3D.new()
	collision.name = "Collision"
	collision.position = Vector3(0.0, 3.9, 0.0)
	collision.shape = shape
	body.add_child(collision)
	collision.owner = root


func _add_floor(root: Node3D) -> void:
	var floor_body := StaticBody3D.new()
	floor_body.name = "Floor"
	floor_body.collision_layer = 2
	floor_body.collision_mask = 1
	floor_body.set_script(FLOOR_SHADOWS_SCRIPT)
	root.add_child(floor_body)
	floor_body.owner = root

	var floor_shape := BoxShape3D.new()
	floor_shape.size = Vector3(HALF_X * 2.0, 0.5, HALF_Z * 2.0)
	var collision := CollisionShape3D.new()
	collision.name = "Collision"
	collision.position = Vector3(0.0, -0.25, 0.0)
	collision.shape = floor_shape
	floor_body.add_child(collision)
	collision.owner = root

	for ix in 8:
		for iz in 5:
			var tile := FLOOR.instantiate() as Node3D
			tile.name = "Floor_%d_%d" % [ix, iz]
			tile.position = Vector3(-14.0 + ix * 4.0, -0.5, -8.0 + iz * 4.0)
			floor_body.add_child(tile)
			tile.owner = root


func _add_walls(root: Node3D) -> void:
	# Plain walls keep the eight numbered targets as the only targets in the hall.
	_add_wall_side(root, "WallsNorth", "north", -10.0, 0.0, 8, [])
	_add_wall_side(root, "WallsSouth", "south", 10.0, PI, 8, [])
	_add_wall_side(root, "WallsEast", "east", 16.0, -PI * 0.5, 5, [])
	_add_wall_side(root, "WallsWest", "west", -16.0, PI * 0.5, 5, [])


func _add_wall_side(
	root: Node3D,
	body_name: String,
	side: String,
	offset: float,
	angle: float,
	count: int,
	decorated_indices: Array
) -> void:
	var body := StaticBody3D.new()
	body.name = body_name
	body.collision_layer = 2
	body.collision_mask = 1
	body.add_to_group("bullet_decal")
	root.add_child(body)
	body.owner = root

	var wall_shape := BoxShape3D.new()
	wall_shape.size = Vector3(4.0, 4.0, 0.53)
	for i in count:
		var scene: PackedScene = WALL_DECORATED if i in decorated_indices else WALL
		var wall := scene.instantiate() as Node3D
		wall.name = "Wall_%d" % i
		var position := Vector3.ZERO
		if side == "north" or side == "south":
			position = Vector3(-14.0 + i * 4.0, 0.0, offset)
		else:
			position = Vector3(offset, 0.0, -8.0 + i * 4.0)
		wall.position = position
		wall.rotation.y = angle
		body.add_child(wall)
		wall.owner = root

		var collision := CollisionShape3D.new()
		collision.position = position + Vector3(0.0, 2.0, 0.0)
		collision.rotation.y = angle
		collision.shape = wall_shape
		body.add_child(collision)
		collision.owner = root


func _add_pillars(root: Node3D) -> void:
	_add_prop(
		root, "PillarSW", PILLAR_B, Vector3(-15.0, 0.0, 8.5),
		Vector3(1.0, 4.1, 1.0), Vector3(0.0, 2.05, 0.0)
	)
	_add_prop(
		root, "PillarSE", PILLAR_B, Vector3(15.0, 0.0, 8.5),
		Vector3(1.0, 4.1, 1.0), Vector3(0.0, 2.05, 0.0)
	)


func _add_props(root: Node3D) -> void:
	_add_prop(
		root, "CubeSW", CUBE_SMALL, Vector3(-14.0, 0.0, 4.0),
		Vector3(2.0, 2.0, 2.0), Vector3(0.0, 1.0, 0.0)
	)
	_add_prop(
		root, "CubeSE", CUBE_SMALL, Vector3(14.0, 0.0, 4.0),
		Vector3(2.0, 2.0, 2.0), Vector3(0.0, 1.0, 0.0)
	)
	_add_prop(
		root, "PalletSW", PALLET, Vector3(-9.0, 0.0, 8.3),
		Vector3(2.0, 1.5, 2.0), Vector3(0.0, 0.75, 0.0)
	)
	_add_prop(
		root, "PalletSE", PALLET, Vector3(9.0, 0.0, 8.3),
		Vector3(2.0, 1.5, 2.0), Vector3(0.0, 0.75, 0.0)
	)

	var spawn := Marker3D.new()
	spawn.name = "Spawn"
	spawn.position = SPAWN_POSITION
	root.add_child(spawn)
	spawn.owner = root


func _add_displays(root: Node3D) -> void:
	var base_material := _metal_material(Color(0.05, 0.07, 0.095), 0.75, 0.3)
	var column_material := _metal_material(Color(0.09, 0.12, 0.16), 0.6, 0.36)
	var ring_materials := []
	for color in WEAPON_COLORS:
		ring_materials.append(_glow_material(color, 2.8))
	ring_materials.append(_glow_material(EMPTY_COLOR, 1.1))

	var base_mesh := CylinderMesh.new()
	base_mesh.top_radius = 0.68
	base_mesh.bottom_radius = 0.78
	base_mesh.height = 0.16
	base_mesh.radial_segments = 32
	base_mesh.rings = 1
	var ring_mesh := TorusMesh.new()
	ring_mesh.inner_radius = 0.6
	ring_mesh.outer_radius = 0.7
	ring_mesh.rings = 32
	ring_mesh.ring_segments = 10
	var column_mesh := CylinderMesh.new()
	column_mesh.top_radius = 0.16
	column_mesh.bottom_radius = 0.26
	column_mesh.height = 0.92
	column_mesh.radial_segments = 24
	column_mesh.rings = 1
	var top_mesh := CylinderMesh.new()
	top_mesh.top_radius = 0.38
	top_mesh.bottom_radius = 0.4
	top_mesh.height = 0.07
	top_mesh.radial_segments = 32
	top_mesh.rings = 1

	var displays := Node3D.new()
	displays.name = "Displays"
	root.add_child(displays)
	displays.owner = root

	for i in SLOT_XS.size():
		var armed := i < WEAPONS.size()
		var accent: Color = WEAPON_COLORS[i] if armed else EMPTY_COLOR

		var display := Node3D.new()
		display.name = "Display%02d" % (i + 1)
		display.position = Vector3(SLOT_XS[i], 0.0, 0.0)
		displays.add_child(display)
		display.owner = root

		var target := TARGET_SCENE.instantiate() as Node3D
		target.name = "Target"
		target.set("slot_number", i + 1)
		target.position = Vector3(0.0, TARGET_Y, TARGET_Z)
		display.add_child(target)
		target.owner = root

		var pedestal := Node3D.new()
		pedestal.name = "Pedestal"
		pedestal.position = Vector3(0.0, 0.0, PEDESTAL_Z)
		pedestal.scale = Vector3.ONE * 1.3
		display.add_child(pedestal)
		pedestal.owner = root

		var base := MeshInstance3D.new()
		base.name = "Base"
		base.position = Vector3(0.0, 0.08, 0.0)
		base.mesh = base_mesh
		base.material_override = base_material
		pedestal.add_child(base)
		base.owner = root

		var ring := MeshInstance3D.new()
		ring.name = "Ring"
		ring.position = Vector3(0.0, 0.17, 0.0)
		ring.mesh = ring_mesh
		ring.material_override = ring_materials[i] if armed else ring_materials[3]
		pedestal.add_child(ring)
		ring.owner = root

		var column := MeshInstance3D.new()
		column.name = "Column"
		column.position = Vector3(0.0, 0.62, 0.0)
		column.mesh = column_mesh
		column.material_override = column_material
		pedestal.add_child(column)
		column.owner = root

		var top := MeshInstance3D.new()
		top.name = "Top"
		top.position = Vector3(0.0, 1.11, 0.0)
		top.mesh = top_mesh
		top.material_override = column_material
		pedestal.add_child(top)
		top.owner = root

		var slot_label := _make_label("%02d" % (i + 1), 0.0045, Color(0.62, 0.8, 0.88))
		slot_label.name = "SlotNumber"
		slot_label.position = Vector3(0.0, 0.24, 0.74)
		slot_label.font_size = 56
		pedestal.add_child(slot_label)
		slot_label.owner = root

		var body := StaticBody3D.new()
		body.name = "Body"
		body.collision_layer = 2
		body.collision_mask = 1
		var body_shape := CylinderShape3D.new()
		body_shape.radius = 0.82
		body_shape.height = 1.4
		var body_collision := CollisionShape3D.new()
		body_collision.name = "Shape"
		body_collision.position = Vector3(0.0, 0.7, 0.0)
		body_collision.shape = body_shape
		body.add_child(body_collision)
		pedestal.add_child(body)
		body.owner = root
		body_collision.owner = root

		if armed:
			var letter := _make_label(WEAPON_LETTERS[i], 0.0065, accent)
			letter.name = "WeaponLetter"
			letter.position = Vector3(0.0, 0.72, 0.82)
			letter.font_size = 110
			pedestal.add_child(letter)
			letter.owner = root

			var weapon := WEAPONS[i].instantiate() as Node3D
			weapon.name = "Weapon"
			weapon.position = Vector3(0.0, 1.34, 0.0)
			weapon.rotation.y = PI * 0.5
			weapon.scale = Vector3.ONE * WEAPON_SCALES[i]
			pedestal.add_child(weapon)
			weapon.owner = root

			var light := OmniLight3D.new()
			light.name = "WeaponLight"
			light.position = Vector3(0.0, 1.9, 0.35)
			light.light_color = accent
			light.light_energy = 0.7
			light.omni_range = 3.0
			pedestal.add_child(light)
			light.owner = root

			var trigger := Area3D.new()
			trigger.name = "PickupTrigger"
			trigger.collision_layer = 0
			trigger.collision_mask = 1
			trigger.monitorable = false
			trigger.set_script(PICKUP_SCRIPT)
			trigger.set("weapon_id", WEAPON_IDS[i])
			trigger.set("ammo", 30)
			trigger.set("weapon_path", NodePath("../Weapon"))
			trigger.set("letter_path", NodePath("../WeaponLetter"))
			trigger.set("light_path", NodePath("../WeaponLight"))
			var trigger_shape := CylinderShape3D.new()
			trigger_shape.radius = 1.25
			trigger_shape.height = 2.4
			var trigger_collision := CollisionShape3D.new()
			trigger_collision.name = "Shape"
			trigger_collision.position = Vector3(0.0, 1.2, 0.0)
			trigger_collision.shape = trigger_shape
			trigger.add_child(trigger_collision)
			pedestal.add_child(trigger)
			trigger.owner = root
			trigger_collision.owner = root


func _add_player(root: Node3D) -> void:
	var player := PLAYER_SCENE.instantiate() as CharacterBody3D
	player.name = "Player"
	player.position = SPAWN_POSITION
	root.add_child(player)
	player.owner = root

	var death_camera := Camera3D.new()
	death_camera.name = "DeathCamera"
	death_camera.position = Vector3(0.0, 7.5, 13.0)
	death_camera.fov = 68.0
	death_camera.near = 0.05
	death_camera.far = 100.0
	death_camera.current = false
	root.add_child(death_camera)
	death_camera.owner = root


func _add_hud(root: Node3D) -> void:
	var hud := CanvasLayer.new()
	hud.name = "HUD"
	hud.layer = 1
	root.add_child(hud)
	hud.owner = root

	var vignette := ColorRect.new()
	vignette.name = "LowHealthVignette"
	_fill_screen(vignette)
	vignette.set_script(LOW_HEALTH_VIGNETTE_SCRIPT)
	hud.add_child(vignette)
	vignette.owner = root

	var controls := Control.new()
	controls.name = "MobileControls"
	_fill_screen(controls)
	controls.set_script(MOBILE_CONTROLS_SCRIPT)
	hud.add_child(controls)
	controls.owner = root

	var crosshair := Control.new()
	crosshair.name = "Crosshair"
	_fill_screen(crosshair)
	crosshair.set_script(CROSSHAIR_SCRIPT)
	hud.add_child(crosshair)
	crosshair.owner = root

	var hotbar := Control.new()
	hotbar.name = "WeaponHotbar"
	hotbar.layout_mode = 3
	hotbar.anchors_preset = 0
	hotbar.set_script(HOTBAR_SCRIPT)
	hud.add_child(hotbar)
	hotbar.owner = root

	var health_bar := Control.new()
	health_bar.name = "HealthBar"
	health_bar.layout_mode = 3
	health_bar.anchors_preset = 0
	health_bar.offset_left = 20.0
	health_bar.offset_top = 20.0
	health_bar.offset_right = 290.0
	health_bar.offset_bottom = 76.0
	health_bar.mouse_filter = Control.MOUSE_FILTER_IGNORE
	health_bar.set_script(HEALTH_BAR_SCRIPT)
	hud.add_child(health_bar)
	health_bar.owner = root

	var death_overlay := CanvasLayer.new()
	death_overlay.name = "DeathOverlay"
	death_overlay.layer = 2
	root.add_child(death_overlay)
	death_overlay.owner = root

	var death_timer := Control.new()
	death_timer.name = "DeathTimer"
	_fill_screen(death_timer)
	death_timer.set_script(DEATH_TIMER_SCRIPT)
	death_overlay.add_child(death_timer)
	death_timer.owner = root


static func _fill_screen(control: Control) -> void:
	control.layout_mode = 3
	control.anchor_right = 1.0
	control.anchor_bottom = 1.0
	control.grow_horizontal = Control.GROW_DIRECTION_BOTH
	control.grow_vertical = Control.GROW_DIRECTION_BOTH
	control.mouse_filter = Control.MOUSE_FILTER_IGNORE


func _make_label(text: String, pixel_size: float, color: Color) -> Label3D:
	var label := Label3D.new()
	label.text = text
	label.font = UI_FONT
	label.pixel_size = pixel_size
	label.modulate = color
	label.outline_modulate = Color(0.01, 0.03, 0.05, 0.95)
	label.outline_size = 14
	label.shaded = false
	label.double_sided = true
	return label


func _metal_material(color: Color, metallic: float, roughness: float) -> StandardMaterial3D:
	var material := StandardMaterial3D.new()
	material.albedo_color = color
	material.metallic = metallic
	material.roughness = roughness
	return material


func _glow_material(color: Color, energy: float) -> StandardMaterial3D:
	var material := StandardMaterial3D.new()
	material.albedo_color = Color(color.r * 0.2, color.g * 0.2, color.b * 0.2, 1.0)
	material.emission_enabled = true
	material.emission = color
	material.emission_energy_multiplier = energy
	material.roughness = 0.3
	return material


func _add_prop(
	root: Node3D,
	name: String,
	scene: PackedScene,
	position: Vector3,
	shape_size: Vector3,
	shape_offset: Vector3
) -> void:
	var body := StaticBody3D.new()
	body.name = name
	body.position = position
	body.collision_layer = 2
	body.collision_mask = 1
	root.add_child(body)
	body.owner = root

	var mesh := scene.instantiate() as Node3D
	body.add_child(mesh)
	mesh.owner = root

	var shape := BoxShape3D.new()
	shape.size = shape_size
	var collision := CollisionShape3D.new()
	collision.position = shape_offset
	collision.shape = shape
	body.add_child(collision)
	collision.owner = root
