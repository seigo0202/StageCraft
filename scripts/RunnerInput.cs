// キーボードとコントローラーの入力をプレイヤーごとの操作に変換する。

using System;
using Godot;

internal sealed class RunnerInput
{
	// P1 から順に並べた、左移動・右移動・ジャンプの物理キー。
	private static readonly (Key Left, Key Right, Key Jump)[] Keyboard =
	{
		(Key.A, Key.D, Key.W),
		(Key.J, Key.L, Key.I),
		(Key.Left, Key.Right, Key.Up),
		(Key.Kp4, Key.Kp6, Key.Kp8)
	};

	private readonly float _deadzone; // スティックの中心付近で入力を無視するしきい値。
	private readonly int?[] _devices = new int?[Keyboard.Length]; // プレイヤーごとのコントローラー ID。未割り当ては null。
	private static readonly (Key Previous, Key Next, Key Cancel)[] MatchKeys =
	{
		(Key.Q, Key.R, Key.S),
		(Key.Y, Key.O, Key.N),
		(Key.Home, Key.End, Key.Delete),
		(Key.Kp7, Key.Kp3, Key.Kp0)
	};

	private static readonly (Key Up, Key Down, Key Confirm, Key Back, Key Left, Key Right, Key Fast)[] PlacementKeys =
	{
		(Key.W, Key.S, Key.Space, Key.B, Key.Q, Key.E, Key.Shift),
		(Key.I, Key.K, Key.H, Key.N, Key.Y, Key.U, Key.O),
		(Key.Up, Key.Down, Key.Enter, Key.Delete, Key.Home, Key.End, Key.Pageup),
		(Key.Kp8, Key.Kp2, Key.Kp5, Key.Kp0, Key.Kp7, Key.Kp9, Key.Kp3)
	};

	public int DeviceSlot(int id) => Array.IndexOf(_devices, id);
	public bool HasGamepad(int slot) => _devices[slot].HasValue;
	public void AssignDevice(int slot, int id) => _devices[slot] = id;

	public Vector2 CursorDirection(int slot, bool allowArrowKeys)
	{
		var movement = Keyboard[slot];
		var placement = PlacementKeys[slot];
		float horizontal = KeyDirection(movement.Left, movement.Right);
		float vertical = KeyDirection(placement.Up, placement.Down);
		if (allowArrowKeys)
		{
			if (horizontal == 0)
				horizontal = KeyDirection(Key.Left, Key.Right);
			if (vertical == 0)
				vertical = KeyDirection(Key.Up, Key.Down);
		}
		if (horizontal == 0)
			horizontal = JoyDirection(slot, JoyButton.DpadLeft, JoyButton.DpadRight, JoyAxis.LeftX);
		if (vertical == 0)
			vertical = JoyDirection(slot, JoyButton.DpadUp, JoyButton.DpadDown, JoyAxis.LeftY);
		return new Vector2(horizontal, vertical);
	}

	public int CycleDirection(InputEvent input, int slot)
	{
		if (MatchButtonPlayer(input, JoyButton.LeftShoulder, index => MatchKeys[index].Previous) == slot)
			return -1;
		return MatchButtonPlayer(input, JoyButton.RightShoulder, index => MatchKeys[index].Next) == slot ? 1 : 0;
	}

	public int CancelPlayer(InputEvent input) => MatchButtonPlayer(input, JoyButton.B, slot => MatchKeys[slot].Cancel);
	public int PlacePlayer(InputEvent input) => MatchButtonPlayer(input, JoyButton.A, slot => PlacementKeys[slot].Confirm);
	public int CancelPlacementPlayer(InputEvent input) =>
		input is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Backspace }
			? 0 : MatchButtonPlayer(input, JoyButton.B, slot => PlacementKeys[slot].Back);

	public int PlacementRotation(InputEvent input, int slot)
	{
		if (MatchButtonPlayer(input, JoyButton.LeftShoulder, index => PlacementKeys[index].Left) == slot)
			return -1;
		return MatchButtonPlayer(input, JoyButton.RightShoulder, index => PlacementKeys[index].Right) == slot ? 1 : 0;
	}

	public bool FastPlacement(int slot) => Input.IsPhysicalKeyPressed(PlacementKeys[slot].Fast)
		|| (_devices[slot] is int id && (Input.IsJoyButtonPressed(id, JoyButton.X)
			|| Input.GetJoyAxis(id, JoyAxis.TriggerRight) > 0.5f));

	private int MatchButtonPlayer(InputEvent input, JoyButton button, Func<int, Key> keyForSlot)
	{
		if (input is InputEventJoypadButton joy && joy.Pressed && joy.ButtonIndex == button)
			return DeviceSlot(joy.Device);
		if (input is InputEventKey { Pressed: true, Echo: false } key)
		{
			for (int slot = 0; slot < MatchKeys.Length; slot++)
				if (keyForSlot(slot) == key.PhysicalKeycode)
					return slot;
		}
		return -1;
	}

	// 左スティックの横入力に使うデッドゾーンを設定する。
	public RunnerInput(float deadzone)
	{
		_deadzone = deadzone;
	}

	// 接続したコントローラーを先頭の空き枠に割り当て、切断時にその枠を解放する。
	public void UpdateDevice(long device, bool connected)
	{
		// 切断した枠だけを空け、残りのコントローラーの割り当てを維持する。
		int id = (int)device;
		int assigned = Array.IndexOf(_devices, id); // すでに割り当てられたプレイヤーの添字。未割り当ては -1。

		if (!connected)
		{
			if (assigned >= 0)
				_devices[assigned] = null;
			return;
		}

		int free = Array.IndexOf(_devices, null); // 最初に空いているプレイヤー枠。空きがなければ -1。
		if (assigned < 0 && free >= 0)
			_devices[free] = id;
	}

	// キーボード、方向キー、左スティックの順に横移動の入力を調べ、-1 から 1 の値で返す。
	public float Direction(int player)
	{
		var keys = Keyboard[player];
		int keyboard = KeyDirection(keys.Left, keys.Right);
		return keyboard != 0 ? keyboard : JoyDirection(player, JoyButton.DpadLeft, JoyButton.DpadRight, JoyAxis.LeftX);
	}

	private static int KeyDirection(Key negative, Key positive) => Convert.ToInt32(Input.IsPhysicalKeyPressed(positive))
		- Convert.ToInt32(Input.IsPhysicalKeyPressed(negative));

	private float JoyDirection(int slot, JoyButton negative, JoyButton positive, JoyAxis axis)
	{
		if (_devices[slot] is not int id)
			return 0;
		int dpad = Convert.ToInt32(Input.IsJoyButtonPressed(id, positive))
			- Convert.ToInt32(Input.IsJoyButtonPressed(id, negative));
		return dpad != 0 ? dpad : ApplyDeadzone(Input.GetJoyAxis(id, axis));
	}

	private float ApplyDeadzone(float axis)
	{
		// デッドゾーン外の入力を再マッピングし、倒し切ったときは最大速度を出せるようにする。
		float magnitude = Mathf.Clamp((Mathf.Abs(axis) - _deadzone) / (1f - _deadzone), 0f, 1f);
		return Mathf.Sign(axis) * magnitude;
	}

	// ジャンプを押したプレイヤーの添字を返す。該当するプレイヤーがいなければ -1 を返す。
	public int JumpPlayer(InputEvent input)
	{
		if (input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.A } button)
			return Array.IndexOf(_devices, button.Device);

		if (input is InputEventKey { Pressed: true, Echo: false } key)
			return Array.FindIndex(Keyboard, controls => controls.Jump == key.PhysicalKeycode);

		return -1;
	}

	// 操作案内に表示する「コントローラー」またはキーボードの割り当てを返す。
	public string Label(int player)
	{
		if (_devices[player].HasValue)
			return "コントローラー";

		return player switch
		{
			0 => "A / D / W",
			1 => "J / L / I",
			2 => "← / → / ↑",
			_ => "テンキー 4 / 6 / 8"
		};
	}

	public string PlacementLabel(int slot, bool allowArrowKeys) => slot switch
	{
		0 when allowArrowKeys => "WASD / 矢印キー  　Space 決定  　B / Backspace 戻る  　Q / E 回転  　Shift 高速・反転",
		0 => "WASD  　Space 決定  　B / Backspace 戻る  　Q / E 回転  　Shift 高速・反転",
		1 => "IJKL  　H 決定  　N 戻る  　Y / U 回転  　O 高速・反転",
		2 => "矢印キー  　Enter 決定  　Delete 戻る  　Home / End 回転  　Page Up 高速・反転",
		_ => "テンキー 8 / 4 / 2 / 6  　5 決定  　0 戻る  　7 / 9 回転  　3 高速・反転"
	};
}
