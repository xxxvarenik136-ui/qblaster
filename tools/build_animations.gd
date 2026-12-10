extends SceneTree

## Builds a single AnimationLibrary from the KayKit Rig_Medium animation files.
## Run: godot --headless --path . --script res://tools/build_animations.gd

const OUTPUT_PATH := "res://assets/player_animations.res"

const SOURCES := {
	"res://KayKit_Character_Animations_1.1/Animations/gltf/Rig_Medium/Rig_Medium_General.glb": [
		"Idle_A",
	],
	"res://KayKit_Character_Animations_1.1/Animations/gltf/Rig_Medium/Rig_Medium_MovementBasic.glb": [
		"Walking_A",
		"Running_A",
		"Jump_Start",
		"Jump_Idle",
		"Jump_Land",
	],
	"res://KayKit_Character_Animations_1.1/Animations/gltf/Rig_Medium/Rig_Medium_MovementAdvanced.glb": [
		"Walking_Backwards",
		"Running_Strafe_Left",
		"Running_Strafe_Right",
	],
}

const LOOPING := [
	"Idle_A",
	"Walking_A",
	"Running_A",
	"Jump_Idle",
	"Walking_Backwards",
	"Running_Strafe_Left",
	"Running_Strafe_Right",
]


func _initialize() -> void:
	var library := AnimationLibrary.new()

	for path: String in SOURCES:
		var scene: PackedScene = load(path)
		if scene == null:
			push_error("Could not load " + path)
			continue
		var instance := scene.instantiate()
		var source: AnimationPlayer = instance.find_child("AnimationPlayer", true, false)
		if source == null:
			push_error("No AnimationPlayer in " + path)
			instance.free()
			continue

		for animation_name: String in SOURCES[path]:
			var animation := source.get_animation(animation_name)
			if animation == null:
				push_error("Missing animation %s in %s" % [animation_name, path])
				continue
			var copy: Animation = animation.duplicate(true)
			copy.loop_mode = Animation.LOOP_LINEAR if animation_name in LOOPING else Animation.LOOP_NONE
			# The glTF rig has extra "handslot" attachment nodes which the imported
			# Mannequin skeleton does not contain. Drop those tracks to keep the
			# AnimationPlayer free of missing-bone warnings.
			# Also drop root-bone tracks: the strafe clips turn the whole skeleton
			# by 60 degrees, but orientation must stay under player/server control.
			for track in range(copy.get_track_count() - 1, -1, -1):
				var track_path := str(copy.track_get_path(track))
				if "handslot." in track_path or track_path.ends_with(":root"):
					copy.remove_track(track)
			library.add_animation(animation_name, copy)
			print("added %-24s %.2fs" % [animation_name, copy.length])
		instance.free()

	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://assets"))
	var error := ResourceSaver.save(library, OUTPUT_PATH)
	if error != OK:
		push_error("Failed to save animation library: %s" % error_string(error))
	else:
		print("Saved ", OUTPUT_PATH, " with ", library.get_animation_list().size(), " animations")
	quit()
