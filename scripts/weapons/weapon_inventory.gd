extends Node
## Player-owned weapon inventory.
##
## Order of the 8 slots: B, A, C, D, E, F, G, H.
## Each slot stores ownership and ammo. The active slot is equipped on the
## Player; the HUD weapon bar reads this state.

signal changed
signal active_changed(index: int)

const WEAPON_ORDER := ["b", "a", "c", "d", "e", "f", "g", "h"]

const WEAPON_SCENES := {
	"b": preload("res://scenes/weapons/blaster_b.tscn"),
	"a": preload("res://scenes/weapons/blaster_a.tscn"),
	"c": preload("res://scenes/weapons/blaster_c.tscn"),
	"d": preload("res://scenes/weapons/blaster_d.tscn"),
	"e": preload("res://scenes/weapons/blaster_e.tscn"),
	"f": preload("res://scenes/weapons/blaster_f.tscn"),
	"g": preload("res://scenes/weapons/blaster_g.tscn"),
	"h": preload("res://scenes/weapons/blaster_h.tscn"),
}

const TYPE_NAMES := {
	"b": {"full": "ПИСТОЛЕТ", "short": "ПИСТ"},
	"a": {"full": "ПП", "short": "ПП"},
	"c": {"full": "БЛАСТЕР C", "short": "C"},
}

const MAX_AMMO := 60
const START_AMMO := 30

var slots: Array[Dictionary] = []
var active_index := 0


func _ready() -> void:
	for id in WEAPON_ORDER:
		var owned: bool = id == "b"
		var type_info: Dictionary = TYPE_NAMES.get(
			id, {"full": id.to_upper(), "short": id.to_upper()}
		)
		slots.append({
			"id": id,
			"name": id.to_upper(),
			"display_name": type_info["full"],
			"short_name": type_info["short"],
			"scene": WEAPON_SCENES[id],
			"owned": owned,
			"ammo": START_AMMO if owned else 0,
			"max_ammo": MAX_AMMO,
			"infinite": id == "b",
		})
	active_index = 0


func collect(weapon_id: String, amount: int = START_AMMO) -> void:
	var index := find_slot(weapon_id)
	if index < 0:
		return

	var slot: Dictionary = slots[index]
	var infinite := bool(slot.get("infinite", false))
	if not slot["owned"]:
		slot["owned"] = true
		slot["ammo"] = 0 if infinite else mini(amount, slot["max_ammo"])
	elif not infinite:
		slot["ammo"] = mini(int(slot["ammo"]) + amount, slot["max_ammo"])

	# A picked-up weapon goes straight into the hands.
	equip_slot(index)
	changed.emit()


func equip_slot(index: int) -> void:
	if index < 0 or index >= slots.size():
		return
	if not slots[index]["owned"]:
		return
	if index == active_index:
		changed.emit()
		return

	active_index = index
	var player := get_parent()
	if player != null and player.has_method("equip_weapon_scene"):
		player.equip_weapon_scene(slots[index]["scene"])
	active_changed.emit(active_index)
	changed.emit()


func find_slot(weapon_id: String) -> int:
	for i in slots.size():
		if slots[i]["id"] == weapon_id:
			return i
	return -1


func active_slot() -> Dictionary:
	if active_index < 0 or active_index >= slots.size():
		return {}
	return slots[active_index]


## Future shooting hook. Consumes ammo from the currently equipped weapon.
func consume_ammo(amount: int = 1) -> bool:
	var slot := active_slot()
	if slot.is_empty():
		return false
	if bool(slot.get("infinite", false)):
		return true
	if int(slot["ammo"]) < amount:
		return false
	slot["ammo"] = int(slot["ammo"]) - amount
	changed.emit()
	return true


func add_ammo(weapon_id: String, amount: int) -> void:
	var index := find_slot(weapon_id)
	if index < 0:
		return
	var slot: Dictionary = slots[index]
	if bool(slot.get("infinite", false)):
		return
	slot["ammo"] = mini(int(slot["ammo"]) + amount, slot["max_ammo"])
	changed.emit()
