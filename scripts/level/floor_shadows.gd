extends StaticBody3D
## The floor is flat and never casts a shadow on anything the player can see,
## so skip its tiles in the directional shadow pass.


func _ready() -> void:
	for child in find_children("*", "MeshInstance3D", true, false):
		var mesh := child as MeshInstance3D
		if mesh != null:
			mesh.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
