// Absolute Zero's tactic rules.
using OpenHOI3.Sim.Units;
namespace OpenHOI3.Sim.Combat;
public static class CTacticRules
{
	// ECombatCondition.HasMobileUnit, added after the engine's own kinds.
	public const int HasMobileUnit = 17;

	// The leader's aggression counts only when it is set. At nought every tactic keeps its weight. Otherwise a tactic of the
	// same leaning is raised and one of the opposite leaning lowered by 1 - AGGRESSIVNESS_SELECTION_IMPACT x aggression x the
	// tactic's aggressiveness: at 0.75 a full match is four times as likely and a full opposite a quarter. A tactic with no
	// aggressiveness is never changed.
	public static long Weigh(CGameState state, CCombatTactic tactic, long aggression, long weight)
	{
		CFixedPoint leaning = tactic.Aggressiveness;
		long match = Cap(aggression) * Cap(leaning.Raw) / 1000;
		if (match == 0) return weight;
		CFixedPoint impact = state.Defines["military", "AGGRESSIVNESS_SELECTION_IMPACT"];
		long share = 1000 - impact.Raw * (match < 0 ? -match : match) / 1000;
		if (share < 50) share = 50;
		if (share > 1000) share = 1000;
		return match > 0 ? weight * 1000 / share : weight * share / 1000;
	}

	// has_mobile_unit: a unit on the side's front has at least half its brigades is_mobile.
	public static bool IsMobile(CCombatSide side)
	{
		for (int i = 0; i < side.Front.Count; i++)
		{
			CUnit unit = side.Front[i];
			int mobile = 0;
			for (int j = 0; j < unit.SubUnits.Count; j++)
				if (unit.SubUnits[j].Type.Flag("is_mobile")) mobile++;
			if (mobile > 0 && mobile * 2 >= unit.SubUnits.Count) return true;
		}
		return false;
	}

	// Reads "has_mobile_unit = yes" (or no) in a trigger block; false for every other line.
	public static bool Read(CCombatCondition group, string key, string value)
	{
		if (key != "has_mobile_unit" || value == null) return false;
		value = value.ToLowerInvariant();
		if (value != "yes" && value != "no") return false;
		group.Children.Add(new CCombatCondition((ECombatCondition)HasMobileUnit, value == "yes", 0, ""));
		return true;
	}

	// The aggression a side picks its tactic with. A computer country's is the engine's own (its headquarters' stance) plus what
	// its main doctrine and its highest ranked general's traits add, from -1000 to 1000. Nothing but the pick reads it. A side
	// led by a country a person plays keeps the engine's figure.
	public static long Aggression(CGameState state, CCombat combat, CCombatSide side)
	{
		long own = CCombatTactics.Aggressiveness(state, combat, side);
		OpenHOI3.Sim.Countries.CCountryTag tag;
		OpenHOI3.Sim.Leaders.CLeader leader = CCombatLeaders.HighestRanked(side);
		if (leader != null && leader.Unit != null) tag = leader.Unit.Owner;
		else if (side.Countries.Count > 0) tag = side.Countries[0];
		else return Cap(own);
		if (state.Played.Contains(tag)) return Cap(own);
		return Cap(own + Doctrine(state.Country(tag), side.IsAttacker) + Traits(side));
	}

	// Never beyond -1 and 1, whoever's it is and wherever it comes from.
	public static long Cap(long aggression)
	{
		return aggression > 1000 ? 1000 : aggression < -1000 ? -1000 : aggression;
	}

	// The four main doctrines shut each other out.
	public static long Doctrine(OpenHOI3.Sim.Countries.CCountry country, bool attacks)
	{
		if (country == null) return 0;
		if (Has(country, "blitzkrieg")) return 250;
		if (Has(country, "deep_battle_doctrine")) return attacks ? 250 : 0;
		if (Has(country, "grand_battle_plan")) return attacks ? 0 : -500;
		return 0; // superior_firepower, or none yet
	}

	private static bool Has(OpenHOI3.Sim.Countries.CCountry country, string technology)
	{
		int level;
		return country.TechnologyLevels.TryGetValue(technology, out level) && level > 0;
	}

	// The same in attack and defence, but Mobile_defender in defence alone. A trait and its second step count once.
	public static long Traits(CCombatSide side)
	{
		long sum = 0;
		if (CCombatLeaders.HasTrait(side, "offensive_doctrine") || CCombatLeaders.HasTrait(side, "offensive_doctrine_II")) sum += 250;
		if (CCombatLeaders.HasTrait(side, "panzer_leader") || CCombatLeaders.HasTrait(side, "panzer_leader_II")) sum += 250;
		if (CCombatLeaders.HasTrait(side, "defensive_doctrine") || CCombatLeaders.HasTrait(side, "defensive_doctrine_II")) sum -= 250;
		if (CCombatLeaders.HasTrait(side, "old_guard")) sum -= 250;
		if (CCombatLeaders.HasTrait(side, "Trial_by_fire")) sum += 250;
		if (!side.IsAttacker && CCombatLeaders.HasTrait(side, "Mobile_defender")) sum += 250;
		return sum;
	}
}
