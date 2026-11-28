extends SceneTree

const JOYPADS := [0, 1, 2, 3]
const TAKEOFFS := [291, 630, 833, 1155, 1347]
const WORKSHOP := preload("res://scenes/workshop.tscn")

# シーンツリーの初期化後にテストを開始する。
func _initialize() -> void:
	call_deferred("_run")

# 4 台分の合成入力で、個別操作からゴール、脱落、次のラウンド、時間切れまでを検証する。
func _run() -> void:
	var workshop := WORKSHOP.instantiate()
	root.add_child(workshop)
	var runners: Array[CharacterBody2D] = []
	for index in JOYPADS:
		Input.joy_connection_changed.emit(index, true)
		runners.append(workshop.get_node("Player%d" % (index + 1)))

	for frame in range(185):
		await physics_frame

	var start_positions := runners.map(func(runner): return runner.position)
	_move(0, 1)
	_move(1, 1, true)
	_move(2, -1)
	_move(3, -1, true)

	for frame in range(12):
		await physics_frame

	for index in JOYPADS:
		var signed_distance: float = runners[index].position.x - start_positions[index].x
		var direction := 1 if index < 2 else -1
		if not _require(signed_distance * direction > 15, "P%d independent movement" % (index + 1)):
			return

	_move(3, 0, true)
	_jump(3)
	for frame in range(10):
		await physics_frame
	if not _require(runners[3].position.y < 860, "P4 jump with its own gamepad"):
		return
	if not _require(runners[1].position.y > 900, "P4 jump does not affect P2"):
		return

	var jump_index := 0
	for frame in range(570):
		if jump_index < TAKEOFFS.size() and runners[0].position.x >= TAKEOFFS[jump_index]:
			_jump(0)
			jump_index += 1
		await physics_frame
		if not runners[0].visible:
			break

	if not _require(not runners[0].visible and runners[0].position.x > 1710, "P1 jumps across all platforms and reaches the goal at %s" % runners[0].position):
		return
	if not _require(not runners[1].visible and runners[1].position.x > 300 and runners[1].position.x < 380, "P2 is eliminated by spikes"):
		return
	if not _require(not runners[2].visible and runners[2].position.y > 908 and runners[2].position.x < 72, "P3 is eliminated by falling off the start platform"):
		return
	if not _require(runners[3].visible, "P4 remains active while others spectate"):
		return

	_move(3, -1, true)
	for frame in range(115):
		await physics_frame
		if not runners[3].visible:
			break
	if not _require(not runners[3].visible, "last player ends the round"):
		return

	_move(0, 0)
	_move(1, 0, true)
	_move(2, 0)
	_move(3, 0, true)
	for frame in range(240):
		await physics_frame
	for index in JOYPADS:
		var runner := runners[index]
		var expected := Vector2(111 + 43 * ((index + 1) % JOYPADS.size()), 908)
		if not _require(runner.visible and runner.position.is_equal_approx(expected), "P%d respawns in the next round" % (index + 1)):
			return

	Engine.time_scale = 8
	for frame in range(680):
		await physics_frame
		if not runners[0].visible:
			break
	if not _require(runners.all(func(runner): return not runner.visible), "75-second timeout ends the next round"):
		return

	print("PASS: four independent gamepads, jumping, spike death, fall death, goal, round reset, timeout")
	quit()

# 指定のコントローラーに横移動を入力する。方向を 0 にすると入力を解除する。
func _move(device: int, direction: int, dpad := false) -> void:
	if dpad:
		_send_button(device, JOY_BUTTON_DPAD_LEFT, direction < 0)
		_send_button(device, JOY_BUTTON_DPAD_RIGHT, direction > 0)
		return

	var event := InputEventJoypadMotion.new()
	event.device = device
	event.axis = JOY_AXIS_LEFT_X
	event.axis_value = direction
	Input.parse_input_event(event)

# 指定のコントローラーでジャンプボタンを押してすぐに離す。
func _jump(device: int) -> void:
	_send_button(device, JOY_BUTTON_A, true)
	_send_button(device, JOY_BUTTON_A, false)

# 押下または解放のボタンイベントを Godot の入力処理に渡す。
func _send_button(device: int, button: JoyButton, pressed: bool) -> void:
	var event := InputEventJoypadButton.new()
	event.device = device
	event.button_index = button
	event.pressed = pressed
	Input.parse_input_event(event)

# 条件を満たさなければ、失敗の理由を出力して終了コード 1 で終了する。
func _require(condition: bool, message: String) -> bool:
	if not condition:
		printerr("FAIL: ", message)
		quit(1)
	return condition
