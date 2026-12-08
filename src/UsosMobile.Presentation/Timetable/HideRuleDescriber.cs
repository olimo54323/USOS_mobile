using System.Globalization;
using UsosMobile.Core.Timetable;
using UsosMobile.Presentation.Localization;

namespace UsosMobile.Presentation.Timetable;

/// <summary>
/// Opis reguły ukrycia w bieżącym języku, np. „Modelowanie cyfrowe – typ zajęć: Laboratorium, od 15 gru
/// do 31 sty, tylko tygodnie nieparzyste”. Z danych zapisanych w regule, więc działa też bez planu w pamięci.
/// </summary>
public static class HideRuleDescriber
{
    /// <summary>Opisuje regułę.</summary>
    /// <param name="rule">Reguła.</param>
    /// <param name="localization">Teksty i bieżący język.</param>
    public static string Describe(HideRule rule, ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(localization);

        var language = localization.CurrentLanguageCode;
        var culture = CultureOf(language);
        var title = rule.Title.Get(language);
        var classType = rule.ClassTypeName?.Get(language) is { Length: > 0 } typeName ? typeName : rule.ClassTypeId ?? "";

        var parts = new List<string>
        {
            rule.Target switch
            {
                HideTarget.Occurrence => Format(culture, localization["Timetable_HideWhat_Occurrence"], title,
                    rule.Start?.ToString("d MMM, H:mm", culture) ?? ""),
                HideTarget.Group => Format(culture, localization["Timetable_HideWhat_Group"], title, classType, rule.GroupNumber ?? ""),
                HideTarget.ClassType => Format(culture, localization["Timetable_HideWhat_ClassType"], title, classType),
                HideTarget.Custom => Format(culture, localization["Timetable_HideWhat_Custom"], title),
                _ => Format(culture, localization["Timetable_HideWhat_Course"], title),
            },
        };

        if (rule.Target != HideTarget.Occurrence)
        {
            if (rule.From is { } from && rule.To is { } to)
            {
                parts.Add(Format(culture, localization["Timetable_HideWhen_FromTo"], from.ToString("d MMM", culture), to.ToString("d MMM", culture)));
            }
            else if (rule.From is { } onlyFrom)
            {
                parts.Add(Format(culture, localization["Timetable_HideWhen_From"], onlyFrom.ToString("d MMM", culture)));
            }

            if (rule.Parity != ParityFilter.Any)
            {
                parts.Add(localization[rule.Parity == ParityFilter.Odd ? "Timetable_HideParity_Odd" : "Timetable_HideParity_Even"]);
            }
        }

        return string.Join(", ", parts);
    }

    internal static CultureInfo CultureOf(string language) =>
        CultureInfo.GetCultureInfo(language == "en" ? "en-GB" : "pl-PL");

    private static string Format(CultureInfo culture, string format, params object[] args) =>
        string.Format(culture, format, args);
}
