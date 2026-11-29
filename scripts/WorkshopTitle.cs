// タイトル画面を描画し、試合で使うステージを選択する。

using System;
using System.IO;
using System.Linq;
using Godot;

public partial class Workshop
{
    private StageDefinition[] _stageChoices = Array.Empty<StageDefinition>();
    private int _stageIndex;

    private void LoadStageChoices()
    {
        StageDefinition defaultStage = Stage ?? GD.Load<StageDefinition>("res://stages/workshop.tres");
        _stageChoices = MatchMode
            ? new[] { defaultStage }.Concat(AdditionalStages).ToArray()
            : new[] { defaultStage };
        foreach (StageDefinition choice in _stageChoices)
        {
            if ((choice?.SpawnPoints?.Length ?? 0) < _players.Length)
                throw new InvalidDataException($"ステージ「{choice?.DisplayName}」に4人分の開始位置を設定してください。");
        }
        _stage = defaultStage;
    }

    private void ChangeStageSelection(InputEvent input)
    {
        if (_stageChoices.Length < 2)
            return;

        int direction = input switch
        {
            InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Left } => -1,
            InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Right } => 1,
            InputEventJoypadButton { Pressed: true } button when _input.DeviceSlot(button.Device) >= 0
                => button.ButtonIndex switch
                {
                    JoyButton.DpadLeft or JoyButton.LeftShoulder => -1,
                    JoyButton.DpadRight or JoyButton.RightShoulder => 1,
                    _ => 0
                },
            _ => 0
        };
        if (direction == 0)
            return;

        _stageIndex = Mathf.PosMod(_stageIndex + direction, _stageChoices.Length);
        _stage = _stageChoices[_stageIndex];
        CreateCourse();
    }

    private void DrawTitle()
    {
        DrawRect(new Rect2(0, 0, 1920, 1080), new Color(Panel, HasTheater ? 0.36f : 0.7f));
        DrawPanel(new Rect2(436, 238, 1048, 600));
        Center("ステージクラフト", 400, 100, Ink);
        string description = SkipLobby
            ? "デバッグプレイ（P1のみ）"
            : $"2〜4人で遊べる全{_settings.Match.Rounds}ラウンドのローカル対戦";
        Center(description, 453, 27, Muted);

        DrawPanel(new Rect2(610, 495, 700, 82));
        string stage = _stageChoices.Length > 1 ? $"‹   {_stage.DisplayName}   ›" : _stage.DisplayName;
        Center(stage, 548, 32, Ink);
        if (_stageChoices.Length > 1)
            Center("← / → または L1 / R1 でステージ切替", 616, 23, Muted);
        Center(_stage.Description, 665, 23, Muted);

        DrawRect(new Rect2(694, 711, 532, 72), Card);
        Center(SkipLobby ? "はじめる   P1の A / × または Enter" : "はじめる   A / × / Enter", 757, 27, Valid);
        if (HasTheater)
        {
            for (int slot = 0; slot < PlayerColors.Length; slot++)
                CircusCast.Draw(this, CastAtlas, slot, new Vector2(681 + slot * 186, 945), new Vector2(99, 93));
        }
    }
}
