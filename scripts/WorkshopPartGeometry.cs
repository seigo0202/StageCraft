// 回転したパーツの形状と、床・壁・天井への取り付け位置を計算する。

using System.Linq;
using Godot;

public partial class Workshop
{
    private readonly record struct PartPose(Rect2 Bounds, Vector2 Normal, bool ReverseMotion = false)
    {
        public float Width => Normal.X == 0 ? Bounds.Size.X : Bounds.Size.Y;
        public float Depth => Normal.X == 0 ? Bounds.Size.Y : Bounds.Size.X;

        // 表側の中央を原点に、横方向と取り付け面への深さを指定する。
        public Vector2 FacePoint(float across, float depth) => Bounds.GetCenter()
            + Normal * (Depth / 2 - depth)
            + new Vector2(-Normal.Y, Normal.X) * across;
    }

    private static Vector2 PartDimensions(PartKind kind) => kind switch
    {
        PartKind.Platform => new(96, 16),
        PartKind.Spikes => new(32, 16),
        PartKind.Spring => new(32, 12),
        PartKind.MovingPlatform => new(96, 16),
        PartKind.RotatingBar => BarSize,
        PartKind.BreakablePlatform => new(80, 16),
        _ => throw new System.ArgumentOutOfRangeException(nameof(kind))
    };

    private PartPose PartPreview(PartKind kind, out string status)
    {
        Vector2 dimensions = PartDimensions(kind);
        Vector2 normal = _quarterTurns switch
        {
            0 => Vector2.Up,
            1 => Vector2.Right,
            2 => Vector2.Down,
            _ => Vector2.Left
        };
        Vector2 size = normal.X == 0 ? dimensions : new Vector2(dimensions.Y, dimensions.X);
        Vector2 center = kind == PartKind.RotatingBar ? _cursor : _cursor + normal * dimensions.Y / 2;
        Rect2 bounds = new(center - size / 2, size);

        if (kind is PartKind.Spikes or PartKind.Spring)
        {
            if (!TrySnapAttachment(bounds, normal, out Rect2 attached))
            {
                status = "向きに合う足場の面に合わせてください";
                return new PartPose(bounds, normal);
            }
            bounds = attached;
        }

        var pose = new PartPose(bounds, normal, _reverseMotion);
        Rect2 reserved = ReservedBounds(kind, pose);
        if (!_stage.BuildArea.Encloses(reserved))
            status = "配置範囲の外です";
        else if (_stage.ProtectedAreas.Any(area => OverlapsPart(kind, pose, area)))
            status = "保護範囲には置けません";
        else if (_stage.Platforms.Any(platform => OverlapsPart(kind, pose, platform))
            || _stage.Spikes.Any(spikes => OverlapsPart(kind, pose, spikes))
            || _parts.Any(part => PartsOverlap(kind, pose, part)))
            status = "他の足場やパーツと重なっています";
        else
            status = null;
        return pose;
    }

    private bool TrySnapAttachment(Rect2 bounds, Vector2 normal, out Rect2 attached)
    {
        var supports = _stage.Platforms.Concat(_parts.Where(part => part.Kind == PartKind.Platform)
            .Select(part => part.Pose.Bounds));
        attached = bounds;
        float nearestDistanceSquared = float.PositiveInfinity;
        Vector2 normalAxis = normal.Abs();
        Vector2 tangentAxis = new(normalAxis.Y, normalAxis.X);
        float width = bounds.Size.Dot(tangentAxis);
        float tangentStart = bounds.Position.Dot(tangentAxis);

        foreach (Rect2 support in supports)
        {
            // 取り付け面全体が、足場の一辺に収まることを確認する。
            if (support.Size.Dot(tangentAxis) < width)
                continue;

            Vector2 face = normal.X + normal.Y > 0 ? support.End : support.Position;
            float normalOffset = (face - _cursor).Dot(normalAxis);
            float tangentOffset = Mathf.Clamp(tangentStart, support.Position.Dot(tangentAxis),
                support.End.Dot(tangentAxis) - width) - tangentStart;
            if (Mathf.Abs(normalOffset) > GridSize / 2f || Mathf.Abs(tangentOffset) > GridSize / 2f)
                continue;

            Vector2 offset = normalAxis * normalOffset + tangentAxis * tangentOffset;
            float distanceSquared = offset.LengthSquared();
            if (distanceSquared < nearestDistanceSquared)
            {
                attached.Position = bounds.Position + offset;
                nearestDistanceSquared = distanceSquared;
            }
        }
        return float.IsFinite(nearestDistanceSquared);
    }
}
