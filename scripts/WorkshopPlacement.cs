// 配置の手番と候補を管理し、置ける場所を判定してパーツを設置する。

using System;
using System.Collections.Generic;
using Godot;

public partial class Workshop
{
    private enum PartKind { Platform, Spikes, Spring, MovingPlatform, RotatingBar, BreakablePlatform }

    private sealed record PlacedPart(PartKind Kind, PartPose Pose, int Owner, StaticBody2D Body)
    {
        public double MotionTime;
        public double? BreakTime;
        public bool Broken => BreakTime is <= 0;
    }

    private const int GridSize = 16;
    private static readonly PartKind[] BuildParts = Enum.GetValues<PartKind>();

    private readonly List<PlacedPart> _parts = new();
    private int _partIndex;
    private bool _placingPart;
    private bool _reverseMotion;
    private int _quarterTurns;
    private int _buildTurn;
    private double _cursorRepeat;
    private Vector2 _cursor;
    private Vector2 _lastCursorDirection;

    private int BuildPlayer => _participants[_buildTurn];
    private PartKind CurrentPart => BuildParts[_partIndex];

    private void HandleBuildInput(InputEvent input, int confirm, int cancel)
    {
        if (confirm == BuildPlayer)
        {
            if (_placingPart)
                TryPlacePart();
            else
            {
                _placingPart = true;
                _cursorRepeat = 0.18;
            }
        }
        else if (cancel == BuildPlayer)
        {
            if (_placingPart)
                _placingPart = false;
            else
                NextBuildTurn();
        }
        else if (_placingPart)
        {
            int turn = _input.PlacementRotation(input, BuildPlayer);
            if (turn == 0)
                return;

            if (!_input.FastPlacement(BuildPlayer))
                _quarterTurns = Mathf.PosMod(_quarterTurns + turn, 4);
            else if (CurrentPart is PartKind.MovingPlatform or PartKind.RotatingBar)
                _reverseMotion = !_reverseMotion;
            else if (CurrentPart is PartKind.Spikes or PartKind.Spring
                && (_quarterTurns % 2 == 1) == (turn < 0))
                _quarterTurns = (_quarterTurns + 2) % 4;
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
        _partIndex = 0;
        _placingPart = false;
        _reverseMotion = false;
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
            _placingPart && Mathf.Abs(axis.Y) > 0.25f ? Mathf.Sign(axis.Y) : 0);
        _cursorRepeat -= delta;
        if (direction != Vector2.Zero && (direction != _lastCursorDirection || _cursorRepeat <= 0))
        {
            if (_placingPart)
            {
                float step = _input.FastPlacement(BuildPlayer) ? GridSize * 2 : GridSize;
                _cursor = (_cursor + direction * step).Clamp(_stage.BuildArea.Position, _stage.BuildArea.End);
            }
            else
            {
                _partIndex = Mathf.PosMod(_partIndex + (int)direction.X, BuildParts.Length);
                _quarterTurns = 0;
                _reverseMotion = false;
            }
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

        StaticBody2D body = kind switch
        {
            PartKind.MovingPlatform => AddSolidPlatform(pose.Bounds, moving: true),
            PartKind.Platform or PartKind.Spring or PartKind.BreakablePlatform => AddSolidPlatform(pose.Bounds),
            _ => null
        };
        _parts.Add(new PlacedPart(kind, pose, BuildPlayer, body));
        PlayFeedback(Feedback.Placement, pose.Bounds.GetCenter(), SlotColor(BuildPlayer));
        NextBuildTurn();
    }

    private void ClearParts()
    {
        foreach (PlacedPart part in _parts)
        {
            if (part.Body is null)
                continue;
            RemoveChild(part.Body);
            part.Body.QueueFree();
        }
        _parts.Clear();
    }
}
