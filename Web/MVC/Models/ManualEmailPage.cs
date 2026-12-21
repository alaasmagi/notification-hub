using Domain;
using DTO.Web;

namespace Web.MVC.Models;

public class ManualEmailPage
{
    public ManualEmailDto Form { get; set; } = new();
    public ManualEmailOptionsDto Options { get; set; } = new();
    public ManualEmailResult? Result { get; set; }
}

public class ManualEmailResult
{
    public EmailDispatchOutcome Outcome { get; set; }
    public Guid? DeliveryId { get; set; }
    public string Recipient { get; set; } = default!;
    public string? SentByEmail { get; set; }
    public string? Error { get; set; }
}
