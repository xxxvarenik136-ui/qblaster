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
	"c": {"full": "3ПП", "short": "3ПП"},
}

const MAX_AMMO := 60
const START_AMMO := 30
const FALLBACK_WEAPON_ID := "b"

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
	var was_owned := bool(slot["owned"])
	var infinite := bool(slot.get("infinite", false))
	if not was_owned:
		slot["owned"] = true
		slot["ammo"] = 0 if infinite else mini(maxi(amount, 0), slot["max_ammo"])
	elif not infinite:
		slot["ammo"] = mini(int(slot["ammo"]) + maxi(amount, 0), slot["max_ammo"])

	# Only auto-equip a newly acquired weapon; picking up ammo for an owned
	# weapon leaves the current selection intact.
	if not was_owned and _can_equip_slot(slot):
		equip_slot(index)
	else:
		changed.emit()


func equip_slot(index: int) -> void:
	if index < 0 or index >= slots.size():
		return
	if not _can_equip_slot(slots[index]):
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


## Consumes ammo from the currently equipped weapon and falls back to the
## starter pistol when ammo runs out.
func consume_ammo(amount: int = 1) -> bool:
	var slot := active_slot()
	if slot.is_empty():
		return false
	if bool(slot.get("infinite", false)):
		return true
	if int(slot["ammo"]) < amount:
		if int(slot["ammo"]) <= 0:
			_equip_fallback_weapon()
		return false
	slot["ammo"] = int(slot["ammo"]) - amount
	changed.emit()
	if int(slot["ammo"]) <= 0:
		# Defer switching to the pistol so the caller finishes firing this
		# final shot with the active weapon's stats and muzzle.
		_equip_fallback_weapon.call_deferred()
	return true


func _can_equip_slot(slot: Dictionary) -> bool:
	if not bool(slot.get("owned", false)):
		return false
	return bool(slot.get("infinite", false)) or int(slot.get("ammo", 0)) > 0


func _equip_fallback_weapon() -> void:
	var current := active_slot()
	if not current.is_empty() and _can_equip_slot(current):
		return
	var fallback_index := find_slot(FALLBACK_WEAPON_ID)
	if fallback_index >= 0 and fallback_index != active_index:
		equip_slot(fallback_index)


func add_ammo(weapon_id: String, amount: int) -> void:
	var index := find_slot(weapon_id)
	if index < 0:
		return
	var slot: Dictionary = slots[index]
	if bool(slot.get("infinite", false)):
		return
	slot["ammo"] = mini(int(slot["ammo"]) + amount, slot["max_ammo"])
	changed.emit()
