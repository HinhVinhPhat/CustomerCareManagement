using CcmWeb.Helpers;
using CcmWeb.Models.EF;
using CcmWeb.Models.Entities;
using CcmWeb.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CcmWeb.Services;

/// <summary>
/// The contact persons of a customer (file 07). They are mainly used by Business customers; a care
/// task or a contact can point at one, and the trigger checks that the person really belongs to the
/// same customer (50039). The table has no procedure, so the service writes it directly.
/// </summary>
public interface IContactPersonService
{
    Task<IReadOnlyList<ContactPersonRow>> GetForCustomerAsync(
        int customerId, CancellationToken ct = default);

    Task<ContactPersonFormViewModel?> GetAsync(
        int customerId, int contactPersonId, CancellationToken ct = default);

    Task<int> CreateAsync(ContactPersonFormViewModel form, CancellationToken ct = default);

    Task UpdateAsync(ContactPersonFormViewModel form, CancellationToken ct = default);

    Task SetActiveAsync(int customerId, int contactPersonId, bool isActive, CancellationToken ct = default);

    /// <summary>The customer's name for the page header, or null when the customer does not exist.</summary>
    Task<string?> GetCustomerNameAsync(int customerId, CancellationToken ct = default);
}

public sealed class ContactPersonService(
    ApplicationDbContext db, ILogger<ContactPersonService> logger) : IContactPersonService
{
    public async Task<IReadOnlyList<ContactPersonRow>> GetForCustomerAsync(
        int customerId, CancellationToken ct = default) =>
        await db.CustomerContactPeople
            .AsNoTracking()
            .Where(p => p.CustomerId == customerId)
            .OrderByDescending(p => p.IsPrimary)
            .ThenByDescending(p => p.IsActive)
            .ThenBy(p => p.FullName)
            .Select(p => new ContactPersonRow(
                p.ContactPersonId, p.FullName, p.Position, p.Role,
                p.Email, p.Phone, p.IsPrimary, p.IsActive))
            .ToListAsync(ct);

    public async Task<ContactPersonFormViewModel?> GetAsync(
        int customerId, int contactPersonId, CancellationToken ct = default)
    {
        var person = await db.CustomerContactPeople
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.CustomerId == customerId && p.ContactPersonId == contactPersonId, ct);

        if (person is null)
        {
            return null;
        }

        return new ContactPersonFormViewModel
        {
            CustomerId = person.CustomerId,
            ContactPersonId = person.ContactPersonId,
            FullName = person.FullName,
            Position = person.Position,
            Role = person.Role,
            Email = person.Email,
            Phone = person.Phone,
            IsPrimary = person.IsPrimary
        };
    }

    public async Task<int> CreateAsync(ContactPersonFormViewModel form, CancellationToken ct = default)
    {
        await EnsureCustomerAsync(form.CustomerId, ct);

        var person = new CustomerContactPerson
        {
            CustomerId = form.CustomerId,
            FullName = form.FullName!.Trim(),
            Position = Trimmed(form.Position),
            Role = form.Role!,
            Email = Trimmed(form.Email),
            Phone = Trimmed(form.Phone),
            IsPrimary = form.IsPrimary,
            IsActive = true
        };

        await SaveAsync(person, form.IsPrimary, ct);
        return person.ContactPersonId;
    }

    public async Task UpdateAsync(ContactPersonFormViewModel form, CancellationToken ct = default)
    {
        var person = await db.CustomerContactPeople
            .FirstOrDefaultAsync(p => p.CustomerId == form.CustomerId
                                   && p.ContactPersonId == form.ContactPersonId, ct)
            ?? throw new BusinessException("Error_ContactPersonNotFound");

        person.FullName = form.FullName!.Trim();
        person.Position = Trimmed(form.Position);
        person.Role = form.Role!;
        person.Email = Trimmed(form.Email);
        person.Phone = Trimmed(form.Phone);

        // A primary person must stay active (CHK_ContactPerson_Primary), so making the row primary
        // also reactivates it.
        if (form.IsPrimary && !person.IsPrimary)
        {
            person.IsActive = true;
        }

        person.IsPrimary = form.IsPrimary;

        await SaveAsync(person, form.IsPrimary, ct);
    }

    public async Task SetActiveAsync(
        int customerId, int contactPersonId, bool isActive, CancellationToken ct = default)
    {
        var person = await db.CustomerContactPeople
            .FirstOrDefaultAsync(p => p.CustomerId == customerId && p.ContactPersonId == contactPersonId, ct)
            ?? throw new BusinessException("Error_ContactPersonNotFound");

        person.IsActive = isActive;

        // Deactivating the primary person also removes the flag; a primary inactive row is invalid.
        if (!isActive)
        {
            person.IsPrimary = false;
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Changing contact person {ContactPersonID} failed.", contactPersonId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    /// <summary>A customer holds at most one primary person, so the flag is moved in one transaction.</summary>
    private async Task SaveAsync(CustomerContactPerson person, bool setPrimary, CancellationToken ct)
    {
        try
        {
            if (setPrimary)
            {
                await db.CustomerContactPeople
                    .Where(p => p.CustomerId == person.CustomerId
                             && p.ContactPersonId != person.ContactPersonId
                             && p.IsPrimary)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsPrimary, false), ct);
            }

            if (person.ContactPersonId == 0)
            {
                db.CustomerContactPeople.Add(person);
            }

            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Saving contact person {ContactPersonID} failed.", person.ContactPersonId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    private async Task EnsureCustomerAsync(int customerId, CancellationToken ct)
    {
        var exists = await db.Customers.AsNoTracking().AnyAsync(c => c.CustomerId == customerId, ct);

        if (!exists)
        {
            throw new BusinessException("Error_CustomerNotFound");
        }
    }

    public Task<string?> GetCustomerNameAsync(int customerId, CancellationToken ct = default) =>
        db.Customers
            .AsNoTracking()
            .Where(c => c.CustomerId == customerId)
            .Select(c => c.CustomerName)
            .FirstOrDefaultAsync(ct);

    private static string? Trimmed(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}