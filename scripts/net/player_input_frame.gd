extends RefCounted
## One tick of movement input for the player.
##
## This is the data clients will send to the future authoritative server.
## Keep it small, transport-friendly and free of node references.
## The server validates/simulates it; the owning client also runs the same
## `Player.simulate()` for prediction and later reconciles with snapshots.

var sequence: int = 0
var move: Vector2 = Vector2.ZERO
var aim_yaw: float = 0.0
var aim_pitch: float = 0.0
var jump: bool = false
