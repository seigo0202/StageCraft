extends SceneTree

const MATCH_SCENE := preload("res://scenes/match.tscn")
const TITLE := 0
const JOIN := 1
const BUILD := 2
const RUN := 4
const ROUND_RESULTS := 5
const MATCH_RESULTS := 6
const PLATFORM := 0
const SPIKES := 1
const SPRING := 2
const ROTATING_BAR := 4
const PLACED_SPIKES := 3

var workshop: Node2D
var runners: Array[CharacterBody2D] = []

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	if not await _check_debug_start():
		return
	workshop = MATCH_SCENE.instantiate()
	workshop.set("SkipLobby", false)
	root.add_child(workshop)
	for slot in range(4):
		Input.joy_connection_changed.emit(slot, true)
		runners.append(workshop.get_node("Player%d" % (slot + 1)))

	if not _require(_phase() == TITLE, "match opens on title"):
		return
	_press(0, JOY_BUTTON_A)
	if not _require(_phase() == JOIN, "A opens lobby"):
		return
	for slot in range(4):
		_press(slot, JOY_BUTTON_A)
	for slot in range(4):
		_press(slot, JOY_BUTTON_A)
	if not _require(_phase() == BUILD and workshop.get("_round") == 1, "four ready players start round one"):
		return

	_press(0, JOY_BUTTON_A)
	var cursor: Vector2 = workshop.get("_cursor")
	_send_button(0, JOY_BUTTON_DPAD_RIGHT, true)
	await physics_frame
	await physics_frame
	_send_button(0, JOY_BUTTON_DPAD_RIGHT, false)
	if not _require(workshop.get("_cursor") == cursor + Vector2(16, 0), "cursor moves in grid steps"):
		return
	cursor = workshop.get("_cursor")
	_send_axis(0, JOY_AXIS_LEFT_Y, -1.0)
	await physics_frame
	await physics_frame
	_send_axis(0, JOY_AXIS_LEFT_Y, 0.0)
	if not _require(workshop.get("_cursor") == cursor + Vector2(0, -16), "left stick moves the cursor up"):
		return
	_send_button(0, JOY_BUTTON_DPAD_DOWN, true)
	await physics_frame
	await physics_frame
	_send_button(0, JOY_BUTTON_DPAD_DOWN, false)
	if not _require(workshop.get("_cursor") == cursor, "D-pad moves the cursor down"):
		return

	var starting_children := workshop.get_child_count()
	if not _select(0, PLATFORM):
		return
	workshop.set("_cursor", Vector2(192, 880))
	_press(0, JOY_BUTTON_A)
	workshop.set("_cursor", Vector2(608, 864))
	_press(0, JOY_BUTTON_A)
	if not _require(workshop.get_child_count() == starting_children and workshop.get("BuildPlayer") == 0,
			"protected area and fixed terrain overlap reject placement"):
		return

	workshop.set("_cursor", Vector2(608, 800))
	_press(1, JOY_BUTTON_A)
	if not _require(workshop.get("BuildPlayer") == 0, "only the current player can place"):
		return
	_press(0, JOY_BUTTON_A)
	if not _require(workshop.get_child_count() == starting_children + 1 and workshop.get("BuildPlayer") == 1,
			"placing a platform adds a body and ends the turn"):
		return

	if not _select(1, SPIKES):
		return
	workshop.set("_cursor", Vector2(592, 704))
	_press(1, JOY_BUTTON_A)
	if not _require(workshop.get("BuildPlayer") == 1, "spikes require a platform"):
		return
	workshop.set("_cursor", Vector2(592, 848))
	_press(1, JOY_BUTTON_A)

	if not _select(2, SPRING):
		return
	workshop.set("_cursor", Vector2(736, 784))
	_press(2, JOY_BUTTON_A)
	if not _require(workshop.get_child_count() == starting_children + 2 and workshop.get("BuildPlayer") == 3,
			"spring snaps to a platform and adds a body"):
		return
	_press(3, JOY_BUTTON_B)

	if not await _wait_for(RUN, 200, "all turns finish and the race starts"):
		return
	runners[0].position = Vector2(1750, 600)
	runners[1].position = Vector2(1760, 600)
	runners[2].position = Vector2(592, 842)
	runners[3].position = Vector2(736, 750)
	for frame in range(24):
		await physics_frame
		if runners[3].velocity.y < -440:
			break
	if not _require(runners[3].velocity.y < -440, "landing on a spring bounces higher than a jump"):
		return
	if not _require(runners[2].get("Cause") == PLACED_SPIKES and runners[2].get("HazardOwner") == 1,
			"placed spikes record the owner of the elimination"):
		return
	runners[3].position = Vector2(592, 842)
	if not await _wait_for(ROUND_RESULTS, 6, "race ends when all players resolve"):
		return
	if not _require(runners[0].get("FinishFrame") == runners[1].get("FinishFrame") and
			workshop.call("TotalPoints", 0) == 3 and workshop.call("TotalPoints", 1) == 5,
			"same-frame finishers get the bonus and the owner gets two hazard points"):
		return

	for round_number in range(2, 6):
		if not await _wait_for(BUILD, 610, "next round enters placement"):
			return
		if not _require(workshop.get("_round") == round_number and workshop.get_child_count() == starting_children + 2,
				"placed objects persist between rounds"):
			return
		if round_number == 5:
			for attempt in range(2):
				_send_button(0, JOY_BUTTON_DPAD_LEFT, true)
				await physics_frame
				await physics_frame
				_send_button(0, JOY_BUTTON_DPAD_LEFT, false)
				await physics_frame
				await physics_frame
			if not _require(workshop.get("CurrentPart") == ROTATING_BAR, "hazards remain available after three missed rounds"):
				return
		if round_number == 2:
			# Wait longer than the former turn and placement deadlines.
			for frame in range(1920):
				await physics_frame
			if not _require(_phase() == BUILD and workshop.get("BuildPlayer") == 0,
					"waiting does not end the placement turn"):
				return
		for slot in range(4):
			_press(slot, JOY_BUTTON_B)
		if not await _wait_for(RUN, 200, "the next race starts"):
			return
		if round_number == 5:
			workshop.set("_timeRemaining", 0.0)
		else:
			for runner in runners:
				runner.position = Vector2(-40, 920)
			if round_number == 2:
				runners[0].position = Vector2(349, 899)
				runners[1].position = Vector2(592, 842)
		if not await _wait_for(ROUND_RESULTS, 6, "no-finish race reaches round results"):
			return
		if not _require(workshop.call("TotalPoints", 0) == 3 and workshop.call("TotalPoints", 1) == 5,
				"fixed hazards, falls, timeout and self-elimination award no points"):
			return

	if not await _wait_for(MATCH_RESULTS, 610, "round five advances to final standings"):
		return
	if not _require(workshop.call("FinalRank", 1) == 1 and workshop.call("FinalRank", 0) == 2
			and workshop.call("FinalRank", 2) == 3 and workshop.call("FinalRank", 3) == 3,
			"final standings order by total and award shared rank for ties"):
		return
	_press(1, JOY_BUTTON_A)
	await process_frame
	if not _require(_phase() == BUILD and workshop.get("_round") == 1
			and workshop.call("TotalPoints", 1) == 0 and workshop.get_child_count() == starting_children,
			"rematch clears the round, scores and placed bodies"):
		return

	# Finish the rematch at the last round to exercise returning to the title and a two-player lobby.
	workshop.set("_round", 5)
	if not _select(0, SPIKES):
		return
	workshop.set("_cursor", Vector2(624, 848))
	_press(0, JOY_BUTTON_A)
	for slot in range(1, 4):
		_press(slot, JOY_BUTTON_B)
	if not await _wait_for(RUN, 200, "rematch launches a fresh race"):
		return
	runners[0].position = Vector2(584, 842)
	for slot in range(1, 4):
		runners[slot].position = Vector2(624, 842)
	await physics_frame
	await physics_frame
	if not _require(runners[0].visible and not runners[3].visible, "only the newly placed spike remains after rematch"):
		return
	runners[0].position = Vector2(-40, 920)
	if not await _wait_for(MATCH_RESULTS, 610, "rematch returns to final standings"):
		return
	if not _require(workshop.call("TotalPoints", 0) == 2, "three eliminations award at most two hazard points"):
		return
	_press(0, JOY_BUTTON_B)
	if not _require(_phase() == TITLE, "B returns to title"):
		return
	_key(KEY_ENTER)
	_key(KEY_W)
	_key(KEY_W)
	if not _require(_phase() == JOIN, "one ready player cannot start"):
		return
	_key(KEY_UP)
	_key(KEY_UP)
	if not _require(_phase() == BUILD, "two ready players can start with non-consecutive slots"):
		return
	_key(KEY_B)
	_key(KEY_DELETE)
	if not _require(runners[0].visible and runners[2].visible and not runners[1].visible and not runners[3].visible,
			"only the joined slots participate in the race"):
		return

	print("PASS: solo debug start, lobby, untimed placement, spring, scoring, five rounds, standings, rematch")
	quit()

func _check_debug_start() -> bool:
	var debug_scene := MATCH_SCENE.instantiate()
	root.add_child(debug_scene)
	_key(KEY_ENTER)
	var starts_in_build: bool = debug_scene.get("_phase") == BUILD and debug_scene.get("BuildPlayer") == 0
	if not starts_in_build:
		debug_scene.free()
		return _require(false, "the default match skips the lobby")
	var initial_cursor: Vector2 = debug_scene.get("_cursor")
	_key(KEY_SPACE)
	for movement in [[KEY_W, -16], [KEY_S, 16], [KEY_UP, -16], [KEY_DOWN, 16]]:
		var previous_cursor: Vector2 = debug_scene.get("_cursor")
		_send_key(movement[0], true)
		await physics_frame
		await physics_frame
		_send_key(movement[0], false)
		if not _require(debug_scene.get("_phase") == BUILD and
				debug_scene.get("_cursor") == previous_cursor + Vector2(0, movement[1]),
				"W/S and arrow keys move vertically without placing or skipping"):
			debug_scene.free()
			return false
	if not _require(debug_scene.get("_cursor") == initial_cursor, "vertical keys return the cursor to its starting point"):
		debug_scene.free()
		return false
	_key(KEY_SPACE)
	var starts_with_p1_only: bool = debug_scene.get("_phase") != BUILD and debug_scene.get_node("Player1").visible
	for slot in range(2, 5):
		starts_with_p1_only = starts_with_p1_only and not debug_scene.get_node("Player%d" % slot).visible
	debug_scene.free()
	return _require(starts_with_p1_only, "Space places the part and starts the race with only P1")

func _phase() -> int:
	return workshop.get("_phase")

func _wait_for(expected: int, frames: int, message: String) -> bool:
	for frame in range(frames):
		if _phase() == expected:
			return true
		await physics_frame
	return _require(_phase() == expected, message)

func _select(slot: int, target: int) -> bool:
	workshop.set("_partIndex", target)
	if not workshop.get("_placingPart"):
		_press(slot, JOY_BUTTON_A)
	return _require(workshop.get("_placingPart") and workshop.get("CurrentPart") == target, "part is held for placement")

func _press(device: int, button: JoyButton) -> void:
	_send_button(device, button, true)
	_send_button(device, button, false)

func _send_button(device: int, button: JoyButton, pressed: bool) -> void:
	var event := InputEventJoypadButton.new()
	event.device = device
	event.button_index = button
	event.pressed = pressed
	Input.parse_input_event(event)
	Input.flush_buffered_events()

func _send_axis(device: int, axis: JoyAxis, value: float) -> void:
	var event := InputEventJoypadMotion.new()
	event.device = device
	event.axis = axis
	event.axis_value = value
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

func _require(condition: bool, message: String) -> bool:
	if not condition:
		printerr("FAIL: ", message)
		quit(1)
	return condition
