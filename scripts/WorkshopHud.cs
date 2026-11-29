// ラウンド番号・残り時間・プレイヤーの状態を画面に表示する。

using System;
using System.Linq;
using Godot;

public partial class Workshop
{
    private sealed record InterfacePalette(Color Ink, Color Muted, Color Panel, Color Card, Color Border);
    private static readonly InterfacePalette StandardUi = new(
        new("#edf4f7"), new("#a9bdc9"), new("#0c1520"), new("#182635"), new("#405566"));
    private static readonly InterfacePalette TheaterUi = new(
        new("#fff1d2"), new("#ddc2a3"), new("#382824"), new("#514039"), new("#a57a59"));
    private InterfacePalette Ui => HasTheater ? TheaterUi : StandardUi;
    private Color Ink => Ui.Ink;
    private Color Muted => Ui.Muted;
    private Color Panel => Ui.Panel;
    private Color Card => Ui.Card;
    private Color Border => Ui.Border;
    private static readonly Color Valid = new("#6fe5d1");
    private static readonly Color Invalid = new("#ff896f");
    private Font TextFont => InterfaceFont ?? ThemeDB.FallbackFont;

    private void DrawMatch()
    {
        foreach (PlacedPart part in _parts)
            DrawPlacedPart(part);

        switch (_phase)
        {
            case Phase.Title:
                DrawTitle();
                return;
            case Phase.Join:
                DrawLobby();
                return;
            case Phase.Building:
                if (_placingPart)
                    DrawPlacement();
                break;
        }

        DrawFeedback();
        DrawMatchHud();
        if (_phase is Phase.Results or Phase.MatchResults)
            DrawResults(_phase == Phase.MatchResults);
        else if (_phase == Phase.Starting)
            DrawCountdown("走行開始まで");
    }

    private void DrawMatchHud()
    {
        DrawRect(new Rect2(0, 0, 1920, 264), Panel);
        DrawRect(new Rect2(0, 263, 1920, 1), Border);
        Write(_stage.DisplayName, 68, 101, 48, Ink);
        Write($"ラウンド {_round} / {_settings.Match.Rounds}", 72, 144, 25, Muted);

        if (_phase == Phase.Building)
            DrawBuildHeader();
        else
        {
            int time = Seconds(_timeRemaining);
            Write($"{time / 60:00}:{time % 60:00}", 1632, 115, 64, Ink);
        }

        for (int i = 0; i < _participants.Length; i++)
        {
            int slot = _participants[i];
            float x = 72 + i * 448;
            Color color = SlotColor(slot);
            DrawRect(new Rect2(x, 166, 432, 71), Card);
            DrawRect(new Rect2(x, 166, 4, 71), color);
            Write($"P{slot + 1}", x + 15, 210, 22, color);
            CircusCast.Draw(this, CastAtlas, _actorIndices[slot], new Vector2(x + 65, 224), new Vector2(40, 48));
            string state = _phase == Phase.Building
                ? i < _buildTurn ? "配置終了" : i == _buildTurn ? (_placingPart ? "配置中" : "選択中") : "手番待ち"
                : RaceStatus(slot);
            Write(state, x + 92, 209, 22, Ink);
            Write($"{TotalPoints(slot)} 点", x + 302, 209, 22, Muted);
        }

        DrawRect(new Rect2(0, 979, 1920, 101), Panel);
        if (_phase == Phase.Building)
            DrawBuildControls();
        else
            Write("移動   左スティック / 方向キー  　ジャンプ・壁ジャンプ   A / ×", 72, 1039, 22, Muted);
    }

    // 残り時間、各プレイヤーの状態と操作案内、次の走行までのカウントダウンを描画する。
    private void DrawPracticeHud()
    {
        DrawRect(new Rect2(0, 0, 1920, 264), Panel);
        DrawRect(new Rect2(0, 263, 1920, 1), new Color("#2e4352"));
        Write("ステージクラフト / ローカル対戦", 72, 56, 20, PlayerColors[0]);
        Write(_stage.DisplayName, 68, 121, 60, Ink);
        Write($"ラウンド {_round:00}", 1400, 92, 27, Muted);
        int seconds = Seconds(_timeRemaining);
        Write($"{seconds / 60:00}:{seconds % 60:00}", 1644, 110, 64, Ink);

        for (int index = 0; index < _players.Length; index++)
        {
            Color color = PlayerColors[index];
            float x = 72 + index * 448; // プレイヤーごとの情報欄の左端。
            DrawRect(new Rect2(x, 155, 432, 80), Card);
            DrawRect(new Rect2(x, 155, 4, 80), color);
            Write($"P{index + 1}", x + 20, 194, 29, color);
            Write(RaceStatus(index), x + 92, 197, 23, Ink);
            Write(_input.Label(index), x + 92, 220, 15, Muted);
        }

        DrawRect(new Rect2(0, 979, 1920, 101), Panel);
        DrawRect(new Rect2(0, 979, 1920, 1), new Color("#2e4352"));
        Write("移動   左スティック / 方向キー", 72, 1039, 20, Muted);
        Write("ジャンプ・壁ジャンプ   A / ×", 510, 1039, 20, Muted);

        if (_phase != Phase.Running)
            DrawCountdown(_phase == Phase.Starting ? "走行開始まで" : "次のラウンドまで");
    }

    private void DrawCountdown(string heading)
    {
        DrawPanel(new Rect2(764, 314, 392, 148));
        Center(heading, 366, 23, Muted);
        Center(Seconds(_phaseRemaining).ToString(), 431, 58, Ink);
    }

    private void DrawPanel(Rect2 bounds)
    {
        DrawRect(bounds, Panel);
        DrawRect(bounds, Border, false, 2);
    }

    private static int Seconds(double time) => (int)Math.Ceiling(Math.Max(0, time));

    // 表示用の状態名を返す。ゴール順位は、より早い物理フレームでゴールした人数に 1 を足して求める。
    private string RaceStatus(int slot) => _players[slot].Status switch
    {
        Runner.Result.Finished => $"ゴール {1 + RaceSlots.Count(other =>
            _players[other].Status == Runner.Result.Finished && _players[other].FinishFrame < _players[slot].FinishFrame)} 位",
        Runner.Result.Fallen => "脱落",
        Runner.Result.TimedOut => "時間切れ",
        _ => _phase == Phase.Starting ? "開始待ち" : "走行中"
    };

    // 文字列の幅を測り、画面の左右中央に配置する。
    private void Center(string label, float baseline, int size, Color color)
    {
        float width = TextFont.GetStringSize(label, fontSize: size).X;
        Write(label, (1920 - width) / 2, baseline, size, color);
    }

    // 指定した位置をベースラインの始点として文字列を描く。
    private void Write(string label, float x, float y, int size, Color color)
    {
        DrawString(TextFont, new Vector2(x, y), label, fontSize: size, modulate: color);
    }
}
