// シーンを初期化し、Godotからの入力・更新・描画を振り分ける。

using Godot;

public partial class Workshop : Node2D
{
	private enum Phase { Title, Join, Building, Starting, Running, Results, MatchResults }

	[Export] public bool MatchMode { get; set; }
	[Export] public bool SkipLobby { get; set; } // デバッグ時は参加画面を省略し、P1だけで開始する。
	[Export] public StageDefinition Stage { get; set; }
	[Export] public Godot.Collections.Array<StageDefinition> AdditionalStages { get; set; } = new();
	[Export] public Font InterfaceFont { get; set; }
	[Export] public Texture2D CastAtlas { get; set; }

	private readonly Runner[] _players = new Runner[PlayerColors.Length]; // 添字 0 が P1。
	private GameplaySettings _settings; // 起動時に読み込んだゲームの調整値。
	private RunnerInput _input; // プレイヤーごとのキー入力とコントローラー入力を取得する。
	private StageDefinition _stage;
	private Phase _phase;
	private int _round; // 最初のラウンドは 1。開始するたびに増える。
	private double _timeRemaining; // 走行の制限時間までの残り秒数。
	private double _phaseRemaining; // カウントダウンまたは結果表示が終わるまでの残り秒数。

	// 設定を読み込み、コース、プレイヤー、入力を準備してシーンの初期画面を開く。
	public override void _Ready()
	{
		try
		{
			_settings = GameplaySettings.Load();
			LoadStageChoices();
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
		GetWindow().Title = "ステージクラフト";
		TextureFilter = TextureFilterEnum.LinearWithMipmaps;

		CreateFeedback();
		if (MatchMode)
			CreateReconnectOverlay();
		CreateCourse();

		for (int index = 0; index < _players.Length; index++)
		{
			var runner = new Runner { Name = $"Player{index + 1}" };
			runner.Configure(index, PlayerColors[index], _settings, CastAtlas);
			runner.OnFeedback = PlayFeedback;
			_players[index] = runner;
			AddChild(runner);
		}

		Input.JoyConnectionChanged += OnJoyConnectionChanged;
		foreach (int device in Input.GetConnectedJoypads())
		{
			_connectedPads.Add(device);
			_input.UpdateDevice(device, true);
		}

		if (MatchMode)
			ShowTitle();
		else
			StartPracticeRound();
	}

	// シーンを離れるときに、コントローラーの接続通知を解除する。
	public override void _ExitTree()
	{
		if (_input is not null)
			Input.JoyConnectionChanged -= OnJoyConnectionChanged;
	}

	public override void _Input(InputEvent input)
	{
		if (_input is null)
			return;

		if (AwaitingGamepad)
		{
			HandleReconnectInput(input);
			return;
		}

		if (_phase == Phase.Running)
			HandleRaceInput(input);
		else if (MatchMode)
			HandleMatchInput(input);
	}

	public override void _PhysicsProcess(double delta)
	{
		if (AwaitingGamepad)
			return;

		AdvanceFeedback((float)delta);
		if (_phase == Phase.Running)
			AdvanceRace(delta);
		else if (MatchMode)
			AdvanceMatchPhase(delta);
		else
			AdvancePracticePhase(delta);
	}

	// コースを描画し、その上にラウンドやプレイヤーの情報を重ねる。
	public override void _Draw()
	{
		if (_input is null)
			return;
		DrawCourse();
		if (MatchMode)
			DrawMatch();
		else
		{
			DrawFeedback();
			DrawPracticeHud();
		}
	}
}
