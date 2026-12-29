using System.Collections.Generic;
using OpenHOI3.Content.Settings;

namespace OpenHOI3.Tests.Content;

/// <summary>Whether a mod's interface moves, <c>interface_animations</c> in <c>openhoi_settings.txt</c> (<c>docs/mechanics/uilanguage.md</c>, section 14.2).</summary>
public class InterfaceAnimationsSettingTests
{
	[Fact]
	public void It_moves_until_the_player_says_otherwise_and_the_file_keeps_that()
	{
		var problems = new List<string>();
		Assert.True(CEnhancedSettings.Default.InterfaceAnimations);
		Assert.True(CEnhancedSettingsFile.Parse("interface_sway = 0", "test", problems.Add).InterfaceAnimations);
		string text = CEnhancedSettingsFile.Write(CEnhancedSettings.Default with { InterfaceAnimations = false });
		Assert.Contains("interface_animations = no\n", text);
		Assert.False(CEnhancedSettingsFile.Parse(text, "test", problems.Add).InterfaceAnimations);
		Assert.Empty(problems);
	}
}
