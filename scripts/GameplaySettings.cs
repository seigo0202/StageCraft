// ゲーム設定をJSONから読み込み、値を検証する。

using System;
using System.Text.Json;
using Godot;
using InvalidDataException = System.IO.InvalidDataException;

internal sealed class GameplaySettings
{
	private const string Path = "res://config/gameplay.json"; // Godot プロジェクト内の設定ファイルのパス。

	public float Speed { get; private init; } // 横移動の最大速度（px/秒）。
	public float JumpVelocity { get; private init; } // ジャンプ時の縦方向の初速（px/秒）。上向きは負。
	public float Gravity { get; private init; } // 下向きの加速度（px/秒²）。
	public float Acceleration { get; private init; } // 地上で横速度を変える加速度（px/秒²）。
	public float AirControl { get; private init; } // 空中で横方向の加速度に掛ける倍率。
	public float CoyoteSeconds { get; private init; } // 足場を離れたあとにジャンプできる猶予（秒）。
	public float JumpBufferSeconds { get; private init; } // 着地前のジャンプ入力を覚えておく時間（秒）。
	public float StickDeadzone { get; private init; } // スティックの入力を無視する中心付近の範囲（0 以上 1 未満）。
	public float CountdownSeconds { get; private init; } // 走行前のカウントダウン時間（秒）。
	public float RunSeconds { get; private init; } // 1 ラウンドの走行制限時間（秒）。
	public float ResultsSeconds { get; private init; } // 次のラウンドを始めるまで結果を表示する時間（秒）。
	public MatchRules Match { get; private init; }
	public GimmickRules Gimmicks { get; private init; }

	internal sealed record MatchRules(int Rounds, float ResultsSeconds,
		int GoalPoints, int FirstPoints, int HazardPoints, int HazardCap);

	internal sealed record GimmickRules(float TravelDistance, float TravelSpeed, float BarCycleSeconds, float BreakDelay);

	// JSON からゲーム設定を読み込んで検証する。読み込みや検証に失敗した場合は InvalidDataException を送出する。
	public static GameplaySettings Load()
	{
		using var file = FileAccess.Open(Path, FileAccess.ModeFlags.Read);
		if (file is null)
			throw new InvalidDataException($"{Path} を開けません（{FileAccess.GetOpenError()}）。");

		try
		{
			using var json = JsonDocument.Parse(file.GetAsText());
			if (json.RootElement.ValueKind != JsonValueKind.Object)
				throw new InvalidDataException($"{Path} のルートは JSON オブジェクトである必要があります。");

			var movement = ReadSection(json.RootElement, "movement");
			var input = ReadSection(json.RootElement, "input");
			var round = ReadSection(json.RootElement, "round");

			return new GameplaySettings
			{
				Speed = ReadNumber(movement, "movement", "speed_px_per_second", value => value > 0, "0 より大きい数値"),
				JumpVelocity = ReadNumber(movement, "movement", "jump_velocity_px_per_second", value => value < 0, "0 未満の数値"),
				Gravity = ReadNumber(movement, "movement", "gravity_px_per_second_squared", value => value > 0, "0 より大きい数値"),
				Acceleration = ReadNumber(movement, "movement", "acceleration_px_per_second_squared", value => value > 0, "0 より大きい数値"),
				AirControl = ReadNumber(movement, "movement", "air_control_multiplier", value => value >= 0, "0 以上の数値"),
				CoyoteSeconds = ReadNumber(movement, "movement", "coyote_seconds", value => value >= 0, "0 以上の数値"),
				JumpBufferSeconds = ReadNumber(movement, "movement", "jump_buffer_seconds", value => value >= 0, "0 以上の数値"),
				StickDeadzone = ReadNumber(input, "input", "stick_deadzone", value => value >= 0 && value < 1, "0 以上 1 未満の数値"),
				CountdownSeconds = ReadNumber(round, "round", "countdown_seconds", value => value >= 0 && value < int.MaxValue, $"0 以上 {int.MaxValue} 未満の数値"),
				RunSeconds = ReadNumber(round, "round", "run_seconds", value => value > 0 && value < int.MaxValue, $"0 より大きく {int.MaxValue} 未満の数値"),
				ResultsSeconds = ReadNumber(round, "round", "results_seconds", value => value >= 0 && value < int.MaxValue, $"0 以上 {int.MaxValue} 未満の数値"),
				Match = ReadMatchRules(json.RootElement),
				Gimmicks = ReadGimmickRules(json.RootElement)
			};
		}
		catch (JsonException error)
		{
			throw new InvalidDataException($"{Path} に JSON の構文エラーがあります。{error.Message}", error);
		}
	}

	private static GimmickRules ReadGimmickRules(JsonElement root)
	{
		if (!root.TryGetProperty("gimmicks", out _))
			return new GimmickRules(128, 64, 2.5f, 0.55f);

		var section = ReadSection(root, "gimmicks");
		float Positive(string key) => ReadNumber(section, "gimmicks", key, value => value > 0, "0 より大きい数値");
		return new GimmickRules(Positive("moving_distance_px"), Positive("moving_speed_px_per_second"),
			Positive("bar_cycle_seconds"), Positive("break_delay_seconds"));
	}

	private static MatchRules ReadMatchRules(JsonElement root)
	{
		if (!root.TryGetProperty("match", out _))
			return new MatchRules(5, 10, 2, 1, 1, 2);

		var match = ReadSection(root, "match");
		return new MatchRules(
			ReadMatchInteger(match, "rounds", 1, 100),
			ReadNumber(match, "match", "results_seconds", value => value >= 0 && value <= 3600, "0 以上 3600 以下の数値"),
			ReadMatchInteger(match, "goal_points", 0, 1000),
			ReadMatchInteger(match, "first_points", 0, 1000),
			ReadMatchInteger(match, "hazard_points", 0, 1000),
			ReadMatchInteger(match, "hazard_cap", 0, 1000));
	}

	private static int ReadMatchInteger(JsonElement match, string key, int minimum, int maximum)
	{
		if (match.TryGetProperty(key, out var element) && element.ValueKind == JsonValueKind.Number
			&& element.TryGetInt32(out int value) && value >= minimum && value <= maximum)
			return value;
		throw new InvalidDataException($"{Path} の 'match.{key}' に {minimum} 以上 {maximum} 以下の整数を指定してください。");
	}

	// 必須グループが JSON オブジェクトであることを確認して返す。
	private static JsonElement ReadSection(JsonElement root, string key)
	{
		if (!root.TryGetProperty(key, out var section))
			throw new InvalidDataException($"{Path} に必須グループ '{key}' がありません。");

		if (section.ValueKind == JsonValueKind.Object)
			return section;

		throw new InvalidDataException($"{Path} の '{key}' は JSON オブジェクトである必要があります。");
	}

	// 必須項目を有限の数値として読み取り、項目ごとの条件を満たすことを確認する。
	private static float ReadNumber(JsonElement section, string group, string key, Predicate<float> valid, string expected)
	{
		if (!section.TryGetProperty(key, out var element))
			throw new InvalidDataException($"{Path} に必須項目 '{group}.{key}' がありません。");

		if (element.ValueKind == JsonValueKind.Number && element.TryGetSingle(out float value)
			&& float.IsFinite(value) && valid(value))
			return value;

		throw new InvalidDataException($"{Path} の '{group}.{key}' の値が無効です。{expected}を指定してください。");
	}
}
