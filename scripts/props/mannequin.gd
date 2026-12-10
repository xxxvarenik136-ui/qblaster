extends StaticBody3D
## Training dummy: briefly tints red when hit and reports head hits.

const HIT_FLASH_TIME := 0.1
const HEAD_MIN_Y := 1.72

var _meshes: Array[MeshInstance3D] = []
var _hit_overlay: StandardMaterial3D
var _flash_left := 0.0


func _ready() -> void:
	var model := get_node_or_null("Model")
	if model != null:
		for child in model.find_children("*", "MeshInstance3D", true, false):
			var mesh := child as MeshInstance3D
			if mesh != null:
				_meshes.append(mesh)

	_hit_overlay = StandardMaterial3D.new()
	_hit_overlay.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_hit_overlay.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_hit_overlay.albedo_color = Color(0.9, 0.06, 0.04, 0.15)
	set_process(false)


func _process(delta: float) -> void:
	_flash_left -= delta
	if _flash_left <= 0.0:
		_clear_flash()
		set_process(false)


func flash_hit() -> void:
	for mesh in _meshes:
		mesh.material_overlay = _hit_overlay
	_flash_left = HIT_FLASH_TIME
	set_process(true)


func is_headshot(hit_position: Vector3) -> bool:
	return to_local(hit_position).y >= HEAD_MIN_Y


func _clear_flash() -> void:
	for mesh in _meshes:
		mesh.material_overlay = null
