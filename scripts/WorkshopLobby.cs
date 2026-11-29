// 参加画面を表示し、参加・配役・準備完了を管理する。

using System;
using System.Linq;
using Godot;

public partial class Workshop
{
    // アトラスの配役順に割り当てる、キャラクターと画面表示の色。
    private static readonly Color[] PlayerColors =
    {
        new("#6fe5d1"), new("#ffae72"), new("#f6dc78"), new("#b6a0ff")
    };

    private static readonly int[] AllPlayerSlots = { 0, 1, 2, 3 };
    private readonly bool[] _joined = new bool[4];
    private readonly bool[] _joinedWithPad = new bool[4];
    private readonly bool[] _ready = new bool[4];
    private readonly int[] _actorIndices = { 0, 1, 2, 3 };

    private void ResetLobby()
    {
        _participants = Array.Empty<int>();
        Array.Clear(_joined);
        Array.Clear(_joinedWithPad);
        Array.Clear(_ready);
        for (int slot = 0; slot < _actorIndices.Length; slot++)
            _actorIndices[slot] = slot;

        _missingPads.Clear();
        _reconnectOverlay.QueueRedraw();
        foreach (int device in _connectedPads.Order())
            _input.UpdateDevice(device, true);
    }

    // 接続変更を反映し、空いた枠があれば接続済みの未割り当てコントローラーを割り当てる。
    private void OnJoyConnectionChanged(long device, bool connected)
    {
        int id = (int)device;
        int slot = _input.DeviceSlot(id);
        if (connected)
            _connectedPads.Add(id);
        else
            _connectedPads.Remove(id);
        if (MatchMode && _phase is not (Phase.Title or Phase.Join))
        {
            HandleMatchConnection(id, slot, connected);
            return;
        }

        _input.UpdateDevice(device, connected);
        if (MatchMode && !connected && slot >= 0 && _joinedWithPad[slot])
            LeaveLobby(slot);
        foreach (int connectedDevice in _connectedPads.Order())
            _input.UpdateDevice(connectedDevice, true);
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
                SelectLobbyActor(confirm, 1, keepCurrent: true);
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
                    SelectLobbyActor(slot, change);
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

    private void SelectLobbyActor(int slot, int direction, bool keepCurrent = false)
    {
        int actor = _actorIndices[slot];
        if (!keepCurrent)
            actor += direction;
        for (int attempt = 0; attempt < PlayerColors.Length; attempt++, actor += direction)
        {
            int index = Mathf.PosMod(actor, PlayerColors.Length);
            if (!AllPlayerSlots.Any(other => other != slot && _joined[other] && _actorIndices[other] == index))
            {
                _actorIndices[slot] = index;
                return;
            }
        }
    }

    private Color SlotColor(int slot) => PlayerColors[_actorIndices[slot]];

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
            string state = _ready[slot] ? "準備完了" : _joined[slot] ? "キャラ選択・準備待ち" : "参加待ち";
            Write(state, x + 27, 577, 23, _joined[slot] ? color : Ink);
            if (CastAtlas is not null)
            {
                int actor = _actorIndices[slot];
                var feet = new Vector2(x + 325, 544);
                CircusCast.Draw(this, CastAtlas, actor, feet, new Vector2(132, 154));
                string name = CircusCast.Name(actor);
                float labelWidth = TextFont.GetStringSize(name, fontSize: 18).X;
                Write(name, feet.X - labelWidth / 2, 583, 18, color);
            }
        }

        Write("L1 / R1 キャラ選択  　A / × 参加・準備完了  　B / ○ 取り消し", 116, 700, 25, Ink);
        Write("キーボードでキャラ選択   P1 Q/R   P2 Y/O   P3 Home/End   P4 テンキー 7/3", 116, 750, 22, Muted);
        Write("取り消し   P1 S   P2 N   P3 Delete   P4 テンキー 0  　Esc タイトルへ", 116, 793, 22, Muted);
    }
}
