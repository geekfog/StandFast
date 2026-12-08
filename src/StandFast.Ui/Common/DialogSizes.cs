using MudBlazor;

namespace StandFast.Ui.Common;

/// <summary>Dialog sizes shared by more than one screen.</summary>
public static class DialogSizes
{
    /// <summary>Wider than the default, for a dialog carrying a markdown editor with its own toolbar, or a table of rows.</summary>
    public static readonly DialogOptions Wide = new() { MaxWidth = MaxWidth.Medium, FullWidth = true };

    /// <summary>Wider again, for a dialog laid out along the calendar. A click outside leaves it open, since it holds changes until they are saved.</summary>
    public static readonly DialogOptions Schedule = Wide with { MaxWidth = MaxWidth.Large, BackdropClick = false };
}
