// 書き割りを使うステージの背景と舞台装置を描画する。

using Godot;

public partial class Workshop
{
    private static readonly Color Timber = new("#ae7149");
    private static readonly Color TimberEdge = new("#edb983");
    private static readonly Color TimberShadow = new("#6b4434");
    private static readonly Color CanvasCloth = new("#ecd7ac");
    private static readonly Color HazardCloth = new("#ca5548");
    private bool HasTheater => _stage.TheaterBackdrop is not null;

    private void DrawTheaterCourse()
    {
        DrawRect(new Rect2(0, 0, 1920, 1080), Panel);
        DrawTextureRect(_stage.TheaterBackdrop, new Rect2(0, 264, 1920, 715), false);

        foreach (Rect2 platform in _stage.Platforms)
        {
            // 細い支えは背景に溶け込ませ、踏める板の上辺を明るく描く。
            var left = new Vector2(platform.Position.X + 22, platform.End.Y);
            var right = new Vector2(platform.End.X - 22, platform.End.Y);
            Color support = new(TimberShadow, 0.58f);
            DrawLine(left, left + new Vector2(51, 36), support, 9, true);
            DrawLine(right, right + new Vector2(-51, 36), support, 9, true);
        }
        foreach (Rect2 platform in _stage.Platforms)
            DrawTimber(platform);

        foreach (Rect2 spikes in _stage.Spikes)
            DrawSpikeCloth(new PartPose(spikes, Vector2.Up), CanvasCloth, 3);

        Rect2 start = _stage.StartArea;
        DrawSign("スタート", new Vector2(start.End.X - 29, start.End.Y - 10), 74);
        DrawFinishArch(_stage.Goal);
    }

    private void DrawTimber(Rect2 bounds)
    {
        DrawRect(bounds, Timber);
        DrawRect(bounds, TimberShadow, false, 2);
        DrawLine(bounds.Position + new Vector2(1, 2), new Vector2(bounds.End.X - 1, bounds.Position.Y + 2), TimberEdge, 3);
        float grainY = bounds.Position.Y + bounds.Size.Y * 0.56f;
        for (float x = bounds.Position.X + 10; x < bounds.End.X - 9; x += 52)
        {
            DrawLine(new Vector2(x, grainY), new Vector2(Mathf.Min(x + 30, bounds.End.X - 4), grainY + 1),
                new Color(TimberShadow, 0.5f), 1.5f, true);
        }
        DrawCircle(bounds.Position + new Vector2(5, bounds.Size.Y - 5), 1.7f, TimberShadow);
        DrawCircle(bounds.End - new Vector2(5, 5), 1.7f, TimberShadow);
    }

    private void DrawSign(string label, Vector2 lowerLeft, float width)
    {
        var sign = new Rect2(lowerLeft - new Vector2(0, 23), new Vector2(width, 23));
        DrawRect(sign, CanvasCloth);
        DrawRect(sign, TimberShadow, false, 2);
        Write(label, lowerLeft.X + 7, lowerLeft.Y - 6, 15, TimberShadow);
    }

    private void DrawFinishArch(Rect2 goal)
    {
        Vector2 left = goal.Position + new Vector2(4, 9);
        Vector2 right = new(goal.End.X - 4, left.Y);
        DrawRect(goal, new Color(CanvasCloth, 0.13f));
        DrawLine(left, new Vector2(left.X, goal.End.Y), TimberEdge, 7);
        DrawLine(right, new Vector2(right.X, goal.End.Y), TimberEdge, 7);
        Vector2 crown = new(goal.GetCenter().X, goal.Position.Y + 1);
        DrawPolyline(new[] { left, crown, right }, TimberShadow, 15, true);
        DrawPolyline(new[] { left, crown, right }, HazardCloth, 11, true);
        DrawCircle(left, 3, CanvasCloth);
        DrawCircle(crown, 3, CanvasCloth);
        DrawCircle(right, 3, CanvasCloth);
        DrawSign("ゴール", goal.Position + new Vector2(8, -8), 60);
    }

    private void DrawSpikeCloth(PartPose pose, Color owner, int teeth)
    {
        float width = pose.Width / teeth;
        for (int tooth = 0; tooth < teeth; tooth++)
        {
            float start = -pose.Width / 2 + tooth * width;
            Vector2 a = pose.FacePoint(start, pose.Depth);
            Vector2 b = pose.FacePoint(start + width / 2, 0);
            Vector2 c = pose.FacePoint(start + width, pose.Depth);
            DrawColoredPolygon(new[] { a, b, c }, HazardCloth);
            DrawPolyline(new[] { a, b, c }, TimberShadow, 2, true);
        }
        DrawLine(pose.FacePoint(-pose.Width / 2, pose.Depth - 1),
            pose.FacePoint(pose.Width / 2, pose.Depth - 1), owner, 2);
    }

    private void DrawTheaterPart(PartKind kind, PartPose pose, Color owner)
    {
        if (kind == PartKind.Spikes)
        {
            DrawSpikeCloth(pose, owner, 2);
            return;
        }

        DrawTimber(pose.Bounds);
        DrawLine(pose.FacePoint(-pose.Width / 2 + 2, 1), pose.FacePoint(pose.Width / 2 - 2, 1), owner, 2, true);
        if (kind == PartKind.Spring)
        {
            DrawPolyline(new[] { pose.FacePoint(-7, 9), pose.FacePoint(7, 7), pose.FacePoint(-7, 5),
                pose.FacePoint(7, 3) }, TimberShadow, 2.5f, true);
        }
        else if (kind == PartKind.MovingPlatform)
        {
            float direction = pose.ReverseMotion ? -1 : 1;
            DrawPolyline(new[] { pose.FacePoint(-7 * direction, 4), pose.FacePoint(4 * direction, 8),
                pose.FacePoint(-7 * direction, 12) }, TimberShadow, 2.5f, true);
        }
        else if (kind == PartKind.BreakablePlatform)
        {
            DrawPolyline(new[] { pose.FacePoint(-8, 1), pose.FacePoint(-2, 6), pose.FacePoint(-6, 10),
                pose.FacePoint(3, 15) }, TimberShadow, 2.2f, true);
        }
    }
}
