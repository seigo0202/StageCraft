using System;
using Godot;

internal sealed class RunnerInput
{
    private static readonly (Key Left, Key Right, Key Jump)[] Keyboard =
    {
        (Key.A, Key.D, Key.W),
        (Key.J, Key.L, Key.I),
        (Key.Left, Key.Right, Key.Up),
        (Key.Kp4, Key.Kp6, Key.Kp8)
    };

    private readonly float _deadzone;
    private readonly int?[] _devices = new int?[Keyboard.Length];

    public RunnerInput(float deadzone)
    {
        _deadzone = deadzone;
    }

    public void UpdateDevice(long device, bool connected)
    {
        // 切断した枠だけを空け、残りのコントローラーの割り当てを維持する。
        int id = (int)device;
        int assigned = Array.IndexOf(_devices, id);

        if (!connected)
        {
            if (assigned >= 0)
                _devices[assigned] = null;
            return;
        }

        int free = Array.IndexOf(_devices, null);
        if (assigned < 0 && free >= 0)
            _devices[free] = id;
    }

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

        float axis = Input.GetJoyAxis(id, JoyAxis.LeftX);
        // デッドゾーン外の入力を再マッピングし、倒し切ったときは最大速度を出せるようにする。
        float magnitude = Mathf.Clamp((Mathf.Abs(axis) - _deadzone) / (1f - _deadzone), 0f, 1f);
        return Mathf.Sign(axis) * magnitude;
    }

    public int JumpPlayer(InputEvent input)
    {
        if (input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.A } button)
            return Array.IndexOf(_devices, button.Device);

        if (input is InputEventKey { Pressed: true, Echo: false } key)
            return Array.FindIndex(Keyboard, controls => controls.Jump == key.PhysicalKeycode);

        return -1;
    }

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
