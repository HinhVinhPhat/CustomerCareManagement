using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class Customer
{
    public int CustomerId { get; set; }

    public string CustomerName { get; set; } = null!;

    public string CustomerType { get; set; } = null!;

    public string? Email { get; set; }

    public string? Phone { get; set; }

    public string? Gender { get; set; }

    public DateOnly? DateOfBirth { get; set; }

    public string? Address { get; set; }

    public int? ProvinceCode { get; set; }

    public int? WardCode { get; set; }

    public string? Source { get; set; }

    public DateOnly CreatedDate { get; set; }

    public string Tier { get; set; } = null!;

    public int? OwnerEmployeeId { get; set; }

    public bool IsActive { get; set; }

    public virtual ICollection<Care> Cares { get; set; } = new List<Care>();

    public virtual ICollection<Contact> Contacts { get; set; } = new List<Contact>();

    public virtual ICollection<ContractEvent> ContractEvents { get; set; } = new List<ContractEvent>();

    public virtual ICollection<Contract> Contracts { get; set; } = new List<Contract>();

    public virtual Conversation? Conversation { get; set; }

    public virtual CustomerAccount? CustomerAccount { get; set; }

    public virtual CustomerContactPerson? CustomerContactPerson { get; set; }

    public virtual ICollection<CustomerSurvey> CustomerSurveys { get; set; } = new List<CustomerSurvey>();

    public virtual ICollection<Feedback> Feedbacks { get; set; } = new List<Feedback>();

    public virtual ICollection<Message> Messages { get; set; } = new List<Message>();

    public virtual Employee? OwnerEmployee { get; set; }

    public virtual Province? ProvinceCodeNavigation { get; set; }

    public virtual ICollection<ServiceRequest> ServiceRequests { get; set; } = new List<ServiceRequest>();

    public virtual Ward? WardCodeNavigation { get; set; }
}
