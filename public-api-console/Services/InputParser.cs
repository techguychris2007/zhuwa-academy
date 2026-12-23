using System.Globalization;

namespace PublicApiConsole.Services;

// Pure input validation, kept out of Program.cs so it can be unit tested
// without a console.
public static class InputParser
{
    // True only for a whole number between min and max (inclusive).
    // Uses the invariant culture so the result does not depend on the machine's settings.
    public static bool TryParseInRange(string? input, int min, int max, out int value)
    {
        value = 0;

        if (!int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            return false;

        if (parsed < min || parsed > max)
            return false;

        value = parsed;
        return true;
    }
}
