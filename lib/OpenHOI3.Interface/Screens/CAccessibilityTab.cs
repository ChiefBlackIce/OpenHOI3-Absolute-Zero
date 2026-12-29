namespace OpenHOI3.Interface.Screens;

/// <summary>
/// The names of the options' fifth tab (<c>docs/mechanics/gameoptions.md</c>, section 3, <i>Accessibility</i>), ours: what helps
/// somebody who sees or hears badly or cannot bear motion, in one place. A mod's interface files declare two windows, which the
/// engine makes as parts of the options: the tab's own, and one that holds its key. **Any row of ours may stand in it** - the
/// interface's scale, the density, the cursors, how things move, the original's map colours - and one that does is looked for
/// there first; each is one row wherever it stands. With none declared the options have the original's four tabs.
/// </summary>
public static class CAccessibilityTab
{
	/// <summary>The tab's window, shown in the place of the others'.</summary>
	public const string WindowName = "openhoi_accessibility_options";

	/// <summary>The window beside the original's four keys, and the key in it.</summary>
	public const string TabWindowName = "openhoi_accessibility_tab";

	public const string TabButton = "openhoi_settings_tab_accessibility";

	/// <summary>Whether the interface moves (<c>uilanguage.md</c>, section 14.2): a box, ticked where it does, in force as it is pressed.</summary>
	public const string AnimationsBox = "openhoi_interface_animations_checkbox";

	/// <summary>Its label, whose text is the file's own.</summary>
	public const string AnimationsLabel = "openhoi_interface_animations_label";

	/// <summary>The tab's fact, <c>yes</c> or <c>no</c>: whether the box is ticked, which the sway's row goes by.</summary>
	public const string AnimationsFact = "animations";
}
