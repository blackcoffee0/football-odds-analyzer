namespace MarginCalculator.Data;


public static class SeasonFormat
{
    public const int FirstAvailable = 1993;

    public static string Code(int startYear) => $"{startYear % 100:D2}{(startYear + 1) % 100:D2}";

    public static string Display(int startYear) => $"{startYear}/{(startYear + 1) % 100:D2}";

    public static bool IsCode(string text)
    {
        if (text.Length != 4 || !text.All(char.IsDigit)) return false;
        int first = int.Parse(text[..2]);
        int second = int.Parse(text[2..]);
        return (first + 1) % 100 == second;
    }

    public static string FromCode(string code)
    {
        int first = int.Parse(code[..2]);
        int startYear = first >= 90 ? 1900 + first : 2000 + first;
        return Display(startYear);
    }

    public static int StartYearOf(DateTime date) => date.Month >= 7 ? date.Year : date.Year - 1;

    public static int Current() => StartYearOf(DateTime.Today);

    public static int[] LastCompleted(int count = 3) =>
        Enumerable.Range(Current() - count, count).ToArray();
}
