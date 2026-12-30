using System.Collections.Generic;
using OpenHOI3.Sim.Agents;
using OpenHOI3.Sim.Agreements;
using OpenHOI3.Sim.Countries;
using OpenHOI3.Sim.Movement;
using OpenHOI3.Sim.Playthrough;
using OpenHOI3.Sim.Provinces;
using OpenHOI3.Sim.Units;

namespace OpenHOI3.Sim.Combat;

/// <summary>
/// Tells a player, once a day, of the provinces where divisions of his have been encircled (OUR_UNITS_ENCIRCLED) and
/// where he has encircled an enemy's (ENEMY_UNITS_ENCIRCLED): one message a province, with how many. A division is
/// encircled where no province beside it is safe to fall back to, so that losing a battle destroys it, or where the land
/// it stands on has been cut off from every capital of its side since the day before. A port changes neither. Tells
/// only, and changes nothing in the game.
/// </summary>
internal static class CEncircled
{
	/// <summary>A division is told of again only after this many hours of not being encircled.</summary>
	private const long QuietHours = 7 * 24;

	private static CGameState? _game;

	// By division: the last hour it was encircled, and where it stood at the last look.
	private static Dictionary<int, long>? _closed;
	private static Dictionary<int, int>? _stood;

	// By country: its side's land in one piece with a capital, and what has been cut off from one, at the last look.
	private static Dictionary<CCountryTag, HashSet<int>>? _linked;
	private static Dictionary<CCountryTag, HashSet<int>>? _cut;

	/// <summary>At the start of CPlaythrough.RunHour, which every hour that turns a day runs.</summary>
	public static void Hour(CGameState state, CDate before)
	{
		if (state.Date == before || state.Played.Count == 0)
		{
			return;
		}
		bool first = _game != state;
		if (first)
		{
			_game = state;
			_closed = new Dictionary<int, long>();
			_stood = new Dictionary<int, int>();
			_linked = new Dictionary<CCountryTag, HashSet<int>>();
			_cut = new Dictionary<CCountryTag, HashSet<int>>();
		}

		// By player and province: how many are encircled there, and whether one of them is newly so. The enemy's first.
		var counts = new Dictionary<(CCountryTag, int, bool), int>();
		var fresh = new List<(CCountryTag, int, bool)>();
		var others = new Dictionary<(CCountryTag, int, bool), CCountryTag>();
		var linked = new Dictionary<CCountryTag, HashSet<int>>();
		var cut = new Dictionary<CCountryTag, HashSet<int>>();
		var stood = new Dictionary<int, int>();

		for (int c = 0; c < state.Countries.Count; c++)
		{
			CCountry country = state.Countries[c];
			List<CUnit> units = country.UnitsInOrder();
			if (units.Count == 0)
			{
				continue;
			}
			// Whether it matters to a player: his own, or at war with him.
			var players = new List<CCountryTag>();
			for (int p = 0; p < state.Countries.Count; p++)
			{
				CCountryTag tag = state.Countries[p].Tag;
				if (state.Played.Contains(tag) && tag != country.Tag && CMovementRules.IsEnemy(state, tag, country.Tag))
				{
					players.Add(tag);
				}
			}
			bool own = state.Played.Contains(country.Tag);
			HashSet<int>? home = null;
			HashSet<int>? off = null;
			if ((own && AtWar(state, country)) || players.Count > 0)
			{
				home = Linked(state, country);
				off = CutOff(state, country, home);
				linked[country.Tag] = home;
				cut[country.Tag] = off;
			}
			for (int i = 0; i < units.Count; i++)
			{
				CUnit unit = units[i];
				if (unit.Kind != EUnitKind.Division || unit.IsRemoved || unit.Location <= 0 || state.Province(unit.Location).IsSea)
				{
					continue;
				}
				int place = CPlaythroughPockets.Place(state, unit);
				stood[unit.Id] = place;
				if (home is null || state.Province(place).IsSea || CMovementRules.IsEnemyIn(state, state.Province(place).Controller, country.Tag, place)
					|| !(off!.Contains(place) || IsClosed(state, country, unit, state.Province(place))))
				{
					continue;
				}
				// One that came by sea or air into it chose to; one whose game was just loaded was in it before.
				bool isNew = !first && !CameAcross(state, unit, place)
					&& (!_closed!.TryGetValue(unit.Id, out long when) || state.TotalHours - when >= QuietHours);
				var closers = new HashSet<CCountryTag>();
				CCountryTag? foe = Closers(state, country, place, off!, closers);
				if (closers.Count == 0)
				{
					continue;
				}
				_closed![unit.Id] = state.TotalHours;
				if (own)
				{
					Count(counts, fresh, others, (country.Tag, place, true), foe ?? country.Tag, isNew);
				}
				for (int p = 0; p < players.Count; p++)
				{
					if (closers.Contains(players[p]))
					{
						Count(counts, fresh, others, (players[p], place, false), country.Tag, isNew);
					}
				}
			}
		}
		_linked = linked;
		_cut = cut;
		_stood = stood;
		for (int i = 0; i < fresh.Count; i++)
		{
			(CCountryTag, int, bool) key = fresh[i];
			Tell(state, key.Item1, key.Item2, key.Item3, counts[key], others[key]);
		}
	}

	private static void Count(Dictionary<(CCountryTag, int, bool), int> counts, List<(CCountryTag, int, bool)> fresh,
		Dictionary<(CCountryTag, int, bool), CCountryTag> others, (CCountryTag, int, bool) key, CCountryTag other, bool isNew)
	{
		counts.TryGetValue(key, out int count);
		counts[key] = count + 1;
		others.TryAdd(key, other);
		if (isNew && !fresh.Contains(key))
		{
			fresh.Add(key);
		}
	}

	private static bool AtWar(CGameState state, CCountry country)
	{
		for (int i = 0; i < state.Countries.Count; i++)
		{
			if (CMovementRules.IsEnemy(state, state.Countries[i].Tag, country.Tag) && state.Countries[i].Tag.Value != Revolts.CRebelFactions.Rebels)
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>
	/// Whether no province beside this one is safe to fall back to: the engine's own rule for a beaten unit
	/// (CCombatRetreat.FindRetreatProvince), less its last resort of slipping away into the enemy's empty ground.
	/// </summary>
	private static bool IsClosed(CGameState state, CCountry country, CUnit unit, CProvince here)
	{
		for (int i = 0; i < here.Edges.Length; i++)
		{
			CProvinceEdge edge = here.Edges[i];
			CProvince next = state.Province(edge.To);
			if (next.Id != 0 && !next.IsSea && edge.Kind != EProvinceEdgeKind.Impassable
				&& !CMovementRules.IsEnemyIn(state, next.Controller, country.Tag, next.Id)
				&& CMovementRules.MayStandIn(state, country, unit, next) && !CMovementRules.IsCrossingBlocked(state, country, unit, edge)
				&& CCombatRetreat.EnemyStrengthIn(state, country.Tag, next.Id, false) < 1)
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>Whether a division was at sea, somewhere not beside this province, or nowhere at the last look.</summary>
	private static bool CameAcross(CGameState state, CUnit unit, int place)
	{
		return !_stood!.TryGetValue(unit.Id, out int was) || (was != place && state.Province(was).EdgeTo(place) is null);
	}

	/// <summary>The land its side holds in one piece with a capital of its side.</summary>
	private static HashSet<int> Linked(CGameState state, CCountry country)
	{
		var land = new HashSet<int>();
		var open = new Queue<int>();
		var side = new Dictionary<CCountryTag, bool>();
		for (int i = 0; i < state.Countries.Count; i++)
		{
			int capital = state.Countries[i].ActingCapital;
			if (capital > 0 && Holds(state, country, state.Countries[i].Tag, side) && state.Province(capital).Controller is { } holder
				&& Holds(state, country, holder, side) && land.Add(capital))
			{
				open.Enqueue(capital);
			}
		}
		Spread(state, country, land, open, side);
		return land;
	}

	private static void Spread(CGameState state, CCountry country, HashSet<int> land, Queue<int> open, Dictionary<CCountryTag, bool> side)
	{
		while (open.Count > 0)
		{
			CProvince here = state.Province(open.Dequeue());
			for (int i = 0; i < here.Edges.Length; i++)
			{
				CProvince next = state.Province(here.Edges[i].To);
				if (next.Id != 0 && !next.IsSea && here.Edges[i].Kind != EProvinceEdgeKind.Impassable && next.Controller is { } holder
					&& !land.Contains(next.Id) && Holds(state, country, holder, side))
				{
					land.Add(next.Id);
					open.Enqueue(next.Id);
				}
			}
		}
	}

	/// <summary>Whether a country is of this one's side: itself, an ally, or one fighting beside it.</summary>
	private static bool Holds(CGameState state, CCountry country, CCountryTag holder, Dictionary<CCountryTag, bool> side)
	{
		if (!side.TryGetValue(holder, out bool holds))
		{
			holds = holder == country.Tag || (!CMovementRules.IsEnemy(state, holder, country.Tag) && CApproaches.MayOperateIn(state, country, holder));
			side[holder] = holds;
		}
		return holds;
	}

	/// <summary>
	/// The side's pieces of land with no capital that were in one with a capital at the last look, or were cut off then
	/// already. A piece larger than what is left with the capital is no pocket - the capital is what was cut off - and
	/// counts with <paramref name="linked"/>.
	/// </summary>
	private static HashSet<int> CutOff(CGameState state, CCountry country, HashSet<int> linked)
	{
		var off = new HashSet<int>();
		_linked!.TryGetValue(country.Tag, out HashSet<int>? was);
		_cut!.TryGetValue(country.Tag, out HashSet<int>? cut);
		if (was is null || cut is null)
		{
			return off;
		}
		var side = new Dictionary<CCountryTag, bool>();
		int withCapital = linked.Count;
		for (int i = 1; i < state.Provinces.Count; i++)
		{
			CProvince province = state.Province(i);
			if (linked.Contains(i) || off.Contains(i) || !(was.Contains(i) || cut.Contains(i)) || province.IsSea
				|| province.Controller is not { } holder || !Holds(state, country, holder, side))
			{
				continue;
			}
			var piece = new HashSet<int> { i };
			var open = new Queue<int>();
			open.Enqueue(i);
			Spread(state, country, piece, open, side);
			(piece.Count > withCapital ? linked : off).UnionWith(piece);
		}
		return off;
	}

	/// <summary>
	/// Those at war with a country that hold land beside its side's piece of land around a province - or beside the
	/// province alone, where that piece is no pocket - or stand beside the province. The first is answered.
	/// </summary>
	private static CCountryTag? Closers(CGameState state, CCountry country, int place, HashSet<int> off, HashSet<CCountryTag> closers)
	{
		CCountryTag? first = null;
		var land = new HashSet<int> { place };
		if (off.Contains(place))
		{
			var open = new Queue<int>();
			open.Enqueue(place);
			Spread(state, country, land, open, new Dictionary<CCountryTag, bool>());
		}
		var pieces = new List<int>(land);
		for (int k = 0; k < pieces.Count; k++)
		{
			CProvince here = state.Province(pieces[k]);
			for (int i = 0; i < here.Edges.Length; i++)
			{
				CProvince next = state.Province(here.Edges[i].To);
				if (next.Id == 0 || next.IsSea)
				{
					continue;
				}
				if (next.Controller is { } holder && holder.Value != Revolts.CRebelFactions.Rebels && CMovementRules.IsEnemy(state, holder, country.Tag))
				{
					first ??= holder;
					closers.Add(holder);
				}
				for (int c = 0; pieces[k] == place && c < state.Countries.Count; c++)
				{
					CCountryTag tag = state.Countries[c].Tag;
					if (state.Played.Contains(tag) && !closers.Contains(tag) && CMovementRules.IsEnemy(state, tag, country.Tag) && Stands(state, state.Countries[c], next.Id))
					{
						first ??= tag;
						closers.Add(tag);
					}
				}
			}
		}
		return first;
	}

	private static bool Stands(CGameState state, CCountry country, int province)
	{
		List<CUnit> units = country.UnitsInOrder();
		for (int i = 0; i < units.Count; i++)
		{
			if (units[i].Location == province && CMovementRules.IsLandUnit(units[i]) && !units[i].IsRemoved)
			{
				return true;
			}
		}
		return false;
	}

	private static void Tell(CGameState state, CCountryTag player, int province, bool own, int count, CCountryTag other)
	{
		string number = count.ToString();
		state.RaisePactMessage(new CPactMessage(own ? "OUR_UNITS_ENCIRCLED" : "ENEMY_UNITS_ENCIRCLED", "", "", player, other)
		{
			Told = player,
			Messenger = "MESSAGE_HEAD_MARS",
			Province = province,
			Values = new (string, string)[]
			{
				("AMOUNT", own ? number + " of our units" : count == 1 ? "1 unit" : number + " units"), ("LOCATION", state.Province(province).Name),
			},
		});
	}
}
