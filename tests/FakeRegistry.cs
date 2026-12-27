using System.Net;

namespace GarageService.Tests;

// מחליף את data.gov.il בבדיקות: שומר את הכתובות שנשלחו, ומחזיר תשובה שנקבעה מראש
public sealed class FakeRegistry : HttpMessageHandler
{
    // קטע מתשובה אמיתית של המאגר, כולל שדות שאסור להעביר הלאה. מספר השלדה הוחלף
    public const string Ignis = """
        {"success": true, "result": {"records": [{"_id": 226100, "mispar_rechev": 22940201,
        "tozeret_nm": "סוזוקי יפן", "ramat_gimur": "GLX", "shnat_yitzur": 2018, "tokef_dt": "2027-12-31",
        "baalut": "פרטי", "misgeret": "TEST-CHASSIS", "tzeva_rechev": "זהב מטאלי", "sug_delek_nm": "בנזין",
        "kinuy_mishari": "IGNIS"}]}}
        """;

    public List<string> Requests { get; } = [];
    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
    public string Body { get; set; } = Ignis;
    public Exception? Failure { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        Requests.Add(request.RequestUri!.AbsoluteUri);
        return Failure is null
            ? Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Body) })
            : Task.FromException<HttpResponseMessage>(Failure);
    }
}
