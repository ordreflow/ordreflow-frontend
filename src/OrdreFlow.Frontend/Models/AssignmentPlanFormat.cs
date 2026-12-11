using System.Globalization;

namespace OrdreFlow.Frontend.Models;

/// <summary>Formats the expected hours and deadline the manager set on the employee's own assignment.</summary>
public static class AssignmentPlanFormat
{
    private static readonly CultureInfo Danish = CultureInfo.GetCultureInfo("da-DK");

    public static string Hours(decimal hours) => $"{hours.ToString("0.##", Danish)} t";

    public static string Deadline(DateOnly deadline) => deadline.ToString("d. MMM yyyy", Danish);

    public static bool IsOverdue(DateOnly deadline) => deadline < DateOnly.FromDateTime(DateTime.Today);
}
