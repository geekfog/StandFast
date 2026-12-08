using MudBlazor;

namespace StandFast.Ui.Common;

/// <summary>For a form that stays open and is refilled for the next entry after each save, cancel, or edit.</summary>
public static class FormReset
{
    /// <summary>Clears the form's messages and marks its fields untouched, so an emptied field shows an error only after the next Add or Save.</summary>
    public static async Task ClearValidationAsync(this MudForm? form)
    {
        if (form is null)
        {
            return;
        }

        form.ResetTouched();
        await form.ResetValidationAsync();
    }
}
