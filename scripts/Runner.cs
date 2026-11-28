using Godot;

public partial class Runner : CharacterBody2D
{
    public enum Result { Running, Fallen, Finished, TimedOut }

    private GameplaySettings _settings; // 全プレイヤーが共有する移動やジャンプの設定。
    private bool _jumpRequested; // 次の物理更新で処理するジャンプ入力があるか。
    private float _coyoteTime; // 足場を離れてからもジャンプできる残り秒数。
    private float _jumpBuffer; // 着地前に押したジャンプ入力を保持する残り秒数。
    private float _facing = 1f; // 描画時の向き。右は 1、左は -1。
    private Color _color; // プレイヤーごとの描画色。

    public Result Status { get; private set; } // 走行中、脱落、ゴール、時間切れのいずれか。
    public ulong FinishFrame { get; private set; } // ゴールした物理フレーム番号。順位の比較に使う。

    // 生成時に描画色と移動設定を受け取り、足場との当たり判定を設定する。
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

    // 次のラウンドに向けて開始位置に戻し、移動・入力・走行結果を初期化する。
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

    // 走行中のジャンプ入力を受け付け、次の物理更新で処理できるように保持する。
    public void QueueJump()
    {
        if (Status != Result.Running)
            return;

        _jumpRequested = true;
        _jumpBuffer = _settings.JumpBufferSeconds;
    }

    // 走行中のプレイヤーに横移動、重力、ジャンプを適用し、衝突判定を伴う移動を行う。
    public void Advance(float direction, float delta)
    {
        if (Status != Result.Running)
            return;

        bool grounded = IsOnFloor();
        _coyoteTime = grounded ? _settings.CoyoteSeconds : Mathf.Max(0f, _coyoteTime - delta);
        float acceleration = _settings.Acceleration * (grounded ? 1f : _settings.AirControl); // 空中補正を反映した横方向の加速度。
        Vector2 velocity = Velocity; // 移動前に横方向と縦方向を更新する速度。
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

    // 走行結果を記録し、プレイヤーを停止して非表示にする。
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

    // プレイヤー色と最後に入力した移動方向を反映してキャラクターを描画する。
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
