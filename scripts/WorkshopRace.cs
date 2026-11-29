// 走行の開始・終了を管理し、ゴールやトゲへの接触を判定する。

using System;
using System.Linq;
using Godot;

public partial class Workshop
{
    private int[] RaceSlots => MatchMode ? _participants : AllPlayerSlots;

    private void HandleRaceInput(InputEvent input)
    {
        int slot = _input.JumpPlayer(input);
        if (slot >= 0)
            _players[slot].QueueJump();
    }

    private void StartPracticeRound()
    {
        _round++;
        PrepareRace(AllPlayerSlots);
    }

    private void PrepareRace(int[] slots)
    {
        ResetGimmicks();
        _timeRemaining = _settings.RunSeconds;
        _phaseRemaining = _settings.CountdownSeconds;
        _phase = _phaseRemaining > 0 ? Phase.Starting : Phase.Running;

        // ゴールに近いスタート位置が毎回同じプレイヤーに当たらないようにする。
        for (int i = 0; i < slots.Length; i++)
        {
            int startSlot = (i + _round - 1) % slots.Length;
            _players[slots[i]].Reset(_stage.SpawnPoints[startSlot]);
        }
    }

    private void AdvanceCountdown(double delta)
    {
        _phaseRemaining -= delta;
        if (_phaseRemaining <= 0)
            _phase = Phase.Running;
    }

    private void AdvancePracticePhase(double delta)
    {
        if (_phase == Phase.Results)
        {
            _phaseRemaining -= delta;
            if (_phaseRemaining <= 0)
                StartPracticeRound();
        }
        else
            AdvanceCountdown(delta);
        QueueRedraw();
    }

    private void AdvanceRace(double delta)
    {
        AdvanceGimmicks(delta);
        _timeRemaining = Math.Max(0, _timeRemaining - delta);
        int[] slots = RaceSlots;
        foreach (int slot in slots)
        {
            Runner runner = _players[slot];
            if (runner.Status != Runner.Result.Running)
                continue;
            runner.Advance(_input.Direction(slot), (float)delta);
            if (runner.Position.Y > 1100 || runner.Position.X < -28 || runner.Position.X > 1948)
                runner.Resolve(Runner.Result.Fallen, cause: Runner.FallCause.OutOfBounds);
            else if (MatchMode)
                ResolveCourseContact(runner);
        }

        if (_timeRemaining <= 0)
        {
            foreach (int slot in slots)
                _players[slot].Resolve(Runner.Result.TimedOut);
        }

        if (slots.All(slot => _players[slot].Status != Runner.Result.Running))
        {
            if (MatchMode)
                FinishMatchRound();
            else
                ShowPracticeResults();
        }

        QueueRedraw();
    }

    private void ShowPracticeResults()
    {
        _phaseRemaining = _settings.ResultsSeconds;
        if (_phaseRemaining > 0)
            _phase = Phase.Results;
        else
            StartPracticeRound();
    }

    private void ResolveCourseContact(Runner runner)
    {
        Rect2 bounds = runner.HitBounds;
        if (_stage.Spikes.Any(spikes => spikes.Intersects(bounds)))
        {
            runner.Resolve(Runner.Result.Fallen, cause: Runner.FallCause.FixedSpikes);
            return;
        }

        foreach (PlacedPart part in _parts)
        {
            if (part.Kind == PartKind.Spikes && part.Pose.Bounds.Intersects(bounds))
            {
                runner.Resolve(Runner.Result.Fallen, cause: Runner.FallCause.PlacedSpikes, owner: part.Owner);
                return;
            }
            if (part.Kind == PartKind.RotatingBar && BarTouches(part, bounds))
            {
                runner.Resolve(Runner.Result.Fallen, cause: Runner.FallCause.RotatingBar, owner: part.Owner);
                return;
            }
        }

        if (_stage.Goal.Intersects(bounds))
        {
            runner.Resolve(Runner.Result.Finished, Engine.GetPhysicsFrames());
            return;
        }

        for (int i = 0; i < runner.GetSlideCollisionCount(); i++)
        {
            KinematicCollision2D collision = runner.GetSlideCollision(i);
            if (collision.GetCollider() is not StaticBody2D body)
                continue;
            PlacedPart part = _parts.Find(other => other.Body == body);
            if (part?.Kind == PartKind.BreakablePlatform && collision.GetNormal().Dot(Vector2.Up) > 0.9f)
                part.BreakTime ??= _settings.Gimmicks.BreakDelay;
            if (part?.Kind == PartKind.Spring && collision.GetNormal().Dot(part.Pose.Normal) > 0.9f)
            {
                runner.Bounce(part.Pose.Normal);
                return;
            }
        }
    }
}
