using System.Collections.Generic;
using OpenHOI3.Sim.Countries;

namespace OpenHOI3.Sim.Script;

/// <summary>
/// A figure an enhanced game's effect takes as a number or as the name of a variable of the scope's country, read as the
/// effect runs: <c>docs/mechanics/effects.md</c>, section 10.2. A variable never set is nought, and so is every one of no
/// country.
/// </summary>
public static class CScriptValue
{
	public static CFixedPoint Of(CScriptArgument argument, CCountry? country)
	{
		return argument.Variable.Length == 0 ? argument.Amount
			: country?.Variables.GetValueOrDefault(argument.Variable) ?? CFixedPoint.Zero;
	}

	/// <summary>One of a block's own keys as such a figure, or null where it was not written.</summary>
	public static CFixedPoint? Field(CEffect effect, string key, CCountry? country)
	{
		return CEffects.Field(effect, key) is { } argument ? Of(argument, country) : null;
	}
}
