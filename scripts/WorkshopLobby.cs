// タイトルと参加画面を表示し、参加・色選択・準備完了を管理する。

using System;
using System.Linq;
using Godot;

public partial class Workshop
{
    // P1 から順に割り当てる、キャラクターと画面表示の色。
    private static readonly Color[] PlayerColors =
    {
        new("#6fe5d1"), new("#ffae72"), new("#b6a0ff"), new("#f6dc78")
    };

    private static readonly int[] AllPlayerSlots = { 0, 1, 2, 3 };
    private readonly bool[] _joined = new bool[4];
    private readonly bool[] _joinedWithPad = new bool[4];
    private readonly bool[] _ready = new bool[4];
    private readonly int[] _colorIndices = { 0, 1, 2, 3 };

    private void ResetLobby()
    {
        _participants = Array.Empty<int>();
        Array.Clear(_joined);
        Array.Clear(_joinedWithPad);
        Array.Clear(_ready);
        for (int slot = 0; slot < _colorIndices.Length; slot++)
            _colorIndices[slot] = slot;

        foreach (int device in Input.GetConnectedJoypads())
            _input.UpdateDevice(device, true);
    }

    // 接続変更を反映し、空いた枠があれば接続済みの未割り当てコントローラーを割り当てる。
    private void OnJoyConnectionChanged(long device, bool connected)
    {
        int slot = _input.DeviceSlot((int)device);
        if (MatchMode && _phase is not (Phase.Title or Phase.Join))
        {
            if (!connected)
                _input.UpdateDevice(device, false);
            return;
        }

        _input.UpdateDevice(device, connected);
        if (MatchMode && !connected && slot >= 0 && _joinedWithPad[slot])
            LeaveLobby(slot);
        foreach (int connectedDevice in Input.GetConnectedJoypads())
        {
            if (connected || connectedDevice != device)
                _input.UpdateDevice(connectedDevice, true);
        }
        if (MatchMode)
            StartWhenReady();
        QueueRedraw();
    }

    private void HandleLobbyInput(InputEvent input, int confirm, int cancel)
    {
        if (confirm >= 0)
        {
            if (!_joined[confirm])
            {
                _joined[confirm] = true;
                _joinedWithPad[confirm] = input is InputEventJoypadButton;
                SelectLobbyColor(confirm, 1, keepCurrent: true);
            }
            else
                _ready[confirm] = !_ready[confirm];
        }
        else if (cancel >= 0 && _joined[cancel])
        {
            if (_ready[cancel])
                _ready[cancel] = false;
            else
                LeaveLobby(cancel);
        }
        else if (cancel >= 0 && !_joined.Any(joined => joined))
        {
            ShowTitle();
            return;
        }
        else
        {
            foreach (int slot in AllPlayerSlots)
            {
                if (!_joined[slot] || _ready[slot])
                    continue;
                int change = _input.CycleDirection(input, slot);
                if (change != 0)
                    SelectLobbyColor(slot, change);
            }
        }

        StartWhenReady();
    }

    private void StartWhenReady()
    {
        if (_phase != Phase.Join || _joined.Count(joined => joined) < 2
            || AllPlayerSlots.Any(slot => _joined[slot] && !_ready[slot]))
            return;

        _participants = AllPlayerSlots.Where(slot => _joined[slot]).ToArray();
        StartMatch();
    }

    private void LeaveLobby(int slot)
    {
        _joined[slot] = false;
        _joinedWithPad[slot] = false;
        _ready[slot] = false;
    }

    private void SelectLobbyColor(int slot, int direction, bool keepCurrent = false)
    {
        int color = _colorIndices[slot];
        if (!keepCurrent)
            color += direction;
        for (int attempt = 0; attempt < PlayerColors.Length; attempt++, color += direction)
        {
            int index = Mathf.PosMod(color, PlayerColors.Length);
            if (!AllPlayerSlots.Any(other => other != slot && _joined[other] && _colorIndices[other] == index))
            {
                _colorIndices[slot] = index;
                return;
            }
        }
    }

    private Color SlotColor(int slot) => PlayerColors[_colorIndices[slot]];

    private void DrawLobby()
    {
        DrawRect(new Rect2(0, 0, 1920, 1080), new Color(Panel, 0.82f));
        Write("プレイヤー参加", 112, 219, 72, Ink);
        Write("A / × またはジャンプキーで参加。全員が参加したら準備完了にしてください。", 116, 278, 27, Muted);

        foreach (int slot in AllPlayerSlots)
        {
            float x = 112 + slot * 430;
            Color color = SlotColor(slot);
            DrawPanel(new Rect2(x, 333, 412, 300));
            DrawRect(new Rect2(x, 333, 412, 6), _joined[slot] ? color : Border);
            Write($"P{slot + 1}", x + 26, 404, 42, _joined[slot] ? color : Ink);
            Write(_input.HasGamepad(slot) ? "コントローラー接続済み" : "キーボードで参加可能", x + 27, 454, 22, Muted);
            Write(_input.Label(slot), x + 27, 495, 20, Muted);
            string state = _ready[slot] ? "準備完了" : _joined[slot] ? "色選択・準備待ち" : "参加待ち";
            Write(state, x + 27, 577, 23, _joined[slot] ? color : Ink);
        }

        Write("L1 / R1 色選択  　A / × 参加・準備完了  　B / ○ 取り消し", 116, 700, 25, Ink);
        Write("キーボードで色選択   P1 Q/R   P2 Y/O   P3 Home/End   P4 テンキー 7/3", 116, 750, 22, Muted);
        Write("取り消し   P1 S   P2 N   P3 Delete   P4 テンキー 0  　Esc タイトルへ", 116, 793, 22, Muted);
    }
}
