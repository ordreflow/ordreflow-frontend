using System.Globalization;

namespace OrdreFlow.Frontend.Models;

/// <summary>Danish texts for the company registration period (UC-20).</summary>
public static class RegistrationPeriodFormat
{
    private static readonly CultureInfo Danish = CultureInfo.GetCultureInfo("da-DK");

    public const string Daily = "Daily";
    public const string Weekly = "Weekly";
    public const string Monthly = "Monthly";
    public const string CustomMonthly = "CustomMonthly";

    public static readonly IReadOnlyList<(string Value, string Label, string Help)> Intervals =
    [
        (Daily, "Dagligt", "Medarbejdere kan kun registrere og rette tid for i dag."),
        (Weekly, "Ugentligt", "Mandag til søndag. Ugen låses ved midnat efter søndag."),
        (Monthly, "Månedligt", "Kalendermåneden. Måneden låses ved midnat efter den sidste dag."),
        (CustomMonthly, "Månedligt med skæringsdag", "Perioden slutter på skæringsdagen, og en ny begynder dagen efter.")
    ];

    public static string Label(string? interval, int? cutoffDay) => interval switch
    {
        Daily => "Dagligt",
        Weekly => "Ugentligt (mandag–søndag)",
        Monthly => "Månedligt (kalendermåned)",
        CustomMonthly => $"Månedligt med skæringsdag d. {cutoffDay}.",
        _ => "Ikke valgt"
    };

    public static string Date(DateOnly date) => date.ToString("d. MMM yyyy", Danish);

    public static string Range(DateOnly from, DateOnly through) =>
        from == through ? Date(from) : $"{Date(from)} – {Date(through)}";
}
