extends Node
## Shared pools for short-lived combat effects. Effects signal `finished` to
## return to the pool instead of being freed.

const SCENES := {
	"tracer": preload("res://scenes/effects/bullet_tracer.tscn"),
	"impact_sparks": preload("res://scenes/effects/impact_sparks.tscn"),
	"muzzle_flash": preload("res://scenes/effects/muzzle_flash.tscn"),
	"bullet_hole": preload("res://scenes/effects/bullet_hole.tscn"),
	"impact_flash": preload("res://scenes/effects/impact_flash.tscn"),
	"damage_number": preload("res://scenes/effects/damage_number.tscn"),
	"robot_blow": preload("res://scenes/effects/robot_blow.tscn"),
}
const PREALLOCATE := {
	"tracer": 16,
	"impact_sparks": 16,
	"muzzle_flash": 16,
	"bullet_hole": 48,
	"impact_flash": 24,
	"damage_number": 32,
	"robot_blow": 8,
}

var _pools: Dictionary = {}


func _ready() -> void:
	for id in SCENES:
		_pools[id] = []
		for i in PREALLOCATE[id]:
			_pools[id].append(_create_effect(id)
		)
	get_tree().scene_changed.connect(_on_scene_changed)


func acquire(id: String) -> Node3D:
	for effect in _pools[id]:
		if not effect.visible:
			effect.visible = true
			effect.set_process(true)
			return effect
	# Only grow the pool when every preallocated effect is busy.
	var effect := _create_effect(id)
	_pools[id].append(effect)
	effect.visible = true
	effect.set_process(true)
	return effect


func release(effect: Node3D) -> void:
	if not is_instance_valid(effect):
		return
	if effect.has_method("stop"):
		effect.stop()
	effect.visible = false
	effect.set_process(false)
	effect.transform = Transform3D.IDENTITY


func _create_effect(id: String) -> Node3D:
	var effect := SCENES[id].instantiate() as Node3D
	add_child(effect)
	effect.visible = false
	effect.set_process(false)
	effect.finished.connect(_on_effect_finished.bind(effect))
	return effect


func _on_effect_finished(effect: Node3D) -> void:
	release(effect)


func _on_scene_changed() -> void:
	for id in _pools:
		for effect in _pools[id]:
			if effect.visible:
				release(effect)
