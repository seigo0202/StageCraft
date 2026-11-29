extends SceneTree

const MATCH_SCENE := preload("res://scenes/match.tscn")
const TITLE := 0
const BUILD := 2
const RUN := 4
const MATCH_RESULTS := 6

var workshop: Node2D
var runner: CharacterBody2D

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	workshop = MATCH_SCENE.instantiate()
	root.add_child(workshop)
	runner = workshop.get_node("Player1")
	Input.joy_connection_changed.emit(0, true)

	if not _require(_stage_path().ends_with("workshop.tres"), "Workshop is the default stage"):
		return
	_press(KEY_RIGHT)
	if not _require(_stage_path().ends_with("wall_jump.tres"), "right arrow selects wall jump practice"):
		return
	_press_pad(JOY_BUTTON_LEFT_SHOULDER)
	if not _require(_stage_path().ends_with("workshop.tres"), "L1 switches back to Workshop"):
		return
	_press_pad(JOY_BUTTON_DPAD_RIGHT)
	if not _require(_stage_path().ends_with("wall_jump.tres"), "D-pad also selects the practice stage"):
		return
	if not _require(workshop.get_node("FixedCourse").get_child_count() == 4,
			"only the selected stage has fixed collision bodies"):
		return

	_press(KEY_ENTER)
	if not _require(workshop.get("_phase") == BUILD and workshop.get("_cursor") == Vector2(384, 848),
			"the chosen stage supplies the placement cursor"):
		return
	# End on results after one race so stage switching can be tested again.
	workshop.set("_round", 5)
	_press(KEY_B)
	if not _require(runner.position == Vector2(138, 928), "the chosen stage supplies the spawn"):
		return
	for frame in range(200):
		if workshop.get("_phase") == RUN:
			break
		await physics_frame
	if not _require(workshop.get("_phase") == RUN, "the practice race starts"):
		return

	_send_key(KEY_D, true)
	for wall in [Vector2(510, 808), Vector2(780, 688), Vector2(1055, 568)]:
		if not await _climb_wall(wall):
			_send_key(KEY_D, false)
			return

	for frame in range(120):
		if not runner.visible:
			break
		await physics_frame
	_send_key(KEY_D, false)
	if not _require(runner.get("Status") == 2, "the three wall jumps lead to the goal"):
		return

	for frame in range(610):
		if workshop.get("_phase") == MATCH_RESULTS:
			break
		await physics_frame
	if not _require(workshop.get("_phase") == MATCH_RESULTS, "the practice match reaches the results"):
		return
	_press(KEY_ESCAPE)
	if not _require(workshop.get("_phase") == TITLE and _stage_path().ends_with("wall_jump.tres"),
			"the title keeps the selected stage after the match"):
		return
	_press(KEY_LEFT)
	if not _require(_stage_path().ends_with("workshop.tres") and workshop.get_node("FixedCourse").get_child_count() == 6,
			"switching back restores Workshop's geometry"):
		return

	workshop.set("SkipLobby", false)
	_press(KEY_RIGHT)
	for key in [KEY_ENTER, KEY_W, KEY_I, KEY_W, KEY_I]:
		_press(key)
	if not _require(workshop.get("_phase") == BUILD and _stage_path().ends_with("wall_jump.tres"),
			"the stage selection carries through the multiplayer lobby"):
		return

	print("PASS: title stage selection, collision replacement, placement spawn, three consecutive wall jumps to goal")
	quit()

func _climb_wall(wall: Vector2) -> bool:
	for frame in range(280):
		if runner.is_on_floor() and runner.position.x >= wall.x - 36:
			break
		await physics_frame
	if not _require(runner.is_on_floor() and runner.position.x >= wall.x - 36, "reaches the foot of the wall"):
		return false
	_press(KEY_W)

	for frame in range(24):
		if runner.is_on_wall() and runner.position.y <= wall.y + 58:
			break
		await physics_frame
	if not _require(runner.is_on_wall() and runner.position.y <= wall.y + 58,
			"normal jump reaches the wall near its top at %s, position %s" % [wall, runner.position]):
		return false
	_press(KEY_W)
	await physics_frame
	await physics_frame
	if not _require(runner.velocity.x < -200 and runner.velocity.y < -350, "jump kicks upward and away from the wall"):
		return false

	for frame in range(85):
		if runner.is_on_floor() and absf(runner.position.y - wall.y) < 1.0:
			return true
		await physics_frame
	return _require(false, "wall jump lands on the upper ledge at %s, position %s" % [wall, runner.position])

func _stage_path() -> String:
	return workshop.get("_stage").resource_path

func _press(key: Key) -> void:
	_send_key(key, true)
	_send_key(key, false)

func _send_key(key: Key, pressed: bool) -> void:
	var event := InputEventKey.new()
	event.physical_keycode = key
	event.pressed = pressed
	Input.parse_input_event(event)
	Input.flush_buffered_events()

func _press_pad(button: JoyButton) -> void:
	for pressed in [true, false]:
		var event := InputEventJoypadButton.new()
		event.device = 0
		event.button_index = button
		event.pressed = pressed
		Input.parse_input_event(event)
		Input.flush_buffered_events()

func _require(condition: bool, message: String) -> bool:
	if not condition:
		printerr("FAIL: ", message)
		quit(1)
	return condition
