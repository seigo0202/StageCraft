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
        Color range = new(indicator, 0.52f);
        if (kind == PartKind.RotatingBar)
            DrawArc(preview.Bounds.GetCenter(), BarRadius, 0, Mathf.Tau, 48, range, 2, true);
        else if (kind == PartKind.MovingPlatform)
            DrawRect(ReservedBounds(kind, preview), range, false, 2);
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

    private void DrawPlacedPart(PlacedPart part)
    {
        Color owner = SlotColor(part.Owner);
        bool building = _phase == Phase.Building;
        if (!building && part.Broken)
            return;

        PartPose pose = part.Pose;
        if (part.Kind == PartKind.RotatingBar)
        {
            DrawBar(pose.Bounds.GetCenter(), BarAxis(pose, building ? 0 : part.MotionTime), owner);
            return;
        }
        if (!building && part.Kind == PartKind.MovingPlatform)
            pose = pose with { Bounds = new Rect2(pose.Bounds.Position + part.Body.Position, pose.Bounds.Size) };
        if (!building && part.BreakTime is double remaining)
            owner = owner.Lerp(Invalid, 1 - (float)(remaining / _settings.Gimmicks.BreakDelay));
        if (HasTheater)
        {
            if (part.Kind == PartKind.MovingPlatform)
            {
                Vector2 start = part.Pose.Bounds.GetCenter();
                Vector2 end = start + TravelAxis(part.Pose) * _settings.Gimmicks.TravelDistance;
                DrawDashedLine(start, end, new Color(CanvasCloth, 0.76f), 2, 8);
                DrawCircle(end, 3, CanvasCloth);
            }
            DrawTheaterPart(part.Kind, pose, owner);
        }
        else
            DrawPart(part.Kind, pose, owner);
    }

    private void DrawBar(Vector2 center, Vector2 axis, Color owner)
    {
        Vector2 along = axis * BarSize.X / 2;
        Vector2 across = new Vector2(-axis.Y, axis.X) * BarSize.Y / 2;
        DrawColoredPolygon(new[] { center - along - across, center + along - across,
            center + along + across, center - along + across }, HasTheater ? HazardCloth : new Color("#e75f57"));
        if (HasTheater)
        {
            for (int i = -2; i <= 2; i++)
            {
                Vector2 stripe = center + axis * i * 20;
                DrawLine(stripe - across, stripe + across, CanvasCloth, 9);
            }
        }
        DrawCircle(center, 8, Panel);
        DrawCircle(center, 5, owner);
    }

    private void DrawPart(PartKind kind, PartPose pose, Color owner)
    {
        if (kind == PartKind.RotatingBar)
        {
            DrawBar(pose.Bounds.GetCenter(), MotionAxis(pose), owner);
            return;
        }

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
            else if (kind == PartKind.MovingPlatform)
            {
                float sign = pose.ReverseMotion ? -1 : 1;
                DrawPolyline(new[] { pose.FacePoint(-6 * sign, 4), pose.FacePoint(0, 8), pose.FacePoint(-6 * sign, 12) }, owner, 2);
                DrawPolyline(new[] { pose.FacePoint(3 * sign, 4), pose.FacePoint(9 * sign, 8), pose.FacePoint(3 * sign, 12) }, owner, 2);
            }
            else if (kind == PartKind.BreakablePlatform)
            {
                DrawPolyline(new[] { pose.FacePoint(-9, 0), pose.FacePoint(-2, 6), pose.FacePoint(-6, 9),
                    pose.FacePoint(2, 16) }, owner, 2);
            }
        }
    }

    private void DrawBuildHeader()
    {
        Color active = SlotColor(BuildPlayer);
        Write(_placingPart ? $"P{BuildPlayer + 1}  配置する" : $"P{BuildPlayer + 1}  ギミックを選ぶ", 490, 60, 31, active);
        if (_placingPart)
        {
            PartPreview(CurrentPart, out string status);
            string orientation = CurrentPart == PartKind.RotatingBar
                ? (_reverseMotion ? "反時計回り" : "時計回り")
                : $"向き {_quarterTurns * 90}°";
            Write(orientation, 1100, 60, 22, Muted);
            Write(status ?? "配置できます", 1320, 60, 23, status is null ? Valid : Invalid);
        }

        for (int i = 0; i < BuildParts.Length; i++)
        {
            float x = 490 + 226 * i;
            bool selected = i == _partIndex;
            var tile = new Rect2(x, 81, 214, 66);
            DrawRect(tile, selected ? new Color(active, 0.18f) : Card);
            DrawRect(tile, selected ? active : Border, false, selected ? 3 : 1);
            PartKind kind = BuildParts[i];
            Vector2 size = PartDimensions(kind);
            float scale = 47 / size.X;
            DrawSetTransform(new Vector2(x + 36, 114), scale: Vector2.One * scale);
            var pose = new PartPose(new Rect2(-size / 2, size), Vector2.Up);
            Color icon = selected ? active : Muted;
            if (HasTheater && kind != PartKind.RotatingBar)
                DrawTheaterPart(kind, pose, icon);
            else
                DrawPart(kind, pose, icon);
            DrawSetTransform(Vector2.Zero);
            Write(PartLabel(kind), x + 70, 121, 21, selected ? Ink : Muted);
        }
    }

    private void DrawBuildControls()
    {
        string controls = _placingPart
            ? "左スティック / 方向キー 移動  　L1 / R1 回転  　X / □ / RT / R2 高速・回転と同時に反転  　A / × 設置  　B / ○ 選択に戻る"
            : "左スティック / 方向キーの左右で選ぶ  　A / × 決定  　B / ○ 手番をスキップ";
        Write(controls, 72, 1020, 23, Ink);
        Write(_input.PlacementLabel(BuildPlayer, allowArrowKeys: SkipLobby), 72, 1055, 20, Muted);
    }

    private static string PartLabel(PartKind kind) => kind switch
    {
        PartKind.Platform => "通常足場",
        PartKind.Spikes => "トゲ",
        PartKind.Spring => "バネ",
        PartKind.MovingPlatform => "動く足場",
        PartKind.RotatingBar => "回転バー",
        PartKind.BreakablePlatform => "壊れる足場",
        _ => throw new System.ArgumentOutOfRangeException(nameof(kind))
    };
}
