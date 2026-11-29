// ステージ定義から固定コースの描画と当たり判定を用意する。

using Godot;

public partial class Workshop
{
    private Node2D _fixedCourse;

    private void CreateCourse()
    {
        if (_fixedCourse is not null)
        {
            RemoveChild(_fixedCourse);
            _fixedCourse.QueueFree();
        }
        _fixedCourse = new Node2D { Name = "FixedCourse" };
        AddChild(_fixedCourse);
        _buildGrid = null;

        foreach (Rect2 platform in _stage.Platforms)
            AddSolidPlatform(platform, _fixedCourse);

        if (MatchMode)
            return;

        foreach (Rect2 spikes in _stage.Spikes)
            AddTrigger(spikes, Runner.Result.Fallen);
        AddTrigger(_stage.Goal, Runner.Result.Finished);
    }

    private StaticBody2D AddSolidPlatform(Rect2 bounds, Node2D parent = null, bool moving = false)
    {
        StaticBody2D body = moving ? new AnimatableBody2D { SyncToPhysics = false } : new StaticBody2D();
        body.CollisionLayer = 1;
        body.CollisionMask = 0;
        body.AddChild(CreateShape(bounds));
        (parent ?? this).AddChild(body);
        return body;
    }

    // 左上座標で定義された矩形を、中心座標を使う矩形の当たり判定に変換する。
    private static CollisionShape2D CreateShape(Rect2 bounds) => new()
    {
        Position = bounds.GetCenter(),
        Shape = new RectangleShape2D { Size = bounds.Size }
    };

    // 走行中に指定範囲へ入ったプレイヤーの結果を、ゴールまたは脱落として確定する。
    private void AddTrigger(Rect2 bounds, Runner.Result result)
    {
        var trigger = new Area2D { CollisionLayer = 0, CollisionMask = 2, Monitorable = false };
        trigger.AddChild(CreateShape(bounds));
        trigger.BodyEntered += body =>
        {
            // 同じ物理フレームで到着したプレイヤーは同順位にする。
            if (_phase == Phase.Running && body is Runner runner)
                runner.Resolve(result, Engine.GetPhysicsFrames(),
                    result == Runner.Result.Fallen ? Runner.FallCause.FixedSpikes : Runner.FallCause.None);
        };
        _fixedCourse.AddChild(trigger);
    }

    // コースの背景、足場、トゲ、ゴールを描画する。
    private void DrawCourse()
    {
        if (HasTheater)
        {
            DrawTheaterCourse();
            return;
        }

        DrawRect(new Rect2(0, 0, 1920, 1080), new Color("#101a27"));

        Color grid = new("#192636");
        for (int x = 24; x < 1920; x += 48)
            DrawLine(new Vector2(x, 264), new Vector2(x, 979), grid);
        for (int y = 280; y < 980; y += 48)
            DrawLine(new Vector2(0, y), new Vector2(1920, y), grid);

        Rect2 start = _stage.StartArea;
        DrawRect(start, new Color("#162d35"));
        DrawRect(start, new Color("#345860"), false, 2);
        Write("スタート", start.Position.X + 20, start.Position.Y + 36, 18, PlayerColors[0]);

        for (int index = 0; index < _stage.Platforms.Count; index++)
        {
            Rect2 bounds = _stage.Platforms[index];
            DrawRect(new Rect2(bounds.Position + new Vector2(0, 9), bounds.Size), new Color("#0a111a"));
            DrawRect(bounds, new Color("#293c50"));
            DrawRect(new Rect2(bounds.Position, new Vector2(bounds.Size.X, 5)), new Color("#849eaf"));
            if (index > 0)
                Write($"{index:00}", bounds.Position.X + 12, bounds.Position.Y + 25, 14, new Color("#a9bdc9"));
        }

        foreach (Rect2 spikes in _stage.Spikes)
        {
            float toothWidth = spikes.Size.X / 3;
            for (int i = 0; i < 3; i++)
            {
                float x = spikes.Position.X + i * toothWidth;
                DrawColoredPolygon(new[]
                {
                    new Vector2(x, spikes.End.Y),
                    new Vector2(x + toothWidth / 2, spikes.Position.Y),
                    new Vector2(x + toothWidth, spikes.End.Y)
                }, new Color("#ff896f"));
            }
        }

        Rect2 goal = _stage.Goal;
        float scale = Mathf.Min(goal.Size.X / 74, goal.Size.Y / 92);
        Vector2 flag = goal.GetCenter() - new Vector2(0, 18 * scale);
        DrawRect(goal, new Color("#1c4547"));
        DrawRect(goal, PlayerColors[0], false, 3);
        DrawRect(goal.Grow(-12 * scale), new Color("#32666a"), false, 2);
        DrawLine(flag + new Vector2(0, 34 * scale), flag, PlayerColors[0], 3);
        DrawColoredPolygon(new[] { flag, flag + new Vector2(19, 7) * scale, flag + new Vector2(0, 17) * scale }, PlayerColors[0]);
        Write("ゴール", goal.Position.X + 1, goal.Position.Y - 17, 22, PlayerColors[0]);
    }
}
