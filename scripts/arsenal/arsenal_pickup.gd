extends Area3D
## Pickup trigger for a weapon standing on an arsenal pedestal. Hides the
## display gun for a while after collection, then restores it.

@export var weapon_id := "a"
@export var ammo := 30
@export var respawn_time := 8.0
@export var weapon_path: NodePath = ^"../Weapon"
@export var letter_path: NodePath = ^"../WeaponLetter"
@export var light_path: NodePath = ^"../WeaponLight"

var _weapon: Node3D
var _letter: Node3D
var _light: Node3D
var _collected := false
var _respawn_left := 0.0


func _ready() -> void:
	_weapon = get_node_or_null(weapon_path) as Node3D
	_letter = get_node_or_null(letter_path) as Node3D
	_light = get_node_or_null(light_path) as Node3D
	body_entered.connect(_on_body_entered)
	set_process(false)


func _process(delta: float) -> void:
	if not _collected:
		return
	_respawn_left -= delta
	if _respawn_left <= 0.0:
		_respawn()


func _on_body_entered(body: Node3D) -> void:
	if _collected or not body.has_method("collect_weapon"):
		return
	_collected = true
	_respawn_left = respawn_time
	set_process(true)
	_set_display_visible(false)
	body.collect_weapon(weapon_id, ammo)

	# Make the pedestal switch to its weapon even when the slot was already
	# owned (important for the starter pistol B).
	var inventory := body.get_node_or_null("WeaponInventory")
	if inventory != null and inventory.has_method("find_slot"):
		var index := int(inventory.call("find_slot", weapon_id))
		if index >= 0 and inventory.has_method("equip_slot"):
			inventory.call("equip_slot", index)


func _respawn() -> void:
	_collected = false
	set_process(false)
	_set_display_visible(true)


func _set_display_visible(value: bool) -> void:
	if _weapon != null:
		_weapon.visible = value
	if _letter != null:
		_letter.visible = value
	if _light != null:
		_light.visible = value
