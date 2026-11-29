// 配置の手番と候補を管理し、置ける場所を判定してパーツを設置する。

using System;
using System.Collections.Generic;
using Godot;

public partial class Workshop
{
    private enum PartKind { Platform, Spikes, Spring }

    private sealed record PlacedPart(PartKind Kind, PartPose Pose, int Owner, StaticBody2D Body);

    private const int GridSize = 16;

    private readonly List<PlacedPart> _parts = new();
    private PartKind[] _candidates = Array.Empty<PartKind>();
    private int _candidateIndex;
    private int _quarterTurns;
    private int _buildTurn;
    private double _cursorRepeat;
    private Vector2 _cursor;
    private Vector2 _lastCursorDirection;

    private int BuildPlayer => _participants[_buildTurn];
    private PartKind CurrentPart => _candidates[_candidateIndex];

    private void HandleBuildInput(InputEvent input, int confirm, int cancel)
    {
        if (confirm == BuildPlayer)
            TryPlacePart();
        else if (cancel == BuildPlayer)
            NextBuildTurn();
        else if (_input.RotatePlacementPlayer(input) == BuildPlayer)
            _quarterTurns = (_quarterTurns + 1) % 4;
        else
        {
            int change = _input.CycleDirection(input, BuildPlayer);
            if (change != 0)
                _candidateIndex = Mathf.PosMod(_candidateIndex + change, _candidates.Length);
        }
    }

    private void StartBuild()
    {
        _round++;
        _phase = Phase.Building;
        _buildTurn = 0;
        BeginBuildTurn();
    }

    private void BeginBuildTurn()
    {
        // 候補が足場・トゲ・バネの3種だけなので、通常時は表示順を抽選する。
        _candidates = _roundsWithoutGoal >= 3
            ? new[] { PartKind.Platform, PartKind.Spring }
            : new[] { PartKind.Platform, PartKind.Spikes, PartKind.Spring };
        Random.Shared.Shuffle(_candidates.AsSpan());
        _candidateIndex = 0;
        _quarterTurns = 0;
        _cursor = _stage.InitialCursor;
        _lastCursorDirection = Vector2.Zero;
        _cursorRepeat = 0;
    }

    private void NextBuildTurn()
    {
        _buildTurn++;
        if (_buildTurn >= _participants.Length)
            PrepareRace(_participants);
        else
            BeginBuildTurn();
    }

    private void MoveBuildCursor(double delta)
    {
        Vector2 axis = _input.CursorDirection(BuildPlayer, allowArrowKeys: SkipLobby);
        var direction = new Vector2(
            Mathf.Abs(axis.X) > 0.25f ? Mathf.Sign(axis.X) : 0,
            Mathf.Abs(axis.Y) > 0.25f ? Mathf.Sign(axis.Y) : 0);
        _cursorRepeat -= delta;
        if (direction != Vector2.Zero && (direction != _lastCursorDirection || _cursorRepeat <= 0))
        {
            _cursor = (_cursor + direction * GridSize).Clamp(_stage.BuildArea.Position, _stage.BuildArea.End);
            _cursorRepeat = direction == _lastCursorDirection ? 0.045 : 0.18;
        }
        _lastCursorDirection = direction;
    }

    private void TryPlacePart()
    {
        PartKind kind = CurrentPart;
        PartPose pose = PartPreview(kind, out string status);
        if (status is not null)
            return;

        StaticBody2D body = kind is PartKind.Platform or PartKind.Spring ? AddSolidPlatform(pose.Bounds) : null;
        _parts.Add(new PlacedPart(kind, pose, BuildPlayer, body));
        NextBuildTurn();
    }

    private void ClearParts()
    {
        foreach (PlacedPart part in _parts)
            part.Body?.QueueFree();
        _parts.Clear();
    }
}
