extends SceneTree

const MATCH_SCENE := preload("res://scenes/match.tscn")
const BUILD := 2
const RUN := 4
const PLATFORM := 0
const SPIKES := 1
const SPRING := 2
const PLACED_SPIKES := 3

var workshop: Node2D
var runners: Array[CharacterBody2D] = []

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	workshop = MATCH_SCENE.instantiate()
	workshop.set("SkipLobby", false)
	root.add_child(workshop)
	for slot in range(4):
		Input.joy_connection_changed.emit(slot, true)
		runners.append(workshop.get_node("Player%d" % (slot + 1)))
	_press_button(0, JOY_BUTTON_A)
	for pass_number in range(2):
		for slot in range(4):
			_press_button(slot, JOY_BUTTON_A)

	if not _require(workshop.get("_phase") == BUILD, "match enters placement"):
		return
	if not _select(0, PLATFORM):
		return
	_press_button(1, JOY_BUTTON_RIGHT_SHOULDER)
	if not _require(workshop.get("_quarterTurns") == 0, "only the active player can rotate"):
		return
	for expected in [1, 2, 3, 0, 1]:
		_press_key(KEY_E)
		if not _require(workshop.get("_quarterTurns") == expected, "rotation wraps after four presses"):
			return
	_press_button(0, JOY_BUTTON_LEFT_SHOULDER)
	if not _require(workshop.get("_quarterTurns") == 0, "L1 rotates counterclockwise"):
		return
	_press_button(0, JOY_BUTTON_RIGHT_SHOULDER)

	workshop.set("_cursor", Vector2(928, 512))
	_press_button(0, JOY_BUTTON_A)
	var wall: CollisionShape2D = workshop.get_child(-1).get_child(0)
	if not _require(wall.shape.size == Vector2(16, 96) and wall.position == Vector2(936, 512),
			"rotated platform has a vertical collision shape"):
		return

	if not _select(1, SPIKES):
		return
	_press_button(1, JOY_BUTTON_RIGHT_SHOULDER)
	workshop.set("_cursor", Vector2(928, 704))
	_press_button(1, JOY_BUTTON_A)
	if not _require(workshop.get("BuildPlayer") == 1, "sideways spikes require a supporting wall"):
		return
	workshop.set("_cursor", Vector2(672, 864))
	_press_button(1, JOY_BUTTON_A)

	if not _select(2, SPRING):
		return
	for step in range(3):
		_press_button(2, JOY_BUTTON_RIGHT_SHOULDER)
	workshop.set("_cursor", Vector2(448, 864))
	_press_button(2, JOY_BUTTON_A)
	var wall_spring: CollisionShape2D = workshop.get_child(-1).get_child(0)
	if not _require(wall_spring.shape.size == Vector2(12, 32) and wall_spring.position == Vector2(446, 866),
			"spring fits the side of a platform whose edges are off-grid"):
		return

	if not _select(3, SPRING):
		return
	for step in range(2):
		_press_button(3, JOY_BUTTON_RIGHT_SHOULDER)
	workshop.set("_cursor", Vector2(608, 880))
	_press_button(3, JOY_BUTTON_A)
	var ceiling_spring: CollisionShape2D = workshop.get_child(-1).get_child(0)
	if not _require(ceiling_spring.position == Vector2(608, 888), "spring attaches to the ceiling"):
		return

	for frame in range(200):
		if workshop.get("_phase") == RUN:
			break
		await physics_frame
	if not _require(workshop.get("_phase") == RUN, "race starts after the fourth placement"):
		return

	runners[0].position = Vector2(914, 536)
	runners[3].position = Vector2(958, 536)
	for frame in range(2):
		await physics_frame
	_press_button(0, JOY_BUTTON_A)
	_press_button(3, JOY_BUTTON_A)
	for frame in range(3):
		await physics_frame
	if not _require(runners[0].velocity.x < -200 and runners[0].velocity.y < -350
			and runners[3].velocity.x > 200 and runners[3].velocity.y < -350,
			"jumping next to either wall sends the runner up and away without a direction input"):
		return

	runners[1].position = Vector2(425, 884)
	_send_axis(1, 1.0)
	var bounced := false
	for frame in range(8):
		await physics_frame
		if runners[1].velocity.x < -440:
			bounced = true
			break
	_send_axis(1, 0.0)
	if not _require(bounced, "wall spring launches the runner horizontally"):
		return

	runners[3].position = Vector2(608, 940)
	runners[3].velocity = Vector2(0, -300)
	for frame in range(6):
		await physics_frame
		if runners[3].velocity.y > 440:
			break
	if not _require(runners[3].velocity.y > 440, "ceiling spring launches the runner down"):
		return

	runners[2].position = Vector2(697, 892)
	for frame in range(2):
		await physics_frame
	if not _require(runners[2].get("Cause") == PLACED_SPIKES and runners[2].get("HazardOwner") == 1,
			"sideways spikes eliminate on contact and retain the owner"):
		return

	print("PASS: quarter turns, rotated collision shapes, wall and ceiling mounting, spring directions, wall jumps")
	quit()

func _select(slot: int, target: int) -> bool:
	workshop.set("_partIndex", target)
	_press_button(slot, JOY_BUTTON_A)
	return _require(workshop.get("_placingPart") and workshop.get("CurrentPart") == target, "part is held for placement")

func _press_button(device: int, button: JoyButton) -> void:
	for pressed in [true, false]:
		var event := InputEventJoypadButton.new()
		event.device = device
		event.button_index = button
		event.pressed = pressed
		_send(event)

func _press_key(key: Key) -> void:
	for pressed in [true, false]:
		var event := InputEventKey.new()
		event.physical_keycode = key
		event.pressed = pressed
		_send(event)

func _send_axis(device: int, value: float) -> void:
	var event := InputEventJoypadMotion.new()
	event.device = device
	event.axis = JOY_AXIS_LEFT_X
	event.axis_value = value
	_send(event)

func _send(event: InputEvent) -> void:
	Input.parse_input_event(event)
	Input.flush_buffered_events()

func _require(condition: bool, message: String) -> bool:
	if not condition:
		printerr("FAIL: ", message)
		quit(1)
	return condition
