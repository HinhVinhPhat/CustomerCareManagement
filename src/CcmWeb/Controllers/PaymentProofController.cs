using CcmWeb.Helpers;
using CcmWeb.Models.EF;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CcmWeb.Controllers;

/// <summary>
/// Serves a payment proof file stored outside <c>wwwroot</c> (design.md 6.11). Employees may read it;
/// a customer may read only the proof of their own contract (M09 GĐ4). Anything else is a plain 404
/// so the caller cannot tell whether the file exists.
/// </summary>
[Authorize(Roles = $"{WorkConstants.Roles.Manager},{WorkConstants.Roles.Sales},{WorkConstants.Roles.Support},{WorkConstants.Roles.Customer}")]
public class PaymentProofController(
    ApplicationDbContext db,
    IWebHostEnvironment env,
    ILogger<PaymentProofController> logger) : Controller
{
    private static readonly Dictionary<string, string> ContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".pdf"] = "application/pdf",
    };

    [HttpGet("/payment-proofs/{paymentId:int}")]
    public async Task<IActionResult> Get(int paymentId, CancellationToken ct)
    {
        var payment = await db.Payments.AsNoTracking()
            .Include(p => p.Invoice)
            .ThenInclude(i => i.Contract)
            .FirstOrDefaultAsync(p => p.PaymentId == paymentId, ct);

        if (payment is null)
            return NotFound();

        // A portal cookie carries the customer, never the employee; owners only.
        if (User.GetCustomerID() is { } customerId
            && payment.Invoice.Contract.CustomerId != customerId)
        {
            return NotFound();
        }

        if (payment.ProofFilePath is not { Length: > 0 } storedPath)
            return NotFound();

        // Stored as a generated name; strip any directory part so a hand-edited row cannot escape.
        var fileName = Path.GetFileName(storedPath);
        var fullPath = Path.Combine(env.ContentRootPath, "App_Data", "payment-proofs", fileName);

        if (!System.IO.File.Exists(fullPath))
        {
            logger.LogWarning("Payment {PaymentID} proof file is missing on disk.", paymentId);
            return NotFound();
        }

        var contentType = ContentTypes.TryGetValue(Path.GetExtension(fullPath), out var type)
            ? type
            : "application/octet-stream";

        return PhysicalFile(fullPath, contentType, payment.ProofFileName ?? fileName);
    }
}
