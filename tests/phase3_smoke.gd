extends SceneTree

const MATCH := preload("res://scenes/match.tscn")
const BUILD := 2
const RUN := 4
const ROUND_RESULTS := 5
const MATCH_RESULTS := 6
const MOVING := 3
const BAR := 4
const BREAKABLE := 5

var workshop: Node2D
var p1: CharacterBody2D
var p2: CharacterBody2D
var p1_pad := 0
var p2_pad := 1

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	workshop = MATCH.instantiate()
	workshop.set("SkipLobby", false)
	root.add_child(workshop)
	p1 = workshop.get_node("Player1")
	p2 = workshop.get_node("Player2")
	Input.joy_connection_changed.emit(p1_pad, true)
	Input.joy_connection_changed.emit(p2_pad, true)
	_key(KEY_LEFT)
	if not _expect(workshop.get("_stage").resource_path.ends_with("terraces.tres"), "title selects the added course"):
		return
	_key(KEY_ENTER)
	for device in [p1_pad, p2_pad, p1_pad, p2_pad]:
		_press(device, JOY_BUTTON_A)
	if not _expect(workshop.get("_phase") == BUILD, "two participants start building"):
		return
	for kind in [1, 2, 3, 4, 5, 0]:
		await _step_palette(p1_pad)
		if not _expect(workshop.get("CurrentPart") == kind, "palette offers all six parts in order"):
			return

	var cursor: Vector2 = workshop.get("_cursor")
	Input.joy_connection_changed.emit(p1_pad, false)
	_press(p2_pad, JOY_BUTTON_START)
	_key(KEY_B)
	_send_key(KEY_D, true)
	await _frames(5)
	_send_key(KEY_D, false)
	if not _expect(workshop.get("AwaitingGamepad") and workshop.get("_cursor") == cursor
			and workshop.get("BuildPlayer") == 0, "disconnect freezes the cursor and turn"):
		return
	p1_pad = 10
	Input.joy_connection_changed.emit(p1_pad, true)
	_press(p1_pad, JOY_BUTTON_A)
	if not _expect(workshop.get("AwaitingGamepad"), "unassigned controller cannot accidentally confirm placement"):
		return
	_press(p1_pad, JOY_BUTTON_START)
	if not await _pick(p1_pad, MOVING):
		return
	_press(p1_pad, JOY_BUTTON_B)
	if not _expect(not workshop.get("_placingPart") and workshop.get("BuildPlayer") == 0,
			"B returns to the palette without skipping the turn"):
		return
	_press(p1_pad, JOY_BUTTON_A)
	_send(p1_pad, JOY_BUTTON_X, true)
	_send(p1_pad, JOY_BUTTON_DPAD_RIGHT, true)
	await _frames(2)
	_send(p1_pad, JOY_BUTTON_DPAD_RIGHT, false)
	if not _expect(workshop.get("_cursor") == cursor + Vector2(32, 0), "X doubles placement cursor movement"):
		return
	_press(p1_pad, JOY_BUTTON_LEFT_SHOULDER)
	if not _expect(workshop.get("_reverseMotion") and workshop.get("_quarterTurns") == 0,
			"X and L1 reverse travel without rotating the moving platform"):
		return
	_send(p1_pad, JOY_BUTTON_X, false)
	workshop.set("_cursor", Vector2(304, 800))
	_press(p1_pad, JOY_BUTTON_A)
	if not _expect(workshop.get("BuildPlayer") == 0, "protected area rejects a moving platform"):
		return
	workshop.set("_cursor", Vector2(640, 448))
	_press(p1_pad, JOY_BUTTON_A)
	if not _expect(workshop.get("BuildPlayer") == 1, "reconnected controller places in its original slot"):
		return
	var moving := workshop.get_child(-1) as AnimatableBody2D
	if not await _pick(p2_pad, BAR):
		return
	_send(p2_pad, JOY_BUTTON_X, true)
	_press(p2_pad, JOY_BUTTON_RIGHT_SHOULDER)
	_send(p2_pad, JOY_BUTTON_X, false)
	if not _expect(workshop.get("_reverseMotion"), "X and R1 reverse bar rotation"):
		return
	workshop.set("_cursor", Vector2(464, 488))
	_press(p2_pad, JOY_BUTTON_A)
	if not _expect(workshop.get("_phase") == BUILD and workshop.get("BuildPlayer") == 1,
			"bar sweep cannot overlap a reserved moving platform path"):
		return
	workshop.set("_cursor", Vector2(1008, 496))
	_press(p2_pad, JOY_BUTTON_A)
	if not await _wait_for(RUN, 195, "round one begins"):
		return

	p1.position = Vector2(640, 430)
	p2.position = Vector2(1008, 542)
	await _frames(5)
	if not _expect(p1.is_on_floor() and p2.visible, "rider lands and a runner outside the horizontal bar survives"):
		return
	Input.joy_connection_changed.emit(p2_pad, false)
	var remaining: float = workshop.get("_timeRemaining")
	var platform_position := moving.position
	var rider_position := p1.position
	await _frames(12)
	if not _expect(workshop.get("_timeRemaining") == remaining and moving.position == platform_position
			and p1.position == rider_position and p2.visible, "race timer, riders and mechanisms freeze together"):
		return
	p2_pad = 11
	Input.joy_connection_changed.emit(p2_pad, true)
	_press(p2_pad, JOY_BUTTON_START)
	await _frames(24)
	if not _expect(p1.is_on_floor() and p1.position.x < rider_position.x - 16, "reversed moving platform carries its rider left"):
		return
	# Put P1 under the bar near the vertical part of its cycle. P2 owns the hazard.
	p1.position = Vector2(1008, 542)
	p1.velocity = Vector2.ZERO
	p2.position = Vector2(181, 900)
	p2.velocity = Vector2.ZERO
	if not await _drive_course():
		return
	if not await _wait_for(ROUND_RESULTS, 10, "both players finish round one"):
		return
	if not _expect(p1.get("HazardOwner") == 1 and p1.get("Cause") == 4 and workshop.call("TotalPoints", 1) == 4,
			"bar rotation knocks out P1 and awards P2 one point in addition to their finish"):
		return

	if not await _wait_for(BUILD, 610, "round two enters placement"):
		return
	if not await _pick(p1_pad, BREAKABLE):
		return
	workshop.set("_cursor", Vector2(640, 576))
	_press(p1_pad, JOY_BUTTON_A)
	var breakable := workshop.get_child(-1) as StaticBody2D
	var original_position: Vector2 = breakable.get_child(0).position
	_press(p2_pad, JOY_BUTTON_B)
	if not await _wait_for(RUN, 195, "round two begins"):
		return
	p1.position = Vector2(640, 558)
	await _frames(38)
	if not _expect(breakable.collision_layer == 0 and not p1.is_on_floor() and p1.position.y > 560,
			"breakable platform loses collision after landing"):
		return
	p1.position = Vector2(1750, 680)
	p2.position = Vector2(-40, 900)
	if not await _wait_for(ROUND_RESULTS, 10, "round two records P1 goal"):
		return
	for number in range(3, 6):
		if not await _wait_for(BUILD, 610, "next round enters placement"):
			return
		_press(p1_pad, JOY_BUTTON_B)
		_press(p2_pad, JOY_BUTTON_B)
		if not _expect(breakable.collision_layer == 1 and breakable.get_child(0).position == original_position
				and moving.position == Vector2.ZERO, "gimmicks reset for the next round at their original positions"):
			return
		if not await _wait_for(RUN, 195, "next round begins"):
			return
		p1.position = Vector2(1750, 680)
		p2.position = Vector2(-40, 900)
		if not await _wait_for(ROUND_RESULTS, 10, "next round records results"):
			return
	if not await _wait_for(MATCH_RESULTS, 610, "added course reaches final results after five rounds"):
		return
	if not _expect(workshop.call("FinalRank", 0) == 1 and workshop.call("TotalPoints", 0) == 12
			and workshop.call("TotalPoints", 1) == 4, "both driving and placement contribute to final scores"):
		return
	_press(p1_pad, JOY_BUTTON_A)
	await process_frame
	if not _expect(not is_instance_valid(moving) and not is_instance_valid(breakable)
			and workshop.call("TotalPoints", 1) == 0, "rematch clears phase three parts and scores"):
		return
	print("PASS: phase three gimmicks, two-player five-round match, new course, reconnect and rematch")
	quit()

func _drive_course() -> bool:
	_send(p2_pad, JOY_BUTTON_DPAD_RIGHT, true)
	for ledge in [Vector2(393, 900), Vector2(705, 842), Vector2(990, 900), Vector2(1270, 824), Vector2(1520, 752)]:
		for frame in range(200):
			if p2.is_on_floor() and p2.position.x >= ledge.x:
				break
			await physics_frame
		if not _expect(p2.is_on_floor() and absf(p2.position.y - ledge.y) < 1.0,
				"route reaches takeoff %s at %s" % [ledge, p2.position]):
			return false
		_press(p2_pad, JOY_BUTTON_A)
	for frame in range(150):
		if not p2.visible:
			break
		await physics_frame
	_send(p2_pad, JOY_BUTTON_DPAD_RIGHT, false)
	return _expect(p2.get("Status") == 2, "added course can be finished with normal jumps")

func _pick(pad: int, kind: int) -> bool:
	for step in range(6):
		if workshop.get("CurrentPart") == kind:
			_press(pad, JOY_BUTTON_A)
			return _expect(workshop.get("_placingPart"), "A picks the highlighted part")
		await _step_palette(pad)
	return _expect(false, "part is available in the palette")

func _step_palette(pad: int) -> void:
	_send(pad, JOY_BUTTON_DPAD_RIGHT, true)
	await _frames(2)
	_send(pad, JOY_BUTTON_DPAD_RIGHT, false)
	await _frames(2)

func _wait_for(phase: int, limit: int, message: String) -> bool:
	for frame in range(limit):
		if workshop.get("_phase") == phase:
			return true
		await physics_frame
	return _expect(workshop.get("_phase") == phase, message)

func _frames(count: int) -> void:
	for frame in range(count):
		await physics_frame

func _press(device: int, button: JoyButton) -> void:
	_send(device, button, true)
	_send(device, button, false)

func _send(device: int, button: JoyButton, pressed: bool) -> void:
	var event := InputEventJoypadButton.new()
	event.device = device
	event.button_index = button
	event.pressed = pressed
	Input.parse_input_event(event)
	Input.flush_buffered_events()

func _key(key: Key) -> void:
	_send_key(key, true)
	_send_key(key, false)

func _send_key(key: Key, pressed: bool) -> void:
	var event := InputEventKey.new()
	event.physical_keycode = key
	event.pressed = pressed
	Input.parse_input_event(event)
	Input.flush_buffered_events()

func _expect(condition: bool, message: String) -> bool:
	if not condition:
		printerr("FAIL: ", message)
		quit(1)
	return condition
