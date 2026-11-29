// 試合全体の進行と画面遷移、再戦時の初期化を管理する。

using System;
using System.Linq;
using Godot;

public partial class Workshop
{
	private int[] _participants = Array.Empty<int>();

	private void ShowTitle()
	{
		ResetMatch();
		ResetLobby();
		_phase = Phase.Title;
		QueueRedraw();
	}

	private void ResetMatch()
	{
		_round = 0;
		ResetScores();
		ClearParts();
		_pulses.Clear();
		foreach (Runner runner in _players)
		{
			runner.Reset(Vector2.Zero);
			runner.Hide();
		}
	}

	private void HandleMatchInput(InputEvent input)
	{
		bool enter = input is InputEventKey { PhysicalKeycode: Key.Enter, Pressed: true, Echo: false };
		bool escape = input is InputEventKey { PhysicalKeycode: Key.Escape, Pressed: true, Echo: false };
		bool building = _phase == Phase.Building;
		int confirm = building ? _input.PlacePlayer(input) : _input.JumpPlayer(input);
		int cancel = building ? _input.CancelPlacementPlayer(input) : _input.CancelPlayer(input);

		switch (_phase)
		{
			case Phase.Title when enter || (SkipLobby ? confirm == 0 : confirm >= 0):
				if (SkipLobby)
				{
					_participants = new[] { 0 };
					_joinedWithPad[0] = input is InputEventJoypadButton;
					StartMatch();
				}
				else
					_phase = Phase.Join;
				break;
			case Phase.Title:
				ChangeStageSelection(input);
				break;
			case Phase.Join when escape:
				ShowTitle();
				break;
			case Phase.Join:
				HandleLobbyInput(input, confirm, cancel);
				break;
			case Phase.Building:
				HandleBuildInput(input, confirm, cancel);
				break;
			case Phase.MatchResults when enter || _participants.Contains(confirm):
				StartMatch();
				break;
			case Phase.MatchResults when escape || _participants.Contains(cancel):
				ShowTitle();
				break;
		}
		QueueRedraw();
	}

	private void StartMatch()
	{
		ResetMatch();
		foreach (int slot in _participants)
			_players[slot].SetAppearance(_actorIndices[slot], SlotColor(slot));
		StartBuild();
	}

	private void AdvanceMatchPhase(double delta)
	{
		switch (_phase)
		{
			case Phase.Building:
				MoveBuildCursor(delta);
				break;
			case Phase.Starting:
				AdvanceCountdown(delta);
				break;
			case Phase.Results:
				_phaseRemaining -= delta;
				if (_phaseRemaining <= 0)
					AdvanceAfterResults();
				break;
			default:
				return;
		}

		QueueRedraw();
	}

	private void AdvanceAfterResults()
	{
		if (_round >= _settings.Match.Rounds)
			_phase = Phase.MatchResults;
		else
			StartBuild();
	}
}
