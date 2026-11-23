using Godot;

public partial class Runner : CharacterBody2D
{
    public enum Result { Running, Fallen, Finished, TimedOut }

    private GameplaySettings _settings;
    private bool _jumpRequested;
    private float _coyoteTime;
    private float _jumpBuffer;
    private float _facing = 1f;
    private Color _color;

    public Result Status { get; private set; }
    public ulong FinishFrame { get; private set; }

    internal void Configure(Color color, GameplaySettings settings)
    {
        _color = color;
        _settings = settings;
        // 足元を座標の原点にし、プレイヤー同士は接触しても押し合わない。
        CollisionLayer = 2;
        CollisionMask = 1;
        AddChild(new CollisionShape2D
        {
            Shape = new RectangleShape2D { Size = new Vector2(28, 38) },
            Position = new Vector2(0, -19)
        });
    }

    public void Reset(Vector2 spawn)
    {
        Position = spawn;
        ResetPhysicsInterpolation();
        Velocity = Vector2.Zero;
        _coyoteTime = 0;
        _jumpBuffer = 0;
        _jumpRequested = false;
        _facing = 1;
        Status = Result.Running;
        FinishFrame = 0;
        Show();
        QueueRedraw();
    }

    public void QueueJump()
    {
        if (Status != Result.Running)
            return;

        _jumpRequested = true;
        _jumpBuffer = _settings.JumpBufferSeconds;
    }

    public void Advance(float direction, float delta)
    {
        if (Status != Result.Running)
            return;

        bool grounded = IsOnFloor();
        _coyoteTime = grounded ? _settings.CoyoteSeconds : Mathf.Max(0f, _coyoteTime - delta);
        float acceleration = _settings.Acceleration * (grounded ? 1f : _settings.AirControl);
        Vector2 velocity = Velocity;
        velocity.X = Mathf.MoveToward(velocity.X, direction * _settings.Speed, acceleration * delta);
        velocity.Y += _settings.Gravity * delta;

        // 足場を離れた直後や着地直前の入力を救済する。猶予を 0 にしても、接地中の押下は有効。
        if ((_jumpRequested || _jumpBuffer > 0) && (grounded || _coyoteTime > 0))
        {
            velocity.Y = _settings.JumpVelocity;
            _jumpBuffer = 0;
            _coyoteTime = 0;
        }
        else
        {
            _jumpBuffer = Mathf.Max(0f, _jumpBuffer - delta);
        }
        _jumpRequested = false;

        if (!Mathf.IsZeroApprox(direction))
            _facing = Mathf.Sign(direction);

        Velocity = velocity;
        MoveAndSlide();
        QueueRedraw();
    }

    public void Resolve(Result result, ulong frame = 0)
    {
        // 接触判定と時間切れが重なっても、先に確定した結果を保持する。
        if (Status != Result.Running)
            return;

        Status = result;
        FinishFrame = frame;
        Velocity = Vector2.Zero;
        Hide();
    }

    public override void _Draw()
    {
        DrawCircle(new Vector2(0, -20), 22, new Color(_color, 0.13f));
        DrawRect(new Rect2(-14, -35, 28, 32), _color);
        DrawRect(new Rect2(-11, -32, 22, 14), new Color("#131e2b"));
        DrawRect(new Rect2(_facing * 4 - 2, -29, 4, 6), Colors.White);
        DrawRect(new Rect2(-14, -7, 10, 7), _color.Darkened(0.24f));
        DrawRect(new Rect2(4, -7, 10, 7), _color.Darkened(0.24f));
    }
}
