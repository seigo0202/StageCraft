# StageCraft

Godot 4.6.2 .NET／C# の Phase 1 操作プロトタイプです。固定ステージ「Workshop」で4人が同時にゴールを目指します。

## 起動

Godot 4.6.2 **.NET 版**と .NET 8 SDK を用意し、`project.godot` を開いて F5 を押してください。

## 操作

接続済みコントローラーを P1 から順に割り当てます。左スティックまたは方向キーで移動し、A（PlayStation では ×）でジャンプします。キーボードでも各プレイヤーを操作できます。

| プレイヤー | 左 | 右 | ジャンプ |
| --- | --- | --- | --- |
| P1 | A | D | W |
| P2 | J | L | I |
| P3 | ← | → | ↑ |
| P4 | テンキー 4 | テンキー 6 | テンキー 8 |

初期設定では3秒のカウントダウン後、4人が一斉に走り始めます。ゴール、トゲ接触、コース外への落下でそのプレイヤーの走行が終了します。ゴール順位は画面上部に表示され、同じ物理フレームでのゴールは同順位です。全員が走行を終えるか75秒が経過すると、結果を3秒表示して次のラウンドへ進みます。開始位置は毎ラウンド入れ替わります。

## パラメータ調整

[`config/gameplay.json`](config/gameplay.json) を編集して保存し、ゲームを起動し直してください。C# の再ビルドは不要です。すべての設定項目が必須です。ファイルが読めない場合や JSON に構文エラーがある場合、項目が不足している場合、値が無効な場合は、Godot のログに原因を表示して終了します。

| グループ | 項目 | 初期値 | 意味 |
| --- | --- | ---: | --- |
| movement | `speed_px_per_second` | 260 | 最大移動速度（px/秒） |
| movement | `jump_velocity_px_per_second` | -440 | ジャンプの初速（px/秒、上向きは負） |
| movement | `gravity_px_per_second_squared` | 1100 | 下向きの重力加速度（px/秒²） |
| movement | `acceleration_px_per_second_squared` | 2200 | 地上での横方向の加減速（px/秒²） |
| movement | `air_control_multiplier` | 0.8 | 空中での横方向の加減速倍率 |
| movement | `coyote_seconds` | 0.1 | 足場を離れた直後でもジャンプできる猶予（秒） |
| movement | `jump_buffer_seconds` | 0.1 | 着地前のジャンプ入力を保持する時間（秒） |
| input | `stick_deadzone` | 0.22 | 左スティックの移動入力を無視する範囲（0以上、1未満） |
| round | `countdown_seconds` | 3 | スタート前のカウントダウン（秒、0で省略） |
| round | `run_seconds` | 75 | 走行制限時間（秒、0より大きい値） |
| round | `results_seconds` | 3 | 結果表示の長さ（秒、0で省略） |

エクスポートする場合は、Godot のエクスポート設定で `config/gameplay.json` を非リソースファイルの対象に含めてください。

## 動作確認

`dotnet build` 後、Godot .NET 実行ファイルに次の引数を渡すと、4台分の合成コントローラー入力で走行からラウンドリセットまでを確認できます。

```
--headless --path . --fixed-fps 60 --script res://tests/phase1_smoke.gd
```
