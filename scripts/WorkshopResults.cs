// 得点と順位を集計し、ラウンド結果と試合結果を表示する。

using System;
using System.Linq;
using Godot;

public partial class Workshop
{
    private sealed class Score
    {
        public int Total;
        public int Goals;
        public int Firsts;
        public int RoundPoints;
        public int HazardPoints;
    }

    private readonly Score[] _scores = { new(), new(), new(), new() };
    private int _roundsFailed;
    private int _roundFinishers;

    private void ResetScores()
    {
        _roundsFailed = 0;
        _roundFinishers = 0;
        for (int slot = 0; slot < _scores.Length; slot++)
            _scores[slot] = new Score();
    }

    private void FinishMatchRound()
    {
        var finishers = _participants.Where(slot => _players[slot].Status == Runner.Result.Finished).ToArray();
        _roundFinishers = finishers.Length;
        if (_roundFinishers == 0)
            _roundsFailed++;
        ulong firstFrame = finishers.Length == 0 ? 0 : finishers.Min(slot => _players[slot].FinishFrame);
        var rules = _settings.Match;
        foreach (int slot in _participants)
        {
            Runner runner = _players[slot];
            Score score = _scores[slot];
            score.HazardPoints = Math.Min(rules.HazardCap, rules.HazardPoints * _participants.Count(other =>
                other != slot && _players[other].Status == Runner.Result.Fallen && _players[other].HazardOwner == slot));
            score.RoundPoints = score.HazardPoints;

            if (runner.Status == Runner.Result.Finished)
            {
                score.Goals++;
                score.RoundPoints += rules.GoalPoints;
                if (runner.FinishFrame == firstFrame)
                {
                    score.Firsts++;
                    score.RoundPoints += rules.FirstPoints;
                }
            }
            score.Total += score.RoundPoints;
        }

        _phase = Phase.Results;
        _phaseRemaining = rules.ResultsSeconds;
        if (_phaseRemaining <= 0)
            AdvanceAfterResults();
    }

    private (int Points, int Goals, int Firsts) Standing(int slot)
    {
        Score score = _scores[slot];
        return (score.Total, score.Goals, score.Firsts);
    }

    private int FinalRank(int slot) => 1 + _participants.Count(other => Standing(other).CompareTo(Standing(slot)) > 0);
    private int TotalPoints(int slot) => _scores[slot].Total;

    private void DrawResults(bool final)
    {
        DrawRect(new Rect2(0, 264, 1920, 715), new Color(Panel, 0.72f));
        DrawPanel(new Rect2(376, 326, 1168, 536));
        Write(final ? "試合結果" : $"ラウンド {_round} の結果", 425, 411, 56, Ink);
        string[] columns = final
            ? new[] { "順位", "プレイヤー", "ゴール回数", "最先着回数", "合計点" }
            : new[] { "走行結果", "プレイヤー", "妨害点", "ラウンド点", "累計点" };
        float[] positions = { 430, 645, 875, 1090, 1320 };
        for (int column = 0; column < columns.Length; column++)
            Write(columns[column], positions[column], 475, 21, Muted);

        int[] order = final
            ? _participants.OrderByDescending(Standing).ToArray()
            : _participants.OrderBy(slot => _players[slot].Status != Runner.Result.Finished)
                .ThenBy(slot => _players[slot].FinishFrame).ToArray();

        for (int row = 0; row < order.Length; row++)
        {
            int slot = order[row];
            Score score = _scores[slot];
            float y = 527 + row * 57;
            DrawRect(new Rect2(417, y - 34, 1086, 52), Card);
            Write(final ? $"{FinalRank(slot)} 位" : RaceStatus(slot), positions[0], y, 24, Ink);
            Write($"P{slot + 1}", positions[1], y, 26, SlotColor(slot));
            Write((final ? score.Goals : score.HazardPoints).ToString(), positions[2], y, 24, Ink);
            Write((final ? score.Firsts : score.RoundPoints).ToString(), positions[3], y, 24, Ink);
            Write(score.Total.ToString(), positions[4], y, 24, Ink);
        }

        string footer = final
            ? "A / × / Enter で再戦  　B / ○ / Esc でタイトルへ"
            : $"{(_round == _settings.Match.Rounds ? "試合結果" : "次のラウンド")}まで {Seconds(_phaseRemaining)} 秒";
        Center(final ? $"全員ゴール失敗  {_roundsFailed} / {_round} ラウンド"
            : $"ゴール  {_roundFinishers} / {_participants.Length} 人", 796, 21, Ink);
        Center(footer, 834, 23, Muted);
    }
}
