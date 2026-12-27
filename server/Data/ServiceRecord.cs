namespace GarageService.Data;

// טיפול אחד ברכב. החתימה באותה שורה, ולכן אי אפשר שיישמר אחד בלי השני
public class ServiceRecord
{
    public Guid Id { get; set; }

    // נוצר בלקוח פעם אחת לכל טופס, ומונע כפילות בשמירה חוזרת
    public Guid ClientRequestId { get; set; }

    // פרטי הרכב כפי שהיו במאגר בזמן הטיפול. כל שדה מלבד מספר הרישוי עשוי לחסור
    public required string Plate { get; set; }
    public string? Manufacturer { get; set; }
    public string? Model { get; set; }
    public string? Trim { get; set; }
    public int? Year { get; set; }
    public string? Color { get; set; }
    public string? Fuel { get; set; }
    public DateOnly? TestValidUntil { get; set; }

    public required string FaultDescription { get; set; }
    public required string TreatmentDescription { get; set; }
    public required byte[] SignaturePng { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public int CreatedByUserId { get; set; }
    public User? CreatedByUser { get; set; }
}
