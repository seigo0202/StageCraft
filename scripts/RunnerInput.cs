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
        int keyboard = Convert.ToInt32(Input.IsPhysicalKeyPressed(keys.Right))
            - Convert.ToInt32(Input.IsPhysicalKeyPressed(keys.Left));
        if (keyboard != 0 || _devices[player] is not int id)
            return keyboard;

        int dpad = Convert.ToInt32(Input.IsJoyButtonPressed(id, JoyButton.DpadRight))
            - Convert.ToInt32(Input.IsJoyButtonPressed(id, JoyButton.DpadLeft));
        if (dpad != 0)
            return dpad;

        float axis = Input.GetJoyAxis(id, JoyAxis.LeftX); // 左スティックの横入力。左端が -1、右端が 1。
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

    // 操作案内に表示する「GAMEPAD」またはキーボードの割り当てを返す。
    public string Label(int player)
    {
        if (_devices[player].HasValue)
            return "GAMEPAD";

        return player switch
        {
            0 => "A / D / W",
            1 => "J / L / I",
            2 => "LEFT / RIGHT / UP",
            _ => "NUM 4 / 6 / 8"
        };
    }
}
