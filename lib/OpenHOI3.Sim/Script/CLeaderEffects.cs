using System;
using OpenHOI3.Sim.Countries;
using OpenHOI3.Sim.Leaders;

namespace OpenHOI3.Sim.Script;

/// <summary>
/// An enhanced game's effects on one of the country's leaders, named by his number as <c>kill_leader</c> names one: one in
/// service, or with <c>include_inactive = yes</c> any it has - <c>add_leader_trait</c>, <c>remove_leader_trait</c> and <c>change_leader_skill</c>:
/// <c>docs/mechanics/effects.md</c>, section 10.5.
/// </summary>
public static class CLeaderEffects
{
	public static bool TryRun(CGameState state, CEffect effect, CEventScope scope)
	{
		if (effect.Keyword is not ("add_leader_trait" or "remove_leader_trait" or "change_leader_skill"))
		{
			return false;
		}
		CCountry? country = state.Country(scope.Country);
		if (Leader(country, effect) is not { } leader)
		{
			return true;
		}
		if (!country!.ActiveLeaders.Contains(leader))
		{
			// A save says nothing else of a leader not in service (CLeader.ChangedWhileInactive).
			leader.ChangedWhileInactive = true;
		}
		if (effect.Keyword == "change_leader_skill")
		{
			ChangeSkill(leader, (int)CConditions.WholeOf(CEffects.Field(effect, "value")?.Amount ?? CFixedPoint.Zero));
			return true;
		}
		if (Trait(state, effect) is not { } trait)
		{
			return true;
		}
		if (effect.Keyword == "add_leader_trait")
		{
			leader.TraitsTaken.Remove(trait);
			if (!leader.Traits.Contains(trait))
			{
				leader.Traits.Add(trait);
			}
		}
		else if (leader.Traits.RemoveAll(held => held == trait) > 0)
		{
			// Noted, or a load would give him the trait back out of his file (CLeader.TraitsTaken).
			leader.TraitsTaken.Add(trait);
		}
		return true;
	}

	/// <summary>
	/// The country's leader a block names, or null: one in service, and with its <c>include_inactive = yes</c> one who is not
	/// - whose day has not come, or who was taken out of service.
	/// </summary>
	public static CLeader? Leader(CCountry? country, CEffect effect)
	{
		if (CEffects.Field(effect, "leader") is not { } named)
		{
			return null;
		}
		long id = CConditions.WholeOf(named.Amount);
		return country?.ActiveLeaders.Find(leader => leader.Id == id)
			?? (CEffects.Field(effect, "include_inactive")?.IsYes == true ? country?.Leaders.Find(leader => leader.Id == id) : null);
	}

	/// <summary>The trait a block names, or null.</summary>
	public static CTrait? Trait(CGameState state, CEffect effect)
	{
		if (CEffects.Field(effect, "trait") is not { } named)
		{
			return null;
		}
		foreach (CTrait trait in state.Traits)
		{
			if (trait.Key.Equals(named.Text, StringComparison.Ordinal))
			{
				return trait;
			}
		}
		return null;
	}

	/// <summary>
	/// So many levels of skill more, or fewer, held between nothing and the most: his experience is raised to the new
	/// skill's floor, or set back to it, so that the next battle does not give the old skill back.
	/// </summary>
	private static void ChangeSkill(CLeader leader, int by)
	{
		int skill = Math.Clamp(leader.Skill + by, 0, CLeaders.MostSkill);
		if (skill == leader.Skill)
		{
			return;
		}
		bool lost = skill < leader.Skill;
		leader.Skill = skill;
		CFixed15 floor = CLeaders.Floor(skill);
		if (lost || leader.Experience < floor)
		{
			leader.Experience = floor;
		}
	}
}
