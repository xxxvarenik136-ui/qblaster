extends SceneTree
## Builds scenes/levels/arena_bits.tscn from the KayKit Prototype Bits pack.

const FLOOR := preload("res://KayKit_Prototype_Bits_1.1_FREE/Assets/gltf/Floor.gltf")
const WALL := preload("res://KayKit_Prototype_Bits_1.1_FREE/Assets/gltf/Wall.gltf")
const WALL_DECORATED := preload("res://KayKit_Prototype_Bits_1.1_FREE/Assets/gltf/Wall_Decorated.gltf")
const PILLAR_B := preload("res://KayKit_Prototype_Bits_1.1_FREE/Assets/gltf/Pillar_B.gltf")
const CUBE_SMALL := preload("res://KayKit_Prototype_Bits_1.1_FREE/Assets/gltf/Primitive_Cube_Small.gltf")
const PALLET := preload("res://KayKit_Prototype_Bits_1.1_FREE/Assets/gltf/Pallet_Small_Decorated_A.gltf")
const PICKUP_A := preload("res://scenes/pickups/weapon_pickup_a.tscn")
const PICKUP_C := preload("res://scenes/pickups/weapon_pickup_c.tscn")
const FLOOR_SHADOWS := preload("res://scripts/level/floor_shadows.gd")


func _initialize() -> void:
	var root := Node3D.new()
	root.name = "ArenaBits"

	_add_environment(root)
	_add_camera_ceiling(root)
	_add_floor(root)
	_add_walls(root)
	_add_pillar(root, "PillarNW", Vector3(-7.0, 0.0, -7.0))
	_add_pillar(root, "PillarNE", Vector3(7.0, 0.0, -7.0))
	_add_pillar(root, "PillarSW", Vector3(-7.0, 0.0, 7.0))
	_add_pillar(root, "PillarSE", Vector3(7.0, 0.0, 7.0))

	_add_cube(root, "CubeNW", Vector3(-6.0, 0.0, -4.5))
	_add_cube(root, "CubeNE", Vector3(6.0, 0.0, -4.5))
	_add_cube(root, "CubeSW", Vector3(-6.0, 0.0, 5.0))
	_add_cube(root, "CubeSE", Vector3(6.0, 0.0, 5.0))

	_add_pallet(root, "PalletNW", Vector3(-3.5, 0.0, -7.0))
	_add_pallet(root, "PalletNE", Vector3(3.5, 0.0, -7.0))
	_add_pallet(root, "PalletSW", Vector3(-8.2, 0.0, 2.5))
	_add_pallet(root, "PalletSE", Vector3(8.2, 0.0, 2.5))

	var pickup_a := PICKUP_A.instantiate() as Node3D
	pickup_a.position = Vector3(3.6, 0.0, 4.0)
	root.add_child(pickup_a)
	pickup_a.owner = root

	var pickup_c := PICKUP_C.instantiate() as Node3D
	pickup_c.position = Vector3(-3.6, 0.0, 4.0)
	root.add_child(pickup_c)
	pickup_c.owner = root

	var spawn := Marker3D.new()
	spawn.name = "Spawn"
	spawn.position = Vector3(0.0, 0.0, 6.0)
	root.add_child(spawn)
	spawn.owner = root

	var packed := PackedScene.new()
	var error := packed.pack(root)
	if error != OK:
		push_error("Could not pack arena: %s" % error)
		quit()
		return
	error = ResourceSaver.save(packed, "res://scenes/levels/arena_bits.tscn")
	print("saved arena_bits.tscn: ", error)
	quit()


func _add_environment(root: Node3D) -> void:
	var environment := Environment.new()
	environment.background_mode = Environment.BG_COLOR
	environment.background_color = Color(0.025, 0.035, 0.055, 1.0)
	environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	environment.ambient_light_color = Color(0.55, 0.66, 0.82, 1.0)
	environment.ambient_light_energy = 0.9
	var world_env := WorldEnvironment.new()
	world_env.name = "WorldEnvironment"
	world_env.environment = environment
	root.add_child(world_env)
	world_env.owner = root

	var sun := DirectionalLight3D.new()
	sun.name = "Sun"
	sun.rotation_degrees = Vector3(-48.0, -35.0, 0.0)
	sun.light_color = Color(1.0, 0.95, 0.82, 1.0)
	sun.light_energy = 1.35
	sun.directional_shadow_mode = 1
	sun.shadow_enabled = true
	root.add_child(sun)
	sun.owner = root

	var cyan_light := OmniLight3D.new()
	cyan_light.name = "CyanLight"
	cyan_light.position = Vector3(-6.0, 3.3, -6.0)
	cyan_light.light_color = Color(0.3, 0.75, 1.0, 1.0)
	cyan_light.light_energy = 1.1
	cyan_light.omni_range = 8.0
	root.add_child(cyan_light)
	cyan_light.owner = root

	var warm_light := OmniLight3D.new()
	warm_light.name = "WarmLight"
	warm_light.position = Vector3(6.0, 3.3, 5.5)
	warm_light.light_color = Color(1.0, 0.55, 0.25, 1.0)
	warm_light.light_energy = 1.0
	warm_light.omni_range = 8.0
	root.add_child(warm_light)
	warm_light.owner = root


func _add_camera_ceiling(root: Node3D) -> void:
	# Invisible lid for the camera only (layer 3): it keeps the third-person
	# camera below the tops of walls that are taller than the character.
	# Bullets (mask 2) and the player ignore it.
	var body := StaticBody3D.new()
	body.name = "CameraCeiling"
	body.collision_layer = 4
	body.collision_mask = 0
	root.add_child(body)
	body.owner = root

	var shape := BoxShape3D.new()
	shape.size = Vector3(60.0, 0.2, 60.0)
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
	floor_body.set_script(FLOOR_SHADOWS)
	root.add_child(floor_body)
	floor_body.owner = root

	var floor_shape := BoxShape3D.new()
	floor_shape.size = Vector3(20.0, 0.5, 20.0)
	var collision := CollisionShape3D.new()
	collision.name = "Collision"
	collision.position = Vector3(0.0, -0.25, 0.0)
	collision.shape = floor_shape
	floor_body.add_child(collision)
	collision.owner = root

	for ix in 5:
		for iz in 5:
			var tile := FLOOR.instantiate() as Node3D
			tile.name = "Floor_%d_%d" % [ix, iz]
			tile.position = Vector3(-8.0 + ix * 4.0, -0.5, -8.0 + iz * 4.0)
			floor_body.add_child(tile)
			tile.owner = root


func _add_walls(root: Node3D) -> void:
	_add_wall_side(root, "WallsNorth", "north", -10.0, 0.0, [1, 2, 3])
	_add_wall_side(root, "WallsSouth", "south", 10.0, PI, [0, 4])
	_add_wall_side(root, "WallsEast", "east", 10.0, -PI * 0.5, [2])
	_add_wall_side(root, "WallsWest", "west", -10.0, PI * 0.5, [2])


func _add_wall_side(
	root: Node3D,
	body_name: String,
	side: String,
	offset: float,
	angle: float,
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
	for i in 5:
		var scene: PackedScene = WALL_DECORATED if i in decorated_indices else WALL
		var wall := scene.instantiate() as Node3D
		wall.name = "Wall_%d" % i
		var position := Vector3.ZERO
		if side == "north" or side == "south":
			position = Vector3(-8.0 + i * 4.0, 0.0, offset)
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


func _add_pillar(root: Node3D, name: String, position: Vector3) -> void:
	_add_prop(
		root, name, PILLAR_B, position,
		BoxShape3D.new(), Vector3(1.0, 4.1, 1.0), Vector3(0.0, 2.05, 0.0)
	)


func _add_cube(root: Node3D, name: String, position: Vector3) -> void:
	_add_prop(
		root, name, CUBE_SMALL, position,
		BoxShape3D.new(), Vector3(2.0, 2.0, 2.0), Vector3(0.0, 1.0, 0.0)
	)


func _add_pallet(root: Node3D, name: String, position: Vector3) -> void:
	_add_prop(
		root, name, PALLET, position,
		BoxShape3D.new(), Vector3(2.0, 1.5, 2.0), Vector3(0.0, 0.75, 0.0)
	)


func _add_prop(
	root: Node3D,
	name: String,
	scene: PackedScene,
	position: Vector3,
	shape: BoxShape3D,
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

	shape.size = shape_size
	var collision := CollisionShape3D.new()
	collision.position = shape_offset
	collision.shape = shape
	body.add_child(collision)
	collision.owner = root
