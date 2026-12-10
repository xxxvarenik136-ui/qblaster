extends SceneTree

## Generates one editable weapon scene per KayKit blaster.
## Each scene contains: Model (glb instance), Grip, Muzzle and Up markers.
## Adjust the markers visually later; the Player aligns the gun from them.
##
## Run: godot --headless --path . --script res://tools/build_weapon_scenes.gd

const WEAPON_DIR := "res://scenes/weapons"
const LETTERS := "abcdefghijklmn"

# Validated marker positions for Blaster B (local to the weapon scene root).
const SPECIAL_MARKERS := {
	"b": {
		"Grip": Vector3(-0.15, -0.1, -0.22),
		"Muzzle": Vector3(-0.15, 0.0, 0.055),
		"Up": Vector3(-0.15, 0.143, -0.15),
	},
}


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(WEAPON_DIR))
	for letter in LETTERS:
		await _build_weapon(letter)
	quit()


func _build_weapon(letter: String) -> void:
	var path := "%s/blaster_%s.tscn" % [WEAPON_DIR, letter]
	if FileAccess.file_exists(path):
		print("exists, skipped ", path)
		return

	var glb_path := "res://blastersModel/Models/GLTF format/blaster%s.glb" % letter.to_upper()
	var scene: PackedScene = load(glb_path)
	if scene == null:
		push_error("Missing " + glb_path)
		return

	var root := Node3D.new()
	root.name = "Blaster" + letter.to_upper()
	get_root().add_child(root)

	var model := scene.instantiate()
	model.name = "Model"
	root.add_child(model)
	model.owner = root

	await process_frame

	var markers: Dictionary = SPECIAL_MARKERS.get(letter, _auto_markers(root, model))
	for marker_name in ["Grip", "Muzzle", "Up"]:
		var marker := Marker3D.new()
		marker.name = marker_name
		marker.position = markers[marker_name]
		root.add_child(marker)
		marker.owner = root

	var packed := PackedScene.new()
	var pack_error := packed.pack(root)
	if pack_error != OK:
		push_error("Could not pack %s: %s" % [letter, error_string(pack_error)])
		root.queue_free()
		return

	var save_error := ResourceSaver.save(packed, path)
	if save_error != OK:
		push_error("Could not save %s: %s" % [path, error_string(save_error)])
	else:
		print("saved ", path, "  grip=", markers["Grip"], " muzzle=", markers["Muzzle"])

	root.queue_free()
	await process_frame


func _auto_markers(root: Node3D, model: Node3D) -> Dictionary:
	var box := AABB()
	var has_box := false
	for mesh in model.find_children("*", "MeshInstance3D", true, false):
		var mesh_instance := mesh as MeshInstance3D
		var to_root: Transform3D = root.global_transform.affine_inverse() * mesh_instance.global_transform
		var mesh_box: AABB = to_root * mesh_instance.get_aabb()
		if has_box:
			box = box.merge(mesh_box)
		else:
			box = mesh_box
			has_box = true

	if not has_box:
		return {
			"Grip": Vector3(0, -0.1, -0.2),
			"Muzzle": Vector3(0, 0, 0.2),
			"Up": Vector3(0, 0.15, 0),
		}

	var center := box.get_center()
	var size := box.size
	return {
		# Rough starting points; the user is expected to place these on the model.
		"Grip": Vector3(center.x, box.position.y + size.y * 0.25, center.z - size.z * 0.25),
		"Muzzle": Vector3(center.x, center.y, box.end.z),
		"Up": Vector3(center.x, box.end.y, center.z),
	}
