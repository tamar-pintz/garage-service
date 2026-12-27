namespace GarageService;

// המבנה האחיד של כל שגיאה ב-API. ההודעה מוצגת למשתמש כמו שהיא
public record ErrorResponse(string Message);
