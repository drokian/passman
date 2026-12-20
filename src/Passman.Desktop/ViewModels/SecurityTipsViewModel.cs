using CommunityToolkit.Mvvm.Input;
using Passman.Desktop.Resources;

namespace Passman.Desktop.ViewModels;

/// <summary>
/// Short advice about passwords and vaults, each with the reason behind it. Shown as a page of
/// its own before a vault is open, and inside the vault page afterwards.
/// </summary>
/// <remarks>
/// The advice is the same for everyone: nothing here looks at the vault. It must agree with
/// docs/security-design.md, which explains the same points in depth.
/// </remarks>
/// <param name="close">Called when the user is done reading.</param>
public sealed partial class SecurityTipsViewModel(Action close) : ViewModelBase
{
    /// <summary>The tips, the most important first, in the language used when they were opened (it cannot change meanwhile).</summary>
    public IReadOnlyList<SecurityTip> Tips { get; } =
    [
        new(Strings.Tip_Master_Title, Strings.Tip_Master_Text),
        new(Strings.Tip_Forgotten_Title, Strings.Tip_Forgotten_Text),
        new(Strings.Tip_Reuse_Title, Strings.Tip_Reuse_Text),
        new(Strings.Tip_Generate_Title, Strings.Tip_Generate_Text),
        new(Strings.Tip_Backup_Title, Strings.Tip_Backup_Text),
        new(Strings.Tip_OldCopies_Title, Strings.Tip_OldCopies_Text),
        new(Strings.Tip_Clipboard_Title, Strings.Tip_Clipboard_Text),
        new(Strings.Tip_Limits_Title, Strings.Tip_Limits_Text),
    ];

    [RelayCommand]
    private void Close() => close();
}

/// <summary>One piece of advice.</summary>
/// <param name="Title">What to do, in one sentence.</param>
/// <param name="Text">Why, and how.</param>
public sealed record SecurityTip(string Title, string Text);
