using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class VwNeglectedCustomer
{
    public int CustomerId { get; set; }

    public string CustomerName { get; set; } = null!;

    public string? Phone { get; set; }

    public string Tier { get; set; } = null!;

    public int? OwnerEmployeeId { get; set; }

    public string? OwnerName { get; set; }

    public DateOnly? LastCareDate { get; set; }

    public int? DaysSinceCare { get; set; }

    public int MaxDaysWithoutCare { get; set; }

    public int? DaysOverLimit { get; set; }
}
