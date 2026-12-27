namespace GarageService.Vehicles;

// פרטי הרכב שהמערכת מציגה ושומרת. שדה שחסר במאגר הוא null
public record Vehicle(
    string Plate,
    string? Manufacturer,
    string? Model,
    string? Trim,
    int? Year,
    string? Color,
    string? Fuel,
    DateOnly? TestValidUntil);
