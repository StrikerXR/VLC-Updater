using System.Security;
using Microsoft.Win32;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace VlcUpdater.Services;

/// <summary>
/// Windows notifications for an unpackaged app: the AUMID and the protocol registration Windows needs to show the
/// toast with our name/icon and to open the app when it is clicked, plus <see cref="Show"/>.
///
/// The links in a toast start this exe again ("vlcupdater:update"); Services/LaunchIntent.cs decides what is
/// allowed. Everything created here is removed by <see cref="Unregister"/>, and installer.iss removes the same keys.
/// To add a toast: call <see cref="Show"/> — do not build XML anywhere else.
/// </summary>
public static class Toast
{
    private const string Aumid = AppConfig.Aumid;
    private const string Protocol = AppConfig.Protocol;

    private const string AumidKey = @"Software\Classes\AppUserModelId\" + Aumid;
    private const string ProtocolKey = @"Software\Classes\" + Protocol;
    // Created by Windows itself the first time a toast is shown for our AUMID.
    private const string NotifySettingsKey = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings\" + Aumid;

    private static string ExePath => Environment.ProcessPath
        ?? throw new InvalidOperationException("Couldn't work out where this app is installed.");

    /// <summary>Makes Windows show "VLC Updater" + our icon as the sender, and lets a click start the app.</summary>
    public static void Register()
    {
        var exe = ExePath;

        using (var k = Registry.CurrentUser.CreateSubKey(AumidKey))
        {
            k.SetValue("DisplayName", AppConfig.AppName);
            k.SetValue("IconUri", Path.Combine(Path.GetDirectoryName(exe)!, "Assets", "app.ico"));
        }

        // Clicking the notification opens vlcupdater:open, which starts the app.
        using (var k = Registry.CurrentUser.CreateSubKey(ProtocolKey))
        {
            k.SetValue("", "URL:" + AppConfig.AppName);
            k.SetValue("URL Protocol", "");
            using var cmd = k.CreateSubKey(@"shell\open\command");
            cmd.SetValue("", $"\"{exe}\" \"%1\"");
        }
    }

    /// <summary>Removes every registry key this class creates. Safe if none exist.</summary>
    public static void Unregister()
    {
        foreach (var key in new[] { AumidKey, ProtocolKey, NotifySettingsKey })
            try { Registry.CurrentUser.DeleteSubKeyTree(key, throwOnMissingSubKey: false); } catch { }
    }

    /// <summary>
    /// Shows a toast. <paramref name="buttons"/> are (label, link) pairs; each link starts this exe (see LaunchIntent).
    /// Returns false if Windows wouldn't show it, so the caller doesn't record "already told the user".
    /// </summary>
    public static bool Show(string tag, string group, string title, string body,
        params (string Label, string Link)[] buttons)
    {
        try
        {
            Register();
            static string Esc(string s) => SecurityElement.Escape(s) ?? "";
            var actions = buttons.Length == 0 ? "" :
                "<actions>" + string.Concat(buttons.Select(b =>
                    $"<action content=\"{Esc(b.Label)}\" arguments=\"{Esc(b.Link)}\" activationType=\"protocol\"/>")) + "</actions>";
            var xml = $"""
                <toast activationType="protocol" launch="{Protocol}:open">
                  <visual>
                    <binding template="ToastGeneric">
                      <text>{Esc(title)}</text>
                      <text>{Esc(body)}</text>
                    </binding>
                  </visual>
                  {actions}
                </toast>
                """;

            var doc = new XmlDocument();
            doc.LoadXml(xml);
            var toast = new ToastNotification(doc)
            {
                Tag = tag,
                Group = group,
                ExpirationTime = DateTimeOffset.Now.AddDays(3)
            };
            ToastNotificationManager.CreateToastNotifier(Aumid).Show(toast);
            return true;
        }
        catch { return false; }
    }
}
