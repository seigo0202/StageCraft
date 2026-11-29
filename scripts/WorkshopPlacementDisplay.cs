// 配置グリッドや保護範囲、パーツのプレビューを描画する。

using Godot;

public partial class Workshop
{
    private Vector2[] _buildGrid;

    private void DrawPlacement()
    {
        DrawMultiline(_buildGrid ??= CreateBuildGrid(_stage.BuildArea), new Color(Muted, 0.10f));

        foreach (Rect2 area in _stage.ProtectedAreas)
        {
            DrawRect(area, new Color(Invalid, 0.11f));
            DrawRect(area, new Color(Invalid, 0.60f), false, 2);
        }

        PartKind kind = CurrentPart;
        PartPose preview = PartPreview(kind, out string status);
        Color indicator = status is null ? Valid : Invalid;
        DrawPart(kind, preview, new Color(indicator, 0.8f));
        DrawRect(preview.Bounds.Grow(3), indicator, false, 2);
        DrawLine(_cursor - new Vector2(6, 0), _cursor + new Vector2(6, 0), indicator, 2);
        DrawLine(_cursor - new Vector2(0, 6), _cursor + new Vector2(0, 6), indicator, 2);
    }

    private static Vector2[] CreateBuildGrid(Rect2 bounds)
    {
        var points = new System.Collections.Generic.List<Vector2>();
        for (float x = bounds.Position.X; x <= bounds.End.X; x += GridSize)
        {
            points.Add(new Vector2(x, bounds.Position.Y));
            points.Add(new Vector2(x, bounds.End.Y));
        }
        for (float y = bounds.Position.Y; y <= bounds.End.Y; y += GridSize)
        {
            points.Add(new Vector2(bounds.Position.X, y));
            points.Add(new Vector2(bounds.End.X, y));
        }
        return points.ToArray();
    }

    private void DrawPart(PartKind kind, PartPose pose, Color owner)
    {
        DrawRect(pose.Bounds, new Color(owner, owner.A * 0.38f));
        if (kind == PartKind.Spikes)
        {
            float halfWidth = pose.Width / 2;
            for (int i = -1; i <= 0; i++)
            {
                DrawColoredPolygon(new[]
                {
                    pose.FacePoint(i * halfWidth, pose.Depth),
                    pose.FacePoint((i + 0.5f) * halfWidth, 0),
                    pose.FacePoint((i + 1) * halfWidth, pose.Depth)
                }, owner);
            }
        }
        else
        {
            DrawLine(pose.FacePoint(-pose.Width / 2, 0), pose.FacePoint(pose.Width / 2, 0), owner, 3);
            if (kind == PartKind.Spring)
            {
                DrawPolyline(new[] { pose.FacePoint(-6, 8), pose.FacePoint(0, 3), pose.FacePoint(6, 8) }, owner, 2);
            }
        }
    }

    private void DrawBuildHeader()
    {
        Write($"P{BuildPlayer + 1} の配置", 490, 66, 33, SlotColor(BuildPlayer));
        Write($"向き {_quarterTurns * 90}°", 1392, 67, 26, Ink);
        for (int i = 0; i < _candidates.Length; i++)
        {
            float x = 490 + 286 * i;
            bool selected = i == _candidateIndex;
            DrawRect(new Rect2(x, 85, 268, 52), selected ? SlotColor(BuildPlayer) : Card);
            Write(PartLabel(_candidates[i]), x + 15, 119, 22, selected ? Panel : Ink);
        }

        PartPreview(CurrentPart, out string status);
        Write(status ?? "配置できます", 1392, 110, 24, status is null ? Valid : Invalid);
    }

    private void DrawBuildControls()
    {
        Write("左スティック / 方向キー 移動  　L1 / R1 候補切替  　X / □ 回転  　A / × 配置  　B / ○ スキップ", 72, 1020, 23, Ink);
        Write(_input.PlacementLabel(BuildPlayer, allowArrowKeys: SkipLobby), 72, 1055, 20, Muted);
    }

    private static string PartLabel(PartKind kind) => kind switch
    {
        PartKind.Platform => "通常足場",
        PartKind.Spikes => "トゲ",
        _ => "バネ"
    };
}
