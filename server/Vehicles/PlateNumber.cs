namespace GarageService.Vehicles;

public static class PlateNumber
{
    public const string InvalidMessage = "מספר רישוי צריך להכיל 7 או 8 ספרות.";

    // מסיר מקפים ורווחים. מחזיר null אם מה שנשאר אינו 7 או 8 ספרות
    public static string? Normalize(string? input)
    {
        var digits = string.Concat((input ?? "").Where(c => c != '-' && !char.IsWhiteSpace(c)));

        // IsAsciiDigit ולא IsDigit, שמקבל גם ספרות של שפות אחרות
        if (digits.Length is not (7 or 8) || !digits.All(char.IsAsciiDigit))
        {
            return null;
        }

        // במאגר המספר הוא numeric. בלי זה 01234567 ו-1234567 היו נשמרים כשני רכבים
        return int.Parse(digits).ToString("D7");
    }
}
