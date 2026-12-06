using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class CustomerContactPerson
{
    public int ContactPersonId { get; set; }

    public int CustomerId { get; set; }

    public string FullName { get; set; } = null!;

    public string? Position { get; set; }

    public string Role { get; set; } = null!;

    public string? Email { get; set; }

    public string? Phone { get; set; }

    public DateOnly? DateOfBirth { get; set; }

    public bool IsPrimary { get; set; }

    public bool IsActive { get; set; }

    public DateOnly CreatedDate { get; set; }

    public virtual ICollection<Care> Cares { get; set; } = new List<Care>();

    public virtual ICollection<Contact> Contacts { get; set; } = new List<Contact>();

    public virtual Customer Customer { get; set; } = null!;
}
