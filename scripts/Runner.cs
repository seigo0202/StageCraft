// キャラクター1人分の移動・ジャンプと走行結果を扱う。

using Godot;

public partial class Runner : CharacterBody2D
{
	public enum Result { Running, Fallen, Finished, TimedOut }
	public enum FallCause { None, OutOfBounds, FixedSpikes, PlacedSpikes }
	private static readonly Vector2 BodySize = new(28, 38);
	private const float WallJumpControlLockSeconds = 0.13f;

	private GameplaySettings _settings; // 全プレイヤーが共有する移動やジャンプの設定。
	private bool _jumpRequested; // 次の物理更新で処理するジャンプ入力があるか。
	private float _coyoteTime; // 足場を離れてからもジャンプできる残り秒数。
	private float _jumpBuffer; // 着地前に押したジャンプ入力を保持する残り秒数。
	private float _wallJumpLock; // 壁を蹴った直後に横方向の速度を保つ残り秒数。
	private float _facing = 1f; // 描画時の向き。右は 1、左は -1。
	private Color _color; // プレイヤーごとの描画色。

	public Result Status { get; private set; } // 走行中、脱落、ゴール、時間切れのいずれか。
	public ulong FinishFrame { get; private set; } // ゴールした物理フレーム番号。順位の比較に使う。
	public FallCause Cause { get; private set; }
	public int HazardOwner { get; private set; } = -1;
	internal Rect2 HitBounds => new(Position - new Vector2(BodySize.X / 2, BodySize.Y), BodySize);
	internal void SetColor(Color color) => _color = color;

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
			Shape = new RectangleShape2D { Size = BodySize },
			Position = new Vector2(0, -BodySize.Y / 2)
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
		_wallJumpLock = 0;
		_jumpRequested = false;
		_facing = 1;
		Status = Result.Running;
		FinishFrame = 0;
		Cause = FallCause.None;
		HazardOwner = -1;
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

		bool grounded = IsOnFloor() && Velocity.Y >= 0;
		_coyoteTime = grounded ? _settings.CoyoteSeconds : Mathf.Max(0f, _coyoteTime - delta);
		_wallJumpLock = grounded ? 0 : Mathf.Max(0, _wallJumpLock - delta);
		float acceleration = _settings.Acceleration * (grounded ? 1f : _settings.AirControl); // 空中補正を反映した横方向の加速度。
		Vector2 velocity = Velocity; // 移動前に横方向と縦方向を更新する速度。
		if (_wallJumpLock <= 0)
		{
			velocity.X = Mathf.MoveToward(velocity.X, direction * _settings.Speed, acceleration * delta);
			if (!Mathf.IsZeroApprox(direction))
				_facing = Mathf.Sign(direction);
		}
		velocity.Y += _settings.Gravity * delta;

		// 足場を離れた直後や着地直前の入力を救済する。猶予を 0 にしても、接地中の押下は有効。
		bool wantsJump = _jumpRequested || _jumpBuffer > 0;
		float wallDirection = wantsJump && !grounded ? WallJumpDirection() : 0;
		if (wantsJump && (grounded || _coyoteTime > 0 || wallDirection != 0))
		{
			velocity.Y = _settings.JumpVelocity;
			if (wallDirection != 0)
			{
				velocity.X = wallDirection * _settings.Speed;
				_facing = wallDirection;
				_wallJumpLock = WallJumpControlLockSeconds;
			}
			_jumpBuffer = 0;
			_coyoteTime = 0;
		}
		else
		{
			_jumpBuffer = Mathf.Max(0f, _jumpBuffer - delta);
		}
		_jumpRequested = false;

		Velocity = velocity;
		MoveAndSlide();
		QueueRedraw();
	}

	private float WallJumpDirection()
	{
		// 方向入力を離していても、現在の位置で壁に接していれば蹴れる。
		using var collision = new KinematicCollision2D();
		if (TestMove(GlobalTransform, Vector2.Left, collision) && collision.GetNormal().X > 0.9f)
			return 1;
		if (TestMove(GlobalTransform, Vector2.Right, collision) && collision.GetNormal().X < -0.9f)
			return -1;
		return 0;
	}

	// 走行結果を記録し、プレイヤーを停止して非表示にする。
	public void Resolve(Result result, ulong frame = 0, FallCause cause = FallCause.None, int owner = -1)
	{
		// 接触判定と時間切れが重なっても、先に確定した結果を保持する。
		if (Status != Result.Running)
			return;

		Status = result;
		FinishFrame = frame;
		Cause = cause;
		HazardOwner = owner;
		Velocity = Vector2.Zero;
		Hide();
	}

	internal void Bounce(Vector2 normal)
	{
		Velocity = Velocity.Slide(normal) - normal * (_settings.JumpVelocity * 1.55f);
		_coyoteTime = 0;
		_jumpBuffer = 0;
		_wallJumpLock = 0;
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
