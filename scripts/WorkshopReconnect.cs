// 切断された参加者の枠を保持し、接続した機器からの明示的な再参加を受け付ける。

using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class Workshop
{
    private readonly SortedSet<int> _missingPads = new();
    private readonly HashSet<int> _connectedPads = new();
    private Node2D _reconnectOverlay;

    private bool AwaitingGamepad => _missingPads.Count != 0;

    private void CreateReconnectOverlay()
    {
        _reconnectOverlay = new Node2D { ZIndex = 10 };
        _reconnectOverlay.Draw += DrawReconnectOverlay;
        AddChild(_reconnectOverlay, @internal: InternalMode.Back);
    }

    private void HandleMatchConnection(int device, int slot, bool connected)
    {
        if (connected)
            return;

        _input.UpdateDevice(device, false);
        if (slot >= 0 && _participants.Contains(slot) && _joinedWithPad[slot])
        {
            _missingPads.Add(slot);
            _reconnectOverlay.QueueRedraw();
        }
    }

    private void HandleReconnectInput(InputEvent input)
    {
        if (input is not InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Start } button
            || !_connectedPads.Contains(button.Device) || _input.DeviceSlot(button.Device) >= 0)
            return;

        int slot = _missingPads.Min;
        _input.AssignDevice(slot, button.Device);
        _missingPads.Remove(slot);
        _reconnectOverlay.QueueRedraw();
    }

    private void DrawReconnectOverlay()
    {
        if (!AwaitingGamepad)
            return;

        string slots = string.Join("、", _missingPads.Select(slot => $"P{slot + 1}"));
        _reconnectOverlay.DrawRect(new Rect2(0, 0, 1920, 1080), new Color(Panel, 0.78f));
        var box = new Rect2(440, 365, 1040, 308);
        _reconnectOverlay.DrawRect(box, Panel);
        _reconnectOverlay.DrawRect(box, Border, false, 2);
        DrawReconnectText($"コントローラー切断  {slots}", 452, 42, Ink);
        DrawReconnectText($"P{_missingPads.Min + 1} のコントローラーを接続してください", 536, 28, SlotColor(_missingPads.Min));
        DrawReconnectText("接続したコントローラーで START / OPTIONS を押すと同じ枠に戻れます", 598, 23, Muted);
    }

    private void DrawReconnectText(string text, float y, int size, Color color)
    {
        float x = (1920 - TextFont.GetStringSize(text, fontSize: size).X) / 2;
        _reconnectOverlay.DrawString(TextFont, new Vector2(x, y), text, fontSize: size, modulate: color);
    }
}
