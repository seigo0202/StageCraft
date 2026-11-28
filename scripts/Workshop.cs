using System.Linq;
using Godot;

public partial class Workshop : Node2D
{
    // 描画と当たり判定がずれないよう、固定コースの形状を両方で使う。
    private static readonly (Rect2 Bounds, string Label)[] Platforms =
    {
        (new Rect2(72, 908, 343, 44), "START"),
        (new Rect2(452, 850, 218, 32), "01"),
        (new Rect2(719, 790, 218, 32), "02"),
        (new Rect2(985, 730, 207, 32), "03"),
        (new Rect2(1241, 670, 211, 32), "04"),
        (new Rect2(1501, 610, 334, 38), "05")
    };

    // 触れたプレイヤーが脱落するトゲの範囲。
    private static readonly Rect2[] Spikes =
    {
        new(333, 890, 45, 18),
        new(868, 772, 45, 18),
        new(1382, 652, 45, 18)
    };

    // ゴールの描画と接触判定に使う範囲。
    private static readonly Rect2 Goal = new(1730, 518, 74, 92);
    // P1 から順に割り当てる、キャラクターと画面表示の色。
    private static readonly Color[] PlayerColors =
    {
        new("#6fe5d1"), new("#ffae72"), new("#b6a0ff"), new("#f6dc78")
    };

    private enum Phase { Starting, Running, Results }

    private readonly Runner[] _players = new Runner[PlayerColors.Length]; // 添字 0 が P1。
    private GameplaySettings _settings; // 起動時に読み込んだゲームの調整値。
    private RunnerInput _input; // プレイヤーごとのキー入力とコントローラー入力を取得する。
    private Phase _phase; // カウントダウン中、走行中、結果表示中のいずれか。
    private int _round; // 最初のラウンドは 1。開始するたびに増える。
    private double _timeRemaining; // 走行の制限時間までの残り秒数。
    private double _phaseRemaining; // カウントダウンまたは結果表示が終わるまでの残り秒数。

    // 設定を読み込み、コースの当たり判定、プレイヤー、入力を準備して初回ラウンドを始める。
    public override void _Ready()
    {
        try
        {
            _settings = GameplaySettings.Load();
        }
        catch (System.IO.InvalidDataException error)
        {
            GD.PushError($"ゲーム設定エラー: {error.Message}");
            ProcessMode = ProcessModeEnum.Disabled;
            Hide();
            GetTree().Quit(1);
            return;
        }

        _input = new RunnerInput(_settings.StickDeadzone);

        foreach (var platform in Platforms)
        {
            var body = new StaticBody2D { CollisionLayer = 1, CollisionMask = 0 };
            body.AddChild(CreateShape(platform.Bounds));
            AddChild(body);
        }

        foreach (Rect2 spikes in Spikes)
            AddTrigger(spikes, Runner.Result.Fallen);

        AddTrigger(Goal, Runner.Result.Finished);

        for (int index = 0; index < _players.Length; index++)
        {
            var runner = new Runner { Name = $"Player{index + 1}" };
            runner.Configure(PlayerColors[index], _settings);
            _players[index] = runner;
            AddChild(runner);
        }

        Input.JoyConnectionChanged += OnJoyConnectionChanged;
        foreach (int device in Input.GetConnectedJoypads())
            _input.UpdateDevice(device, true);

        StartRound();
    }

    // シーンを離れるときに、コントローラーの接続通知を解除する。
    public override void _ExitTree()
    {
        if (_input is not null)
            Input.JoyConnectionChanged -= OnJoyConnectionChanged;
    }

    // 走行中のジャンプ入力を、操作したプレイヤーの次回の物理更新に渡す。
    public override void _Input(InputEvent input)
    {
        if (_phase != Phase.Running)
            return;

        int player = _input.JumpPlayer(input); // 押したプレイヤーの添字。該当しなければ -1。
        if (player >= 0)
            _players[player].QueueJump();
    }

    // 物理フレームごとにプレイヤーとタイマーを更新し、ラウンドの状態を切り替える。
    public override void _PhysicsProcess(double delta)
    {
        // カウントダウン中と結果表示中は、走行時間もプレイヤーも進めない。
        if (_phase != Phase.Running)
        {
            _phaseRemaining -= delta;
            if (_phaseRemaining <= 0)
            {
                if (_phase == Phase.Results)
                    StartRound();
                else
                    _phase = Phase.Running;
            }
            QueueRedraw();
            return;
        }

        _timeRemaining = System.Math.Max(0, _timeRemaining - delta);
        for (int index = 0; index < _players.Length; index++)
        {
            Runner runner = _players[index];
            runner.Advance(_input.Direction(index), (float)delta);
            if (runner.Position.Y > 1100 || runner.Position.X < -28 || runner.Position.X > 1948)
                runner.Resolve(Runner.Result.Fallen);
        }

        if (_timeRemaining <= 0)
        {
            foreach (Runner runner in _players)
                runner.Resolve(Runner.Result.TimedOut);
        }

        if (_players.All(runner => runner.Status != Runner.Result.Running))
        {
            _phaseRemaining = _settings.ResultsSeconds;
            if (_phaseRemaining > 0)
                _phase = Phase.Results;
            else
                StartRound();
        }

        QueueRedraw();
    }

    // コースを描画し、その上にラウンドやプレイヤーの情報を重ねる。
    public override void _Draw()
    {
        DrawCourse();
        DrawHud();
    }

    // 接続変更を反映し、空いた枠があれば接続済みの未割り当てコントローラーを割り当てる。
    private void OnJoyConnectionChanged(long device, bool connected)
    {
        _input.UpdateDevice(device, connected);
        foreach (int connectedDevice in Input.GetConnectedJoypads())
        {
            if (connected || connectedDevice != device)
                _input.UpdateDevice(connectedDevice, true);
        }
        QueueRedraw();
    }

    // ラウンド番号を進め、タイマーと各プレイヤーの開始位置を初期化する。
    private void StartRound()
    {
        _round++;
        _timeRemaining = _settings.RunSeconds;
        _phaseRemaining = _settings.CountdownSeconds;
        _phase = _phaseRemaining > 0 ? Phase.Starting : Phase.Running;

        // ゴールに近いスタート位置が毎回同じプレイヤーに当たらないようにする。
        for (int index = 0; index < _players.Length; index++)
        {
            int startSlot = (index + _round - 1) % _players.Length; // 左端を 0 とするスタート枠。
            _players[index].Reset(new Vector2(111 + 43 * startSlot, Platforms[0].Bounds.Position.Y));
        }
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
                runner.Resolve(result, Engine.GetPhysicsFrames());
        };
        AddChild(trigger);
    }

    // コースの背景、足場、トゲ、ゴールを描画する。
    private void DrawCourse()
    {
        DrawRect(new Rect2(0, 0, 1920, 1080), new Color("#101a27"));

        Color grid = new("#192636");
        for (int x = 24; x < 1920; x += 48)
            DrawLine(new Vector2(x, 264), new Vector2(x, 979), grid);
        for (int y = 280; y < 980; y += 48)
            DrawLine(new Vector2(0, y), new Vector2(1920, y), grid);

        DrawRect(new Rect2(72, 789, 212, 119), new Color("#162d35"));
        DrawRect(new Rect2(72, 789, 212, 119), new Color("#345860"), false, 2);
        Write("START", 92, 825, 18, PlayerColors[0]);

        foreach (var platform in Platforms)
        {
            Rect2 bounds = platform.Bounds;
            DrawRect(new Rect2(bounds.Position + new Vector2(0, 9), bounds.Size), new Color("#0a111a"));
            DrawRect(bounds, new Color("#293c50"));
            DrawRect(new Rect2(bounds.Position, new Vector2(bounds.Size.X, 5)), new Color("#849eaf"));
            if (platform.Label != "START")
                Write(platform.Label, bounds.Position.X + 12, bounds.Position.Y + 25, 14, new Color("#a9bdc9"));
        }

        foreach (Rect2 spikes in Spikes)
        {
            for (int i = 0; i < 3; i++)
            {
                float x = spikes.Position.X + i * 15;
                DrawColoredPolygon(new[]
                {
                    new Vector2(x, spikes.End.Y),
                    new Vector2(x + 7.5f, spikes.Position.Y),
                    new Vector2(x + 15, spikes.End.Y)
                }, new Color("#ff896f"));
            }
        }

        DrawRect(Goal, new Color("#1c4547"));
        DrawRect(Goal, PlayerColors[0], false, 3);
        DrawRect(Goal.Grow(-12), new Color("#32666a"), false, 2);
        DrawLine(new Vector2(1767, 580), new Vector2(1767, 546), PlayerColors[0], 3);
        DrawColoredPolygon(new[] { new Vector2(1767, 546), new Vector2(1786, 553), new Vector2(1767, 563) }, PlayerColors[0]);
        Write("GOAL", 1731, 501, 22, PlayerColors[0]);
    }

    // 残り時間、各プレイヤーの状態と操作案内、次の走行までのカウントダウンを描画する。
    private void DrawHud()
    {
        Color ink = new("#edf4f7");
        Color muted = new("#a9bdc9");
        DrawRect(new Rect2(0, 0, 1920, 264), new Color("#0c1520"));
        DrawRect(new Rect2(0, 263, 1920, 1), new Color("#2e4352"));
        Write("STAGECRAFT  /  LOCAL RACE", 72, 56, 20, PlayerColors[0]);
        Write("Workshop", 68, 121, 60, ink);
        Write($"ROUND {_round:00}", 1400, 92, 27, muted);
        int seconds = (int)System.Math.Ceiling(_timeRemaining); // 端数を切り上げ、時間切れまで 00:00 を表示しない。
        Write($"{seconds / 60:00}:{seconds % 60:00}", 1644, 110, 64, ink);

        for (int index = 0; index < _players.Length; index++)
        {
            Runner runner = _players[index];
            Color color = PlayerColors[index];
            float x = 72 + index * 448; // プレイヤーごとの情報欄の左端。
            DrawRect(new Rect2(x, 155, 432, 80), new Color("#182635"));
            DrawRect(new Rect2(x, 155, 4, 80), color);
            Write($"P{index + 1}", x + 20, 194, 29, color);
            Write(StatusLabel(runner), x + 92, 197, 23, ink);
            Write(_input.Label(index), x + 92, 220, 15, muted);
        }

        DrawRect(new Rect2(0, 979, 1920, 101), new Color("#0c1520"));
        DrawRect(new Rect2(0, 979, 1920, 1), new Color("#2e4352"));
        Write("MOVE   LEFT STICK / D-PAD", 72, 1039, 20, muted);
        Write("JUMP   A / CROSS", 510, 1039, 20, muted);

        if (_phase != Phase.Running)
        {
            int remaining = (int)System.Math.Ceiling(_phaseRemaining);
            DrawRect(new Rect2(764, 314, 392, 148), new Color("#0c1520"));
            DrawRect(new Rect2(764, 314, 392, 148), new Color("#405566"), false, 2);
            string heading = _phase == Phase.Starting ? "RACE STARTS IN" : "NEXT ROUND IN";
            Center(heading, 366, 23, muted);
            Center(remaining.ToString(), 431, 58, ink);
        }
    }

    // 表示用の状態名を返す。ゴール順位は、より早い物理フレームでゴールした人数に 1 を足して求める。
    private string StatusLabel(Runner runner) => runner.Status switch
    {
        Runner.Result.Finished => $"GOAL  #{1 + _players.Count(other =>
            other.Status == Runner.Result.Finished && other.FinishFrame < runner.FinishFrame)}",
        Runner.Result.Fallen => "OUT",
        Runner.Result.TimedOut => "TIME UP",
        _ => _phase == Phase.Starting ? "READY" : "RUNNING"
    };

    // 文字列の幅を測り、画面の左右中央に配置する。
    private void Center(string label, float baseline, int size, Color color)
    {
        float width = ThemeDB.FallbackFont.GetStringSize(label, fontSize: size).X;
        Write(label, (1920 - width) / 2, baseline, size, color);
    }

    // Godot の標準フォントで、指定した位置をベースラインの始点として文字列を描く。
    private void Write(string label, float x, float y, int size, Color color)
    {
        DrawString(ThemeDB.FallbackFont, new Vector2(x, y), label, fontSize: size, modulate: color);
    }
}
