using System;
using System.Text.Json;
using Godot;

internal sealed class GameplaySettings
{
    private const string Path = "res://config/gameplay.json";
    private static readonly GameplaySettings Defaults = new();

    public float Speed { get; private init; } = 260f;
    public float JumpVelocity { get; private init; } = -440f;
    public float Gravity { get; private init; } = 1100f;
    public float Acceleration { get; private init; } = 2200f;
    public float AirControl { get; private init; } = 0.8f;
    public float CoyoteSeconds { get; private init; } = 0.1f;
    public float JumpBufferSeconds { get; private init; } = 0.1f;
    public float StickDeadzone { get; private init; } = 0.22f;
    public float CountdownSeconds { get; private init; } = 3;
    public float RunSeconds { get; private init; } = 75;
    public float ResultsSeconds { get; private init; } = 3;

    public static GameplaySettings Load()
    {
        using var file = FileAccess.Open(Path, FileAccess.ModeFlags.Read);
        if (file is null)
        {
            GD.PushWarning($"{Path}: 読み込めないため初期値で起動します（{FileAccess.GetOpenError()}）。");
            return Defaults;
        }

        try
        {
            using var json = JsonDocument.Parse(file.GetAsText());
            if (json.RootElement.ValueKind != JsonValueKind.Object)
            {
                GD.PushWarning($"{Path}: ルートはオブジェクトが必要です。初期値で起動します。");
                return Defaults;
            }

            var movement = ReadSection(json.RootElement, "movement");
            var input = ReadSection(json.RootElement, "input");
            var round = ReadSection(json.RootElement, "round");

            // 一部の項目だけ書き換えられるよう、項目ごとに初期値へ戻す。
            return new GameplaySettings
            {
                Speed = ReadNumber(movement, "speed_px_per_second", Defaults.Speed, value => value > 0),
                JumpVelocity = ReadNumber(movement, "jump_velocity_px_per_second", Defaults.JumpVelocity, value => value < 0),
                Gravity = ReadNumber(movement, "gravity_px_per_second_squared", Defaults.Gravity, value => value > 0),
                Acceleration = ReadNumber(movement, "acceleration_px_per_second_squared", Defaults.Acceleration, value => value > 0),
                AirControl = ReadNumber(movement, "air_control_multiplier", Defaults.AirControl, value => value >= 0),
                CoyoteSeconds = ReadNumber(movement, "coyote_seconds", Defaults.CoyoteSeconds, value => value >= 0),
                JumpBufferSeconds = ReadNumber(movement, "jump_buffer_seconds", Defaults.JumpBufferSeconds, value => value >= 0),
                StickDeadzone = ReadNumber(input, "stick_deadzone", Defaults.StickDeadzone, value => value >= 0 && value < 1),
                CountdownSeconds = ReadNumber(round, "countdown_seconds", Defaults.CountdownSeconds, value => value >= 0 && value < int.MaxValue),
                RunSeconds = ReadNumber(round, "run_seconds", Defaults.RunSeconds, value => value > 0 && value < int.MaxValue),
                ResultsSeconds = ReadNumber(round, "results_seconds", Defaults.ResultsSeconds, value => value >= 0 && value < int.MaxValue)
            };
        }
        catch (JsonException error)
        {
            GD.PushWarning($"{Path}: JSON の構文エラーのため初期値で起動します。{error.Message}");
            return Defaults;
        }
    }

    private static JsonElement ReadSection(JsonElement root, string key)
    {
        if (!root.TryGetProperty(key, out var section))
            return default;

        if (section.ValueKind == JsonValueKind.Object)
            return section;

        GD.PushWarning($"{Path}: {key} はオブジェクトが必要です。この項目群には初期値を使います。");
        return default;
    }

    private static float ReadNumber(JsonElement section, string key, float fallback, Predicate<float> valid)
    {
        if (section.ValueKind == JsonValueKind.Undefined || !section.TryGetProperty(key, out var element))
            return fallback;

        if (element.ValueKind == JsonValueKind.Number && element.TryGetSingle(out float value)
            && float.IsFinite(value) && valid(value))
            return value;

        GD.PushWarning($"{Path}: {key} の値が無効なため、初期値 {fallback} を使います。");
        return fallback;
    }
}
