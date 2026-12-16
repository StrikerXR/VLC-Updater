using Microsoft.UI.Xaml.Controls;
using VlcUpdater.Services;
using VlcUpdater.Views;

namespace VlcUpdater;

/// <summary>
/// First run with VLC already installed: the updater has no record of which nightly that is, so it asks once.
/// Yes = the newest. No = install the newest. "I don't know" = help find the build date in VLC's About box;
/// "Skip this" (or a date that matches nothing) installs the newest, because a possibly-old build is the riskier guess.
/// The question is asked again on the next launch if nothing was installed or recorded. Wording lives in Strings.cs.
/// </summary>
public sealed partial class MainWindow
{
    /// <summary>The nightly that is installed, or null when it isn't known and the newest should be installed.</summary>
    private async Task<string?> IdentifyInstalledAsync(BuildInfo latest, VlcArch target, IReadOnlyList<string> folders)
    {
        var result = await ShowDialogAsync(new ContentDialog
        {
            XamlRoot = Root.XamlRoot,
            Title = Strings.FirstRunQuestion,
            Content = Strings.FirstRunQuestionBody(latest.Folder, target),
            PrimaryButtonText = Strings.AnswerYes,
            SecondaryButtonText = Strings.AnswerNo,
            CloseButtonText = Strings.AnswerUnsure,
            DefaultButton = ContentDialogButton.Close // Enter never installs anything from here
        });

        if (result == ContentDialogResult.Primary) return latest.Folder;
        if (result == ContentDialogResult.Secondary) return null;

        var dialog = new BuildDateDialog(Root.XamlRoot, folders);
        dialog.OpenVlcRequested += (_, _) =>
        {
            try { VlcProcess.Launch(); } catch { /* they can open it themselves */ }
        };
        return await ShowDialogAsync(dialog) == ContentDialogResult.Primary ? dialog.Matched : null;
    }
}
