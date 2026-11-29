// 可動パーツの占有範囲、走行中の状態、当たり判定を扱う。

using System;
using Godot;

public partial class Workshop
{
    private static readonly Vector2 BarSize = new(112, 12);
    private static readonly float BarRadius = BarSize.Length() / 2;

    private static Vector2 MotionAxis(PartPose pose) => new(-pose.Normal.Y, pose.Normal.X);
    private static Vector2 TravelAxis(PartPose pose) => pose.ReverseMotion ? -MotionAxis(pose) : MotionAxis(pose);

    private Rect2 ReservedBounds(PartKind kind, PartPose pose) => kind switch
    {
        PartKind.MovingPlatform => pose.Bounds.Merge(new Rect2(
            pose.Bounds.Position + TravelAxis(pose) * _settings.Gimmicks.TravelDistance, pose.Bounds.Size)),
        PartKind.RotatingBar => new Rect2(pose.Bounds.GetCenter() - Vector2.One * BarRadius, Vector2.One * (2 * BarRadius)),
        _ => pose.Bounds
    };

    private bool OverlapsPart(PartKind kind, PartPose pose, Rect2 area)
    {
        if (kind != PartKind.RotatingBar)
            return ReservedBounds(kind, pose).Intersects(area);

        Vector2 center = pose.Bounds.GetCenter();
        return center.DistanceSquaredTo(center.Clamp(area.Position, area.End)) < BarRadius * BarRadius;
    }

    private bool PartsOverlap(PartKind kind, PartPose pose, PlacedPart existing)
    {
        if (kind == PartKind.RotatingBar && existing.Kind == PartKind.RotatingBar)
            return pose.Bounds.GetCenter().DistanceSquaredTo(existing.Pose.Bounds.GetCenter()) < 4 * BarRadius * BarRadius;
        if (existing.Kind == PartKind.RotatingBar)
            return OverlapsPart(existing.Kind, existing.Pose, ReservedBounds(kind, pose));
        return OverlapsPart(kind, pose, ReservedBounds(existing.Kind, existing.Pose));
    }

    private void ResetGimmicks()
    {
        foreach (PlacedPart part in _parts)
        {
            part.MotionTime = 0;
            part.BreakTime = null;
            if (part.Kind == PartKind.MovingPlatform)
            {
                part.Body.Position = Vector2.Zero;
                part.Body.ResetPhysicsInterpolation();
            }
            else if (part.Kind == PartKind.BreakablePlatform)
                part.Body.CollisionLayer = 1;
        }
    }

    private void AdvanceGimmicks(double delta)
    {
        foreach (PlacedPart part in _parts)
        {
            switch (part.Kind)
            {
                case PartKind.MovingPlatform:
                    part.MotionTime += delta;
                    float distance = _settings.Gimmicks.TravelDistance;
                    float cycle = (float)(part.MotionTime * _settings.Gimmicks.TravelSpeed % (2.0 * distance));
                    part.Body.Position = TravelAxis(part.Pose) * Math.Min(cycle, 2 * distance - cycle);
                    break;
                case PartKind.RotatingBar:
                    part.MotionTime += delta;
                    break;
                case PartKind.BreakablePlatform when !part.Broken && part.BreakTime.HasValue:
                    part.BreakTime -= delta;
                    if (part.Broken)
                    {
                        part.Body.CollisionLayer = 0;
                        PlayFeedback(Feedback.Collapse, part.Pose.Bounds.GetCenter(), SlotColor(part.Owner));
                    }
                    break;
            }
        }
    }

    private Vector2 BarAxis(PartPose pose, double time)
    {
        float cycleSeconds = _settings.Gimmicks.BarCycleSeconds;
        float direction = pose.ReverseMotion ? -1 : 1;
        return MotionAxis(pose).Rotated((float)(time % cycleSeconds / cycleSeconds) * Mathf.Tau * direction);
    }

    private bool BarTouches(PlacedPart part, Rect2 bounds)
    {
        Vector2 axis = BarAxis(part.Pose, part.MotionTime);
        Vector2 across = new(-axis.Y, axis.X);
        Vector2 offset = bounds.GetCenter() - part.Pose.Bounds.GetCenter();
        Vector2 runnerHalf = bounds.Size / 2;
        Vector2 barHalf = BarSize / 2;
        // 2つの矩形を、それぞれの辺に垂直な4軸に投影する。
        return Mathf.Abs(offset.X) <= runnerHalf.X + Mathf.Abs(axis.X) * barHalf.X + Mathf.Abs(across.X) * barHalf.Y
            && Mathf.Abs(offset.Y) <= runnerHalf.Y + Mathf.Abs(axis.Y) * barHalf.X + Mathf.Abs(across.Y) * barHalf.Y
            && Mathf.Abs(offset.Dot(axis)) <= barHalf.X + runnerHalf.Dot(axis.Abs())
            && Mathf.Abs(offset.Dot(across)) <= barHalf.Y + runnerHalf.Dot(across.Abs());
    }
}
