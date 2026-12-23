using System.Globalization;
using Linkivi.Monitoring.Health;
using Linkivi.Monitoring.Pages;
using Linkivi.Ui;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Localization;

namespace Linkivi.Monitoring.Alerts;

/// <summary>The texts of the alerts, in the language of the super-administrator, with the words of the page.</summary>
internal sealed class AlertWriter(HealthWords words, IStringLocalizer<HealthText> text, IConfiguration configuration)
{
    public string Language { get; set; } = Cultures.Default;

    private string Page => $"{configuration["Platform:PublicUrl"]?.TrimEnd('/')}{ConsoleLayout.HealthPath}";

    public (string Subject, string Body) Problem(HealthKey key, HealthSnapshot now) =>
        Write(() => (text["MailSubject", text["Name_" + key]], text["MailProblem", words.Point(key, now), words.Advice(key, now), Page]));

    public (string Subject, string Body) Resolved(HealthKey key, TimeSpan lasted) =>
        Write(() => (text["MailResolvedSubject", text["Name_" + key]], text["MailResolved", text["Name_" + key], words.Length(lasted), Page]));

    public (string Subject, string Body) Test() => Write(() => (text["MailTestSubject"], text["MailTest", Page]));

    private (string Subject, string Body) Write(Func<(LocalizedString Subject, LocalizedString Body)> write)
    {
        var (culture, interfaceCulture) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(Language);
            var (subject, body) = write();
            return (subject, body);
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (culture, interfaceCulture);
        }
    }
}
