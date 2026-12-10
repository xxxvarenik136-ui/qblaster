extends Area3D
## Floating weapon pickup on a permanent pad. Collecting it hides the gun,
## adds ammo to the player's inventory and starts a respawn timer; the pad
## itself (and its collision trigger) stays in place forever.

@export var weapon_id := "a"
@export var ammo := 30
@export var respawn_time := 8.0
@export var spin_speed := 1.4
@export var bob_height := 0.08

@onready var _gun_pivot: Node3D = $Visual/GunPivot
@onready var _label: Label3D = $Visual/LabelA
@onready var _light: OmniLight3D = $Visual/Light

var _time := 0.0
var _base_y := 0.0
var _collected := false
var _respawn_left := 0.0


func _ready() -> void:
	body_entered.connect(_on_body_entered)
	_base_y = _gun_pivot.position.y


func _process(delta: float) -> void:
	if _collected:
		_respawn_left -= delta
		if _respawn_left <= 0.0:
			_respawn()
		return

	_time += delta
	_gun_pivot.rotation.y += spin_speed * delta
	_gun_pivot.position.y = _base_y + sin(_time * 2.0) * bob_height


func _on_body_entered(body: Node3D) -> void:
	if _collected:
		return
	if not body.has_method("collect_weapon"):
		return

	_collected = true
	_respawn_left = respawn_time
	_set_gun_visible(false)
	body.collect_weapon(weapon_id, ammo)


func _respawn() -> void:
	_collected = false
	_time = 0.0
	_gun_pivot.position.y = _base_y
	_set_gun_visible(true)

	# Small pop so the respawn is easy to notice.
	_gun_pivot.scale = Vector3.ONE * 0.2
	var tween := create_tween()
	tween.tween_property(_gun_pivot, "scale", Vector3.ONE, 0.3).set_trans(
		Tween.TRANS_BACK
	).set_ease(Tween.EASE_OUT)


func _set_gun_visible(value: bool) -> void:
	_gun_pivot.visible = value
	_label.visible = value
	_light.visible = value
