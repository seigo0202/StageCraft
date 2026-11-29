// 操作や結果を伝える短い効果音とプレイヤー色の演出。

using System;
using System.Collections.Generic;
using Godot;

public partial class Workshop
{
    internal enum Feedback { Placement, Jump, Fall, Goal, Collapse }

    private sealed record Pulse(Feedback Kind, Vector2 Position, Color Color)
    {
        public float Age;
        public float Duration => Kind == Feedback.Goal ? 0.6f : 0.3f;
    }

    private readonly List<Pulse> _pulses = new();
    private readonly Dictionary<Feedback, AudioStreamPlayer> _sounds = new();

    private void CreateFeedback()
    {
        if (AudioServer.GetDriverName() == "Dummy")
            return;

        AddSound(Feedback.Placement, 410, 650, 0.10f);
        AddSound(Feedback.Jump, 300, 540, 0.12f);
        AddSound(Feedback.Fall, 360, 110, 0.19f);
        AddSound(Feedback.Goal, 520, 1040, 0.27f);
        AddSound(Feedback.Collapse, 190, 56, 0.15f);
    }

    private void AddSound(Feedback kind, float fromHz, float toHz, float seconds)
    {
        var player = new AudioStreamPlayer
        {
            Stream = CreateSound(fromHz, toHz, seconds),
            MaxPolyphony = 4,
            VolumeDb = -6
        };
        AddChild(player, @internal: InternalMode.Back);
        _sounds.Add(kind, player);
    }

    private static AudioStreamWav CreateSound(float fromHz, float toHz, float seconds)
    {
        const int sampleRate = 22050;
        int count = (int)(seconds * sampleRate);
        var samples = new byte[count * sizeof(short)];
        float phase = 0;
        for (int i = 0; i < count; i++)
        {
            float progress = (float)i / count;
            phase += Mathf.Tau * Mathf.Lerp(fromHz, toHz, progress) / sampleRate;
            float envelope = Mathf.Min(1, i / (0.01f * sampleRate)) * (1 - progress);
            short value = (short)((Mathf.Sin(phase) + 0.2f * Mathf.Sin(phase * 2)) * envelope * 3600);
            samples[i * 2] = (byte)value;
            samples[i * 2 + 1] = (byte)(value >> 8);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = sampleRate, Data = samples };
    }

    private void PlayFeedback(Feedback kind, Vector2 position, Color color)
    {
        _pulses.Add(new Pulse(kind, position, color));
        if (_sounds.TryGetValue(kind, out var player))
            player.Play();
        QueueRedraw();
    }

    private void AdvanceFeedback(float delta)
    {
        if (_pulses.Count == 0)
            return;
        foreach (Pulse pulse in _pulses)
            pulse.Age += delta;
        _pulses.RemoveAll(pulse => pulse.Age >= pulse.Duration);
        QueueRedraw();
    }

    private void DrawFeedback()
    {
        foreach (Pulse pulse in _pulses)
        {
            float progress = pulse.Age / pulse.Duration;
            float spread = pulse.Kind == Feedback.Goal ? 62 : 30;
            Color color = new(pulse.Color, 1 - progress);
            if (pulse.Kind == Feedback.Jump)
                DrawLine(pulse.Position + new Vector2(-8 - spread * progress, 2),
                    pulse.Position + new Vector2(8 + spread * progress, 2), color, 3);
            else
                DrawArc(pulse.Position, 10 + spread * progress, 0, Mathf.Tau, 24, color, 3, true);
        }
    }
}
