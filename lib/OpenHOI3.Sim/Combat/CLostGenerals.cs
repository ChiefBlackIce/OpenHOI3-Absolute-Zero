using System.Collections.Generic;
using OpenHOI3.Sim.Agreements;
using OpenHOI3.Sim.Countries;
using OpenHOI3.Sim.Leaders;
using OpenHOI3.Sim.Movement;
using OpenHOI3.Sim.Units;

namespace OpenHOI3.Sim.Combat;

/// <summary>
/// A land division that is surrounded and destroyed takes its general with it 70 times in 100, and the players concerned are told:
/// his own country's (OUR_GENERAL_LOST) and those that destroyed the division (ENEMY_GENERAL_LOST).
/// </summary>
internal static class CLostGenerals
{
	/// <summary>How many times in 100 he dies with his division.</summary>
	private const int DeathChance = 70;

	// Who is destroying which unit, noted just before the unit is taken out of the game. Only messages read it.
	private static CUnit? _unit;
	private static long _hour;
	private static List<CCountryTag>? _foes;

	/// <summary>At the start of CCombatRetreat.Retreat: whoever fights on the other side.</summary>
	public static void NoteRetreat(CGameState state, CUnit unit, CCombatSide side)
	{
		_unit = unit;
		_hour = state.TotalHours;
		_foes = new List<CCountryTag>(side.Combat.Other(side).Countries);
	}

	/// <summary>At the start of CCombatRetreat.Shatter: whoever fights it in any of its battles.</summary>
	public static void NoteShatter(CGameState state, CUnit unit)
	{
		_unit = unit;
		_hour = state.TotalHours;
		_foes = new List<CCountryTag>();
		for (int i = 0; i < unit.Combats.Count; i++)
		{
			CCombat combat = unit.Combats[i];
			if (combat.SideOf(unit) is { } side)
			{
				_foes.AddRange(combat.Other(side).Countries);
			}
		}
	}

	/// <summary>At the start of CWarfareTally.UnitLost: the killer the game itself names, where no battle was noted this hour.</summary>
	public static void NoteKiller(CGameState state, CCountryTag? killer, CUnit unit)
	{
		if (_foes is not null && _unit == unit && _hour == state.TotalHours)
		{
			return;
		}
		_unit = unit;
		_hour = state.TotalHours;
		_foes = new List<CCountryTag>();
		if (killer is { } by)
		{
			_foes.Add(by);
		}
	}

	/// <summary>In CCombatRetreat.RemoveFromGame, in place of taking the unit's leader off it.</summary>
	public static void LoseLeader(CGameState state, CUnit unit, EUnitRemoval reason)
	{
		CLeader? leader = unit.Leader;
		CLeaders.SetLeader(state, unit, null, false, false);
		if (leader is null || unit.Kind != EUnitKind.Division
			|| (reason != EUnitRemoval.NoRetreat && reason != EUnitRemoval.Shattered && reason != EUnitRemoval.CutOff)
			|| state.Country(leader.Country) is not { } home)
		{
			return;
		}
		// The other times he gets away, and is free for another command. The game's own dice, so every player rolls the same.
		if (state.Random.Next(100) >= DeathChance)
		{
			return;
		}
		home.ActiveLeaders.Remove(leader);

		var foes = new List<CCountryTag>();
		if (_foes is not null && _unit == unit && _hour == state.TotalHours)
		{
			for (int i = 0; i < _foes.Count; i++)
			{
				if (_foes[i] != home.Tag && !foes.Contains(_foes[i]))
				{
					foes.Add(_foes[i]);
				}
			}
		}
		if (state.Played.Contains(home.Tag))
		{
			Tell(state, "OUR_GENERAL_LOST", home.Tag, home.Tag, foes.Count > 0 ? foes[0] : home.Tag, unit, leader);
		}
		for (int i = 0; i < foes.Count; i++)
		{
			if (state.Played.Contains(foes[i]) && CMovementRules.IsEnemy(state, foes[i], unit.Owner))
			{
				Tell(state, "ENEMY_GENERAL_LOST", foes[i], foes[i], home.Tag, unit, leader);
			}
		}
	}

	private static void Tell(CGameState state, string type, CCountryTag told, CCountryTag first, CCountryTag second, CUnit unit, CLeader leader)
	{
		state.RaisePactMessage(new CPactMessage(type, "", "", first, second)
		{
			Told = told,
			Messenger = "MESSAGE_HEAD_MARS",
			Province = unit.Location,
			Values = new (string, string)[]
			{
				("NAME", leader.Name), ("UNIT", unit.Name), ("LOCATION", state.Province(unit.Location).Name),
			},
		});
	}
}
